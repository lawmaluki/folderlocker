using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Windows.Security.Credentials.UI;

namespace Folderlock;

// Convenience access: DPAPI is user-account-bound, NOT cryptographically gated by biometrics.
// A process already running as this Windows user can bypass the consent UI and use DPAPI.
public static class HelloService
{
    private static string PathFor(Vault vault) => Path.Combine(Vault.LocalRoot, "Hello", vault.Header.Id + ".key");
    private static byte[] Entropy(Vault vault) => Encoding.UTF8.GetBytes("Folderlock/Hello/v1/" + vault.Header.Id);
    public static bool Enrolled(Vault vault) => File.Exists(PathFor(vault));
    public static async Task<bool> Available() => await UserConsentVerifier.CheckAvailabilityAsync() == UserConsentVerifierAvailability.Available;
    private static async Task Verify(IntPtr window, string message)
    {
        var result = await UserConsentVerifierInterop.RequestVerificationForWindowAsync(window, message);
        if (result != UserConsentVerificationResult.Verified) throw new InvalidOperationException("Windows Hello did not approve access: " + result);
    }
    public static async Task Enroll(Vault vault, byte[] key, IntPtr window)
    {
        await Verify(window, "Enable Windows Hello for Folderlock");
        string path = PathFor(vault); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Vault.SafeTree(Path.GetDirectoryName(path)!);
        Vault.AtomicWrite(path, ProtectedData.Protect(key, Entropy(vault), DataProtectionScope.CurrentUser));
    }
    public static async Task<byte[]> Unlock(Vault vault, IntPtr window)
    {
        await Verify(window, "Unlock your Folderlock vault");
        byte[] key = ProtectedData.Unprotect(Vault.ReadBounded(PathFor(vault), 16384), Entropy(vault), DataProtectionScope.CurrentUser);
        try { vault.ReadManifest(key); return key; }
        catch { CryptographicOperations.ZeroMemory(key); throw; }
    }
    public static void Disable(Vault vault) => File.Delete(PathFor(vault));
}
