using System;
using System.ComponentModel;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using DSInternals.Win32.WebAuthn;
using DSInternals.Win32.WebAuthn.COSE;

namespace Folderlock;

internal sealed class WindowsHelloAuthenticator : IHelloAuthenticator
{
    // A local native-app relying-party identifier. No server or network call is used.
    internal const string RelyingParty = "folden.local";
    public HelloAvailability Availability
    {
        get
        {
            try
            {
                if (!WebAuthnApi.IsAvailable || (int?)WebAuthnApi.ApiVersion < 8 || !WebAuthnApi.IsPsuedoRandomFunctionSupported)
                    return new(false, "Windows Hello encryption unlock requires a newer Windows WebAuthn API. Use the vault password.");
                return WebAuthnApi.IsUserVerifyingPlatformAuthenticatorAvailable
                    ? new(true, "Windows Hello PIN, face or fingerprint; encryption-secret support is checked during setup.")
                    : new(false, "Windows Hello is not configured or available for this Windows account. Use the vault password.");
            }
            catch { return new(false, "Windows Hello is unavailable. Use the vault password."); }
        }
    }

    internal static PublicKeyCredentialCreationOptions CreationOptions(string name, byte[] salt, byte[] challenge) => new()
    {
        RelyingParty = new RelyingPartyInformation { Id = RelyingParty, Name = "Folden local vault unlock" },
        User = new UserInformation { Id = RandomNumberGenerator.GetBytes(32), Name = "Folden vault", DisplayName = name },
        Challenge = challenge, TimeoutMilliseconds = 60000,
        PublicKeyCredentialParameters = new[] { new PublicKeyCredentialParameter(Algorithm.ES256, "public-key") },
        AuthenticatorSelection = new AuthenticatorSelectionCriteria
        {
            AuthenticatorAttachment = AuthenticatorAttachment.Platform,
            UserVerificationRequirement = UserVerificationRequirement.Required,
            ResidentKey = ResidentKeyRequirement.Discouraged
        },
        Attestation = AttestationConveyancePreference.None,
        Extensions = new AuthenticationExtensionsClientAttestationInputs
        {
            CredProtect = UserVerification.Required, EnforceCredProtect = true,
            Prf = new PRFAttestationInputs { Eval = new PRFValues { First = salt } }
        }
    };

    public async Task<byte[]> Register(string displayName, byte[] salt, IntPtr owner)
    {
        byte[] challenge = RandomNumberGenerator.GetBytes(32);
        AttestationPublicKeyCredential? response = null;
        try
        {
            response = await new WebAuthnApi().AuthenticatorMakeCredentialAsync(CreationOptions(displayName, salt, challenge), windowHandle: new WindowHandle(owner));
            ValidateResponse(response.Type, response.AuthenticatorAttachment, response.Response.ClientData,
                RegistrationData(response.Response), challenge, "webauthn.create");
            if (response.Id.Length is < 1 or > 4096 || response.ClientExtensionResults?.Prf?.Enabled != true)
                throw new NotSupportedException("This Windows Hello provider does not support protected encryption secrets. Password unlock remains available.");
            return (byte[])response.Id.Clone();
        }
        catch (Exception error) when (IsCanceled(error)) { throw new OperationCanceledException("Windows Hello setup was canceled."); }
        catch (NotSupportedException) { throw; }
        catch (Exception) { throw new InvalidOperationException("Windows Hello setup did not complete. Use the vault password; update Windows or check Windows Hello settings before retrying."); }
        finally
        {
            Wipe(response?.ClientExtensionResults?.Prf?.Results?.First);
            Wipe(response?.ClientExtensionResults?.Prf?.Results?.Second);
        }
    }

