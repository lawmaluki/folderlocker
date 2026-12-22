using System;
using System.Collections.Generic;
using System.Formats.Cbor;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using DSInternals.Win32.WebAuthn;
using DSInternals.Win32.WebAuthn.FIDO;

namespace Folderlock.Tests;

internal static class HelloTests
{
    private static int passed;
    private static void Check(bool value, string label)
    { if (!value) throw new Exception("FAILED: " + label); passed++; Console.WriteLine("PASS: " + label); }
    private static async Task Reject<T>(Func<Task> action, string label) where T : Exception
    { try { await action(); } catch (T) { Check(true, label); return; } throw new Exception("FAILED: accepted " + label); }
    internal static void Run()
    {
        passed = 0; NativePolicy();
        string root = Path.Combine(Environment.CurrentDirectory, "Folderlock-hello-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string prior = Vault.LocalRoot; Vault.LocalRoot = Path.Combine(root, "state");
        try { RoundTrip(root).GetAwaiter().GetResult(); }
        finally { Vault.LocalRoot = prior; Vault.DeleteManaged(root, Environment.CurrentDirectory); }
        Console.WriteLine("Passed " + passed + " Windows Hello integration checks (fake authenticator; no biometric prompts).");
    }

    private static void NativePolicy()
    {
        byte[] challenge = RandomNumberGenerator.GetBytes(32), salt = RandomNumberGenerator.GetBytes(32);
        var options = WindowsHelloAuthenticator.CreationOptions("test", salt, challenge);
        Check(options.AuthenticatorSelection!.AuthenticatorAttachment == AuthenticatorAttachment.Platform, "Hello creation restricts the authenticator to this platform");
        Check(options.AuthenticatorSelection.UserVerificationRequirement == UserVerificationRequirement.Required
            && options.Extensions!.CredProtect == UserVerification.Required && options.Extensions.EnforceCredProtect, "Hello requests enforced user verification on the credential");
        Check(options.Extensions!.Prf!.Eval!.First.SequenceEqual(salt) && options.Challenge.SequenceEqual(challenge), "Hello requests real PRF output with the supplied salt and fresh challenge");
        var client = CollectedClientData.Create("webauthn.get", challenge, relyingPartyId: WindowsHelloAuthenticator.RelyingParty);
        Check(client.Origin == "https://" + WindowsHelloAuthenticator.RelyingParty, "library-generated native origin matches the local relying party");
        byte[] data = new byte[37]; SHA256.HashData(Encoding.UTF8.GetBytes(WindowsHelloAuthenticator.RelyingParty)).CopyTo(data, 0); data[32] = 5;
        WindowsHelloAuthenticator.ValidateResponse("public-key", AuthenticatorAttachment.Platform, client.ToByteArray(), data, challenge, "webauthn.get");
        Check(true, "verified local device-bound response is accepted");
        var writer = new CborWriter(); writer.WriteStartMap(1); writer.WriteTextString("authData"); writer.WriteByteString(data); writer.WriteEndMap();
        Check(WindowsHelloAuthenticator.RegistrationData(new AuthenticatorAttestationResponse { AttestationObject = writer.Encode() }).SequenceEqual(data), "native registration can read standard CBOR authenticator data when JSON omits it");
        void Invalid(byte[] authData, byte[] clientData, byte[] expected, AuthenticatorAttachment attachment, string label)
        {
            try { WindowsHelloAuthenticator.ValidateResponse("public-key", attachment, clientData, authData, expected, "webauthn.get"); }
            catch (InvalidOperationException) { Check(true, label); return; }
            throw new Exception("FAILED: accepted " + label);
        }
        foreach (byte flags in new byte[] { 0, 1, 4, 13, 21 })
        {
            byte[] changed = (byte[])data.Clone(); changed[32] = flags;
            Invalid(changed, client.ToByteArray(), challenge, AuthenticatorAttachment.Platform, "missing presence/verification or backup eligibility is rejected: " + flags);
        }
        Invalid(data, client.ToByteArray(), RandomNumberGenerator.GetBytes(32), AuthenticatorAttachment.Platform, "a different request challenge is rejected");
        Invalid(data, client.ToByteArray(), challenge, AuthenticatorAttachment.Any, "non-platform credential result is rejected");
        byte[] wrongRp = (byte[])data.Clone(); wrongRp[0] ^= 1;
        Invalid(wrongRp, client.ToByteArray(), challenge, AuthenticatorAttachment.Platform, "a different relying-party hash is rejected");
        var wrongOrigin = JsonNode.Parse(client.ToByteArray())!; wrongOrigin["origin"] = "https://other.invalid";
        Invalid(data, Encoding.UTF8.GetBytes(wrongOrigin.ToJsonString()), challenge, AuthenticatorAttachment.Platform, "a different client origin is rejected");
        Console.WriteLine("INFO: " + new WindowsHelloAuthenticator().Availability.Message + " No authentication requested.");
    }

    private static async Task RoundTrip(string root)
    {
        const string password = "disposable hello fallback passphrase!";
        string source = Path.Combine(root, "source"); Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "note.txt"), "disposable original");
        var folder = ProtectedFolder.Prepare(source, password);
        using var vault = folder.Vault;
        byte[] passwordKey = vault.PasswordKey(password);
        try
        {
            folder.Lock(passwordKey);
            var fake = new FakeHello(); var store = new HelloKeyStore(fake);
            string record = HelloKeyStore.EnrollmentPath(vault);
            byte[] header = File.ReadAllBytes(Path.Combine(vault.Root, "vault.json"));
            await Reject<CryptographicException>(() => store.Enroll(vault, "wrong password", IntPtr.Zero), "enrollment requires the actual vault password");
            Check(fake.Registrations == 0 && !File.Exists(record), "wrong password creates no OS credential or enrollment file");
            await store.Enroll(vault, password, IntPtr.Zero);
            Check(HelloKeyStore.IsEnrolled(vault) && fake.Registrations == 1 && fake.SecretRequests == 1, "enrollment registers and verifies an actual-secret provider before saving");
            Check(!Directory.Exists(source), "Hello enrollment does not restore the locked original");
            Check(fake.Returned.All(b => b.All(x => x == 0)), "enrollment wipes the owned authenticator-secret buffers");
            string json = File.ReadAllText(record);
            Check(!json.Contains(password, StringComparison.Ordinal) && !json.Contains(Convert.ToBase64String(passwordKey), StringComparison.Ordinal)
                && !json.Contains(Convert.ToHexString(passwordKey), StringComparison.Ordinal), "enrollment contains neither password nor plaintext vault key");
            Check(header.SequenceEqual(File.ReadAllBytes(Path.Combine(vault.Root, "vault.json"))), "Hello enrollment preserves the password header and existing vault format");
            byte savedSalt = vault.Header.Salt[0]; vault.Header.Salt[0] ^= 1;
            Check(HelloKeyStore.EnrollmentPath(vault) != record, "different headers with the same vault ID use separate enrollment paths");
            vault.Header.Salt[0] = savedSalt;
            var changedHeader = JsonNode.Parse(header)!; changedHeader["Iterations"] = VaultHeader.LegacyIterations;
            File.WriteAllText(Path.Combine(vault.Root, "vault.json"), changedHeader.ToJsonString());
            await Reject<IOException>(() => store.UnlockKey(vault, IntPtr.Zero), "changed on-disk header requires reopening before Hello access");
            File.WriteAllBytes(Path.Combine(vault.Root, "vault.json"), header);
            byte[] candidate = await store.UnlockKey(vault, IntPtr.Zero);
            try
            {
                Check(candidate.SequenceEqual(passwordKey), "verified authenticator secret unwraps the existing vault key");
                Check(!Directory.Exists(source), "key verification alone does not publish plaintext files");
                folder.Unlock(candidate);
                Check(File.ReadAllText(Path.Combine(source, "note.txt")) == "disposable original", "Hello key restores original file bytes through the production folder workflow");
                File.AppendAllText(Path.Combine(source, "note.txt"), " plus edit");
                folder.Lock(candidate);
                Check(!Directory.Exists(source), "one-click lock works after Hello-style unlock");
            }
            finally { CryptographicOperations.ZeroMemory(candidate); }
            Check(fake.Returned.All(b => b.All(x => x == 0)), "Hello unlock wipes the owned PRF buffer");
            candidate = vault.PasswordKey(password);
            try
            {
                folder.Unlock(candidate);
                Check(File.ReadAllText(Path.Combine(source, "note.txt")) == "disposable original plus edit", "password fallback restores edits saved after Hello unlock");
                folder.Lock(candidate);
            }
            finally { CryptographicOperations.ZeroMemory(candidate); }

            fake.Cancel = true;
            await Reject<OperationCanceledException>(() => store.UnlockKey(vault, IntPtr.Zero), "canceled Hello verification returns no vault key");
            Check(!Directory.Exists(source) && File.ReadAllText(record) == json, "cancellation preserves the locked folder and existing enrollment");
            await Reject<OperationCanceledException>(() => store.Enroll(vault, password, IntPtr.Zero), "canceled re-enrollment preserves the old setup");
            Check(File.ReadAllText(record) == json, "canceled re-enrollment leaves original record unchanged");
            fake.Cancel = false; fake.Available = false;
            await Reject<NotSupportedException>(() => store.UnlockKey(vault, IntPtr.Zero), "unsupported or reset Hello fails closed to password fallback");
            fake.Available = true; fake.ShortSecret = true;
            await Reject<NotSupportedException>(() => store.UnlockKey(vault, IntPtr.Zero), "missing or incomplete PRF material cannot unlock a vault");
            fake.ShortSecret = false;
            await Reject<CryptographicException>(() => new HelloKeyStore(new FakeHello()).UnlockKey(vault, IntPtr.Zero), "a different authenticator secret cannot open the enrollment");
            Check(!Directory.Exists(source), "failed Hello checks publish no original folder");

            foreach (string field in new[] { "Credential", "Salt", "WrappedKey" })
            {
                var changed = JsonNode.Parse(json)!; byte[] bytes = Convert.FromBase64String(changed[field]!.GetValue<string>()); bytes[^1] ^= 1; changed[field] = Convert.ToBase64String(bytes);
                File.WriteAllText(record, changed.ToJsonString());
                await Reject<CryptographicException>(() => store.UnlockKey(vault, IntPtr.Zero), "edited enrollment " + field + " cannot release a vault key");
            }
            var wrongHeader = JsonNode.Parse(json)!; wrongHeader["HeaderHash"] = new string('0', 64); File.WriteAllText(record, wrongHeader.ToJsonString());
            int calls = fake.SecretRequests;
            await Reject<InvalidDataException>(() => store.UnlockKey(vault, IntPtr.Zero), "enrollment for a different header is rejected before prompting");
            Check(fake.SecretRequests == calls, "wrong header performs no authenticator request");
            var wrongVault = JsonNode.Parse(json)!; wrongVault["VaultId"] = Guid.NewGuid().ToString("N"); File.WriteAllText(record, wrongVault.ToJsonString());
            await Reject<InvalidDataException>(() => store.UnlockKey(vault, IntPtr.Zero), "enrollment for another vault identity is rejected");
            File.WriteAllText(record, new string(' ', 32769));
            await Reject<InvalidDataException>(() => store.UnlockKey(vault, IntPtr.Zero), "oversized enrollment is bounded before parsing");
            File.WriteAllText(record, "{");
            await Reject<JsonException>(() => store.UnlockKey(vault, IntPtr.Zero), "malformed enrollment cannot unlock");

            // Password-confirmed setup can repair damaged local metadata, preserving it.
            await store.Enroll(vault, password, IntPtr.Zero);
            Check(Directory.GetFiles(Path.GetDirectoryName(record)!, "*.previous-*").Any(p => File.ReadAllText(p) == "{"), "re-enrollment preserves damaged prior metadata instead of discarding it");
            string legacy = Path.Combine(Vault.LocalRoot, "Hello"); Directory.CreateDirectory(legacy);
            File.WriteAllBytes(Path.Combine(legacy, Guid.NewGuid().ToString("N") + ".key"), new byte[32]);
            Check(LegacyHelloKeyStore.RemoveAll() == 1 && HelloKeyStore.IsEnrolled(vault), "startup legacy cleanup never removes the new encrypted enrollment");
            await Reject<CryptographicException>(() => HelloKeyStore.Forget(vault, "wrong password"), "forgetting enrollment requires the selected vault's password");
            Check(HelloKeyStore.IsEnrolled(vault), "wrong-password forget preserves the active enrollment");
            await HelloKeyStore.Forget(vault, password);
            Check(!HelloKeyStore.IsEnrolled(vault), "forgetting Hello removes only the active local enrollment");
            await Reject<FileNotFoundException>(() => store.UnlockKey(vault, IntPtr.Zero), "forgotten enrollment does not silently fall back to cached keys");
            candidate = vault.PasswordKey(password); CryptographicOperations.ZeroMemory(candidate);
            Check(header.SequenceEqual(File.ReadAllBytes(Path.Combine(vault.Root, "vault.json"))), "password access and vault header remain intact after forgetting Hello");
        }
        finally { CryptographicOperations.ZeroMemory(passwordKey); }
    }

    internal sealed class FakeHello : IHelloAuthenticator
    {
        private readonly byte[] secret = RandomNumberGenerator.GetBytes(32);
        internal int Registrations, SecretRequests;
        internal bool Available = true, Cancel, ShortSecret;
        internal readonly List<byte[]> Returned = new();
        public HelloAvailability Availability => new(Available, Available ? "test provider" : "Unavailable test provider");
        public Task<byte[]> Register(string name, byte[] salt, IntPtr owner)
        { if (Cancel) throw new OperationCanceledException(); Registrations++; return Task.FromResult(RandomNumberGenerator.GetBytes(32)); }
        public Task<byte[]> Secret(byte[] credential, byte[] salt, IntPtr owner)
        {
            if (Cancel) throw new OperationCanceledException(); SecretRequests++;
            byte[] result = ShortSecret ? new byte[16] : (byte[])secret.Clone(); Returned.Add(result); return Task.FromResult(result);
        }
    }
}
