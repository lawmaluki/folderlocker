using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Folderlock;

// One random credential per enrollment. The printable code is only shown during setup.
internal sealed class RecoveryCode : IDisposable
{
    private readonly byte[] secret = RandomNumberGenerator.GetBytes(32);
    internal string Display => string.Join("-", Enumerable.Range(0, 8).Select(i => Convert.ToHexString(secret, i * 4, 4)));

    internal static byte[] Parse(string input)
    {
        Span<char> digits = stackalloc char[64];
        int count = 0;
        try
        {
            foreach (char c in input)
            {
                if (c == '-' || char.IsWhiteSpace(c)) continue;
                if (count >= digits.Length || !Uri.IsHexDigit(c)) throw InvalidCode();
                digits[count++] = c;
            }
            if (count != digits.Length) throw InvalidCode();
            return Convert.FromHexString(digits);
        }
        finally { digits.Clear(); }
    }

    private static FormatException InvalidCode() => new("Enter all eight groups of the recovery code. Only 0–9 and A–F are used.");

    internal bool Matches(string input)
    {
        byte[] bytes;
        try { bytes = Parse(input); }
        catch (FormatException) { return false; }
        try { return CryptographicOperations.FixedTimeEquals(secret, bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal byte[] Seal(byte[] dataKey, byte[] context)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        byte[] record = Blob.Seal(dataKey, secret, context);
        byte[] check = Blob.OpenKey(record, secret, context);
        try
        {
            if (!CryptographicOperations.FixedTimeEquals(dataKey, check)) throw new CryptographicException();
            return record;
        }
        finally { CryptographicOperations.ZeroMemory(check); }
    }

    private bool disposed;
    public void Dispose() { disposed = true; CryptographicOperations.ZeroMemory(secret); }
}

public sealed partial class Vault
{
    private string RecoveryPath => Path.Combine(Root, "recovery.key");
    internal bool HasRecoveryCode => Header.Version == 3 && File.Exists(RecoveryPath);
    private byte[] RecoveryContext => Context("recovery-key-v1")!;

    // Do not overwrite changed, noncanonical or extended metadata during recovery.
    private void CheckRecoveryHeader()
    {
        ObjectDisposedException.ThrowIf(lease.SafeFileHandle.IsClosed, this);
        if (Header.Version != 3) throw new InvalidOperationException("Password recovery requires a version-3 vault.");
        SafeTree(Root);
        string path = Path.Combine(Root, HeaderName);
        if (!ReadBounded(path, 16384).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(Header)))
            throw new IOException("Vault information changed or is unfamiliar. Keep the complete vault and reopen it before retrying.");
    }

    internal void SaveRecoveryRecord(byte[] authenticatedKey, RecoveryCode code)
    {
        CheckRecoveryHeader();
        ReadManifest(authenticatedKey);
        byte[] record = code.Seal(authenticatedKey, RecoveryContext);
        if (File.Exists(RecoveryPath) || Directory.Exists(RecoveryPath))
            throw new IOException("Recovery information already exists. Nothing was replaced.");
        AtomicWrite(RecoveryPath, record, overwrite: false);
    }

    internal byte[] RecoveryKey(string input)
    {
        CheckRecoveryHeader();
        byte[] secret = RecoveryCode.Parse(input);
        try
        {
            byte[] candidate = Blob.OpenKey(ReadBounded(RecoveryPath, 1024), secret, RecoveryContext);
            try { ReadManifest(candidate); return candidate; }
            catch { CryptographicOperations.ZeroMemory(candidate); throw; }
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    // The caller obtains a fresh proof from the recovery code or Windows Hello.
    // Change only the password wrapper. Never restore, move or delete user files here.
    internal void ResetPassword(byte[] authenticatedKey, string password)
    {
        ValidateSecret(password);
        CheckRecoveryHeader();
        ReadManifest(authenticatedKey);
        var next = new VaultHeader { Version = 3, Id = Header.Id, ExistingFolder = Header.ExistingFolder };
        byte[] wrapping = Derive(password, next);
        try
        {
            next.WrappedKey = Blob.Seal(authenticatedKey, wrapping, WrappingContext(next));
            byte[] verified = Blob.OpenKey(next.WrappedKey, wrapping, WrappingContext(next));
            try
            {
                if (!CryptographicOperations.FixedTimeEquals(verified, authenticatedKey)) throw new CryptographicException();
            }
            finally { CryptographicOperations.ZeroMemory(verified); }
        }
        finally { CryptographicOperations.ZeroMemory(wrapping); }

        string path = Path.Combine(Root, HeaderName);
        CheckRecoveryHeader();
        ProtectedFolder.RejectExtraStreams(path);
        AtomicWrite(path, JsonSerializer.SerializeToUtf8Bytes(next));
        Header = next;
    }
}
