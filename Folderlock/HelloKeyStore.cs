using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace Folderlock;

internal sealed record HelloAvailability(bool Available, string Message);
internal interface IHelloAuthenticator
{
    HelloAvailability Availability { get; }
    Task<byte[]> Register(string displayName, byte[] salt, IntPtr owner);
    Task<byte[]> Secret(byte[] credential, byte[] salt, IntPtr owner);
}

// A device-local, authenticated envelope, not a password or DPAPI key cache.
// Windows must release a PRF secret after user verification to open this envelope.
internal sealed class HelloKeyStore
{
    private sealed class Enrollment
    {
        public int Version { get; set; } = 1;
        public string VaultId { get; set; } = "";
        public string HeaderHash { get; set; } = "";
        public byte[] Credential { get; set; } = Array.Empty<byte>();
        public byte[] Salt { get; set; } = Array.Empty<byte>();
        public byte[] WrappedKey { get; set; } = Array.Empty<byte>();
    }
    private readonly IHelloAuthenticator authenticator;
    internal HelloKeyStore(IHelloAuthenticator authenticator) { this.authenticator = authenticator; }
    internal static string EnrollmentPath(Vault vault) => Path.Combine(Vault.LocalRoot, "HelloPasskeys", vault.Header.Id + "-"
        + Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(vault.Header))) + ".json");
    internal static bool IsEnrolled(Vault vault) => File.Exists(EnrollmentPath(vault));
    private static string HeaderHash(Vault vault)
    {
        byte[] bytes = Vault.ReadBounded(Path.Combine(vault.Root, "vault.json"), 16384);
        var stored = JsonSerializer.Deserialize<VaultHeader>(bytes);
        if (stored == null || !JsonSerializer.SerializeToUtf8Bytes(stored).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(vault.Header)))
            throw new IOException("The vault header changed after selection. Close and reopen it before using Windows Hello.");
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
    private static byte[] Context(Enrollment entry) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        Domain = "Folderlock/HelloPasskey/v1", entry.Version, entry.VaultId, entry.HeaderHash,
        Credential = Convert.ToBase64String(entry.Credential), Salt = Convert.ToBase64String(entry.Salt)
    });

    internal async Task Enroll(Vault vault, string password, IntPtr owner)
    {
        if (vault.Header.Version != 3) throw new InvalidOperationException("Create fresh version-3 protection before enabling Windows Hello.");
        EnsureAvailable();
        byte[] key = await Task.Run(() => vault.PasswordKey(password));
        password = string.Empty;
        byte[]? secret = null;
        try
        {
            var entry = new Enrollment { VaultId = vault.Header.Id, HeaderHash = HeaderHash(vault), Salt = RandomNumberGenerator.GetBytes(32) };
            entry.Credential = await authenticator.Register("Folden vault " + vault.Header.Id[..8], entry.Salt, owner);
            if (entry.Credential.Length is < 1 or > 4096) throw new InvalidDataException("Windows returned an unsupported credential identifier.");
            secret = await authenticator.Secret(entry.Credential, entry.Salt, owner);
            RequireSecret(secret);
            // Confirm the original password-wrapped key is still valid before saving.
            vault.ReadManifest(key);
            if (entry.HeaderHash != HeaderHash(vault)) throw new IOException("The vault changed during Windows Hello setup. Retry with its password.");
            entry.WrappedKey = Blob.Seal(key, secret, Context(entry));
            Save(vault, entry);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            if (secret != null) CryptographicOperations.ZeroMemory(secret);
        }
    }

    internal async Task<byte[]> UnlockKey(Vault vault, IntPtr owner)
    {
        EnsureAvailable();
        var entry = Read(vault);
        byte[] secret = await authenticator.Secret(entry.Credential, entry.Salt, owner);
        byte[]? candidate = null;
        try
        {
            RequireSecret(secret);
            candidate = Blob.OpenKey(entry.WrappedKey, secret, Context(entry));
            vault.ReadManifest(candidate);
            if (entry.HeaderHash != HeaderHash(vault)) throw new IOException("The vault changed during Windows Hello unlock. Use its password.");
            byte[] result = candidate; candidate = null;
            return result;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
            if (candidate != null) CryptographicOperations.ZeroMemory(candidate);
        }
    }

    internal static async Task Forget(Vault vault, string password)
    {
        byte[] key = await Task.Run(() => vault.PasswordKey(password));
        password = string.Empty;
        try { _ = HeaderHash(vault); }
        finally { CryptographicOperations.ZeroMemory(key); }
        string path = EnrollmentPath(vault);
        CheckPath(path);
        if (File.Exists(path)) File.Delete(path);
        // Do not delete OS passkeys using identifiers read from an editable file.
        // The user can manage orphaned credentials in Windows Settings.
    }

    private void EnsureAvailable()
    {
        HelloAvailability availability = authenticator.Availability;
        if (!availability.Available) throw new NotSupportedException(availability.Message);
    }
    private static void RequireSecret(byte[] secret)
    {
        if (secret.Length != 32) throw new NotSupportedException("This Windows Hello credential cannot release an encryption secret. Use the vault password.");
    }
    private static Enrollment Read(Vault vault)
    {
        string path = EnrollmentPath(vault); CheckPath(path);
        var entry = JsonSerializer.Deserialize<Enrollment>(Vault.ReadBounded(path, 32768)) ?? throw new InvalidDataException("Invalid Windows Hello enrollment. Use the vault password and set it up again.");
        if (entry.Version != 1 || entry.VaultId != vault.Header.Id || entry.HeaderHash != HeaderHash(vault)
            || entry.Credential == null || entry.Credential.Length is < 1 or > 4096 || entry.Salt == null || entry.Salt.Length != 32
            || entry.WrappedKey == null || entry.WrappedKey.Length is < 32 or > 1024)
            throw new InvalidDataException("Windows Hello enrollment does not match this vault. Use its password and set up Hello again.");
        return entry;
    }
    private static void Save(Vault vault, Enrollment entry)
    {
        string path = EnrollmentPath(vault), directory = Path.GetDirectoryName(path)!;
        CheckPath(path);
        Directory.CreateDirectory(Vault.LocalRoot);
        if (!Directory.Exists(directory)) SecurityFilesystem.CreatePrivateDirectory(directory);
        CheckPath(path);
        string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
        string? previous = null;
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { output.Write(JsonSerializer.SerializeToUtf8Bytes(entry)); output.Flush(true); }
            // Preserve the old record, including a damaged one, on re-enrollment.
            if (File.Exists(path))
            {
                previous = path + ".previous-" + Guid.NewGuid().ToString("N");
                File.Move(path, previous);
            }
            File.Move(temporary, path);
        }
        catch
        {
            if (previous != null && !File.Exists(path) && !Directory.Exists(path)) File.Move(previous, path);
            throw;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    private static void CheckPath(string path)
    {
        for (var parent = new DirectoryInfo(Path.GetDirectoryName(path)!); parent != null; parent = parent.Parent)
            if (parent.Exists && (parent.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Windows Hello storage cannot use a linked folder.");
        if (Directory.Exists(path) || File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("The Windows Hello enrollment path is occupied or linked. It was preserved.");
    }
}