    public async Task<byte[]> Secret(byte[] credential, byte[] salt, IntPtr owner)
    {
        byte[] challenge = RandomNumberGenerator.GetBytes(32);
        AssertionPublicKeyCredential? response = null;
        bool returned = false;
        try
        {
            response = await new WebAuthnApi().AuthenticatorGetAssertionAsync(RelyingParty, challenge,
                UserVerificationRequirement.Required, AuthenticatorAttachment.Platform, timeoutMilliseconds: 60000,
                allowCredentials: new[] { new PublicKeyCredentialDescriptor(credential) },
                extensions: new AuthenticationExtensionsClientAssertionInputs { Prf = new PRFAssertionInputs { Eval = new PRFValues { First = salt } } },
                windowHandle: new WindowHandle(owner));
            ValidateResponse(response.Type, response.AuthenticatorAttachment, response.Response.ClientData,
                response.Response.AuthenticatorData, challenge, "webauthn.get");
            if (!CryptographicOperations.FixedTimeEquals(response.Id, credential)) throw new InvalidOperationException("Windows Hello returned a different credential.");
            byte[]? secret = response.ClientExtensionResults?.Prf?.Results?.First;
            if (secret == null || secret.Length != 32)
                throw new NotSupportedException("This Windows Hello credential cannot provide an encryption secret. Use the vault password.");
            returned = true;
            return secret;
        }
        catch (Exception error) when (IsCanceled(error)) { throw new OperationCanceledException("Windows Hello unlock was canceled."); }
        catch (NotSupportedException) { throw; }
        catch (Exception) { throw new InvalidOperationException("Windows Hello could not unlock this vault. Use its password and set up Windows Hello again if necessary."); }
        finally
        {
            if (!returned) Wipe(response?.ClientExtensionResults?.Prf?.Results?.First);
            Wipe(response?.ClientExtensionResults?.Prf?.Results?.Second);
        }
    }

    internal static void ValidateResponse(string type, AuthenticatorAttachment attachment, byte[]? clientData,
        byte[]? authData, byte[] challenge, string ceremony)
    {
        if (type != "public-key" || attachment != AuthenticatorAttachment.Platform || clientData == null || clientData.Length > 65536
            || authData == null || authData.Length < 37) throw new InvalidOperationException("Invalid Windows Hello response.");
        // UP and UV are required. Reject backup-eligible/synced credentials so
        // this convenience unlock stays bound to the local platform credential.
        if ((authData[32] & 0x05) != 0x05 || (authData[32] & 0x18) != 0
            || !CryptographicOperations.FixedTimeEquals(authData.AsSpan(0, 32), SHA256.HashData(Encoding.UTF8.GetBytes(RelyingParty))))
            throw new InvalidOperationException("Windows Hello did not return a verified, device-bound credential.");
        using var document = JsonDocument.Parse(clientData);
        var data = document.RootElement;
        string encoded = Convert.ToBase64String(challenge).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        if (data.GetProperty("type").GetString() != ceremony || data.GetProperty("challenge").GetString() != encoded
            || data.GetProperty("origin").GetString() != "https://" + RelyingParty
            || data.TryGetProperty("crossOrigin", out var crossOrigin) && crossOrigin.GetBoolean())
            throw new InvalidOperationException("Windows Hello response did not match this request.");
    }
    internal static byte[] RegistrationData(AuthenticatorAttestationResponse response)
    {
        if (response.AuthenticatorData != null) return response.AuthenticatorData;
        // Some OS responses expose authenticatorData only inside the standard
        // CBOR attestation object. Parse that field with the patched .NET parser.
        if (response.AttestationObject == null || response.AttestationObject.Length > 65536)
            throw new InvalidOperationException("Invalid Windows Hello attestation data.");
        var reader = new CborReader(response.AttestationObject, CborConformanceMode.Strict);
        int? fields = reader.ReadStartMap();
        if (fields is null or > 16) throw new InvalidOperationException("Invalid Windows Hello attestation fields.");
        byte[]? data = null;
        for (int index = 0; index < fields; index++)
        {
            if (reader.ReadTextString() == "authData")
            {
                if (data != null) throw new InvalidOperationException("Duplicate Windows Hello authenticator data.");
                data = reader.ReadByteString();
            }
            else reader.SkipValue();
        }
        reader.ReadEndMap();
        if (reader.BytesRemaining != 0 || data == null) throw new InvalidOperationException("Missing Windows Hello authenticator data.");
        return data;
    }
    private static bool IsCanceled(Exception error) => error is OperationCanceledException
        || error.HResult is unchecked((int)0x800704C7) or unchecked((int)0x80090036)
        || error is Win32Exception native && native.NativeErrorCode is 1223 or unchecked((int)0x80090036);
    private static void Wipe(byte[]? bytes) { if (bytes != null) CryptographicOperations.ZeroMemory(bytes); }
}
