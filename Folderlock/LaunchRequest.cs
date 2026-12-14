using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Folderlock;

// Requests are navigation only. No credentials or unattended file operations cross this boundary.
internal sealed record LaunchRequest(string Action, string? Path)
{
    internal const int MaximumBytes = 16384;
    internal static LaunchRequest Parse(string[] args)
    {
        if (args.Length == 0) return new("show", null);
        if (args.Length != 2 || args[0] is not ("--explorer" or "--open"))
            throw new ArgumentException("Use Folderlock.exe, --explorer <folder>, or --open <vault folder>. Passwords must be entered in the app.");
        return new(args[0][2..], NormalizePath(args[1]));
    }
    internal static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 4096 || path.Any(c => char.IsControl(c) || c == '"')
            || !System.IO.Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)
            || path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\'
            || path.AsSpan(2).Contains(':'))
            throw new ArgumentException("Choose an absolute local drive folder path. Network, device and relative paths are not supported.");
        return System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path));
    }
    internal byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);
    internal static LaunchRequest Decode(byte[] data)
    {
        if (data.Length == 0 || data.Length > MaximumBytes) throw new InvalidDataException("Invalid request size.");
        var request = JsonSerializer.Deserialize<LaunchRequest>(data) ?? throw new InvalidDataException("Missing request.");
        if (request.Action == "show" && request.Path == null) return request;
        if (request.Action is not ("explorer" or "open") || request.Path == null) throw new InvalidDataException("Unknown request.");
        return request with { Path = NormalizePath(request.Path) };
    }
}
