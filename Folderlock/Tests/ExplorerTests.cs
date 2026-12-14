using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Folderlock.Tests;

internal static class ExplorerTests
{
    private static int passed;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAILED: " + name);
        passed++; Console.WriteLine("PASS: " + name);
    }
    private static void Reject(Action action, string name)
    {
        try { action(); }
        catch (Exception error) when (error is ArgumentException or InvalidDataException or System.Text.Json.JsonException or DirectoryNotFoundException)
        { Check(true, name); return; }
        throw new Exception("FAILED: accepted " + name);
    }
    internal static void Run()
    {
        passed = 0;
        string root = Path.Combine(Environment.CurrentDirectory, "Folderlock-explorer-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string priorLocalRoot = Vault.LocalRoot;
        Vault.LocalRoot = Path.Combine(root, "state");
        try
        {
            var request = LaunchRequest.Parse(new[] { "--explorer", Path.Combine(root, "Nairobi & notes Ω") + "\\" });
            Check(request.Path!.EndsWith("Nairobi & notes Ω", StringComparison.Ordinal), "Explorer path preserves Unicode and shell characters");
            Check(LaunchRequest.Decode(request.Encode()) == request, "request framing preserves action and selected path");
            Check(LaunchRequest.Parse(Array.Empty<string>()).Action == "show", "empty launch brings forward the dashboard");
            Reject(() => LaunchRequest.Parse(new[] { "--lock", root }), "unattended lock command rejected");
            Reject(() => LaunchRequest.Parse(new[] { "--open", root, "password" }), "command-line credential rejected");
            foreach (string path in new[] { "relative", @"C:relative", @"\\server\share\folder", @"\\?\C:\folder", "C:\\bad\"quote", "C:\\line\nbreak", "C:\\folder:stream" })
                Reject(() => LaunchRequest.NormalizePath(path), "unsafe Explorer path rejected: " + path.Replace('\n', ' '));
            Reject(() => LaunchRequest.Decode(Encoding.UTF8.GetBytes("{\"Action\":\"delete\",\"Path\":null}")), "unknown IPC action rejected");
            Reject(() => LaunchRequest.Decode(new byte[LaunchRequest.MaximumBytes + 1]), "oversized IPC payload rejected");
            Check(!Encoding.UTF8.GetString(request.Encode()).Contains("password", StringComparison.OrdinalIgnoreCase), "navigation request carries no credential field");
            PipeChecks(request).GetAwaiter().GetResult();
            ShortcutChecks(root);
            IncompleteSiblingChecks(root);
            DownloadMarkerChecks(root);
            Console.WriteLine("Passed " + passed + " Explorer integration checks.");
        }
        finally { Vault.LocalRoot = priorLocalRoot; Vault.DeleteManaged(root, Environment.CurrentDirectory); }
    }
    private static void DownloadMarkerChecks(string root)
    {
        string source = Path.Combine(root, "downloaded PDF"); Directory.CreateDirectory(source);
        string file = Path.Combine(source, "report.pdf");
        File.WriteAllText(file, "test PDF contents");
        File.WriteAllText(file + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        ProtectedFolder.ValidateSource(source);
        Check(AlternateStreams.Names(file).SequenceEqual(new[] { "Zone.Identifier" }), "preflight accepts the Windows download marker for version 3");
        Check(!Directory.Exists(source + ".folderlock"), "download-marker preflight creates no vault until confirmed");
        Check(File.ReadAllText(file) == "test PDF contents" && File.ReadAllText(file + ":Zone.Identifier") == "[ZoneTransfer]\r\nZoneId=3\r\n",
            "preflight preserves file content and download-origin warning");
    }
    private static void IncompleteSiblingChecks(string root)
    {
        string source = Path.Combine(root, "incomplete sibling"); Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "keep.txt"), "verified original contents");
        string sibling = source + ".folderlock"; Directory.CreateDirectory(sibling);
        File.WriteAllText(Path.Combine(sibling, ".lease"), "preserve old residue");
        var request = LaunchRequest.Parse(new[] { "--explorer", source });
        var selection = ExplorerSelection.Resolve(request);
        Check(selection.SourcePath == source && selection.VaultPath == null && selection.IncompleteSibling,
            "lease-only sibling routes to explicit preservation prompt for original");
        var direct = ExplorerSelection.Resolve(LaunchRequest.Parse(new[] { "--open", sibling }));
        Check(direct.VaultPath == sibling && direct.SourcePath == null,
            "opening incomplete vault never guesses an original to encrypt");
        Check(!ExplorerSelection.HasOpeningMetadata(sibling), "lease file alone does not identify an openable vault");
        File.WriteAllText(Path.Combine(sibling, "vault.json"), "old header fixture");
        Check(ExplorerSelection.Resolve(request).IncompleteSibling, "missing current pointer offers preservation path");
        File.WriteAllText(Path.Combine(sibling, "current"), "old snapshot fixture");
        Check(ExplorerSelection.Resolve(request).VaultPath == sibling, "complete metadata markers route to authenticated vault loading");
        File.Delete(Path.Combine(sibling, "vault.json"));
        Check(ExplorerSelection.Resolve(request).IncompleteSibling, "missing header with current marker offers preservation path");
        Check(File.ReadAllText(Path.Combine(source, "keep.txt")) == "verified original contents"
            && File.ReadAllText(Path.Combine(sibling, ".lease")) == "preserve old residue", "routing performs no changes to original or old sibling");
        using var replacement = ProtectedFolder.Prepare(source, "replacement test passphrase!", preserveExisting: true).Vault;
        var folder = new ProtectedFolder(replacement);
        byte[] key = replacement.PasswordKey("replacement test passphrase!");
        try
        {
            folder.Lock(key);
            Check(!Directory.Exists(source) && replacement.Root != sibling
                && File.ReadAllText(Path.Combine(sibling, ".lease")) == "preserve old residue"
                && File.ReadAllText(Path.Combine(sibling, "current")) == "old snapshot fixture",
                "replacement locks original into unique vault while preserving incomplete sibling");
            folder.Unlock(key);
            Check(File.ReadAllText(Path.Combine(source, "keep.txt")) == "verified original contents", "replacement restores original contents after lease-only sibling failure");
        }
        finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(key); }
    }
    private static async Task PipeChecks(LaunchRequest request)
    {
        string pipe = "Folderlock-test-" + Guid.NewGuid().ToString("N");
        LaunchRequest? received = null;
        using var server = new InstanceRequests(value => { received = value; return true; }, pipe);
        Check(await InstanceRequests.Send(request, pipe) && received == request, "current-user pipe delivers navigation request");
        using (var bad = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
        {
            await bad.ConnectAsync(2000);
            byte[] length = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(length, int.MaxValue);
            await bad.WriteAsync(length);
        }
        Check(await InstanceRequests.Send(request, pipe), "server accepts next client after oversized frame rejection");
        using (var bad = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
        {
            await bad.ConnectAsync(2000);
            byte[] body = Encoding.UTF8.GetBytes("{bad json"), length = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(length, body.Length);
            await bad.WriteAsync(length); await bad.WriteAsync(body);
        }
        Check(await InstanceRequests.Send(request, pipe), "server survives malformed JSON");
        using (var stalled = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
        {
            await stalled.ConnectAsync(2000);
            byte[] length = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(length, 100);
            await stalled.WriteAsync(length);
            Check(await InstanceRequests.Send(request, pipe), "incomplete request times out without blocking the next client indefinitely");
        }
        string busyPipe = pipe + "-busy";
        using (var busy = new InstanceRequests(_ => false, busyPipe))
            Check(!await InstanceRequests.Send(request, busyPipe), "busy app rejects rather than silently queues repeated prompts");
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("--request-client"); start.ArgumentList.Add(pipe); start.ArgumentList.Add(request.Path!);
        using var client = Process.Start(start)!;
        using var deadline = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
        await client.WaitForExitAsync(deadline.Token);
        Check(client.ExitCode == 0 && received?.Action == "open" && received.Path == request.Path, "second process forwards selected vault to the first process");
    }
    private static void ShortcutChecks(string root)
    {
        string vault = Path.Combine(root, "Test & Ω.folderlock"); Directory.CreateDirectory(vault);
        File.WriteAllText(Path.Combine(vault, "vault.json"), "test fixture; no real data");
        string executable = Environment.ProcessPath!;
        string link = VaultShortcut.Create(vault, executable);
        Check(File.Exists(link) && Path.GetDirectoryName(link) == root, "vault shortcut is created beside the encrypted directory");
        var item = ShellShortcut.Read(link);
        Check(string.Equals(item.Target, executable, StringComparison.OrdinalIgnoreCase), "shortcut launches the expected executable");
        Check(item.Arguments == "--open \"" + vault + "\"", "shortcut quotes the Unicode vault path without a shell command");
        Check(VaultShortcut.Create(vault, executable) == link, "repeated shortcut creation reuses the matching link");
        File.Delete(link); File.WriteAllText(link, "existing unrelated file");
        string alternate = VaultShortcut.Create(vault, executable);
        Check(alternate != link && File.ReadAllText(link) == "existing unrelated file", "shortcut creation preserves an existing unrelated file");
        Reject(() => VaultShortcut.Create(Path.Combine(root, "missing.folderlock"), executable), "missing vault does not create a misleading shortcut");
    }
}
