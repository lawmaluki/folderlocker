using System.Drawing.Imaging;
using System.ComponentModel;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Folderlock;

// Documentation tooling only. Render the real controls in an offscreen window
// without starting the app's IPC server or invoking interactive dialogs. Crypto and
// filesystem operations run against a newly created, disposable fixture.
internal static class Program
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly List<object> Scenes = new();

    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetColorMode(SystemColorMode.Dark);
        string output = Path.GetFullPath(args.Single());
        // Never reuse a sample folder or delete a caller-supplied tree.
        if (Directory.Exists(output)) throw new IOException("Choose a new capture directory.");
        Directory.CreateDirectory(output);
        string sample = Path.Combine(output, "Demo files");
        Directory.CreateDirectory(Path.Combine(sample, "Notes"));
        File.WriteAllText(Path.Combine(sample, "Welcome.txt"), "Disposable Folderlock walkthrough file.\n");
        File.WriteAllText(Path.Combine(sample, "Notes", "Checklist.txt"), "Lock, unlock, verify, and lock again.\n");
        var hashes = Hashes(sample);
        // Public, disposable demonstration credential. Never use it for real data.
        const string secret = "Demo-only-river-lantern-42";
        byte[]? dataKey = null;
        using var window = new MainWindow();
        window.FormBorderStyle = FormBorderStyle.None;
        window.ClientSize = new Size(1100, 810);
        _ = window.Handle;
        Capture(window, output, "01-dashboard", sample, "Start with disposable files", false);

        Type dialogType = typeof(MainWindow).Assembly.GetType("Folderlock.PasswordDialog", true)!;
        using (var credentials = (Form)Activator.CreateInstance(dialogType, new object[] { true })!)
        {
            credentials.FormBorderStyle = FormBorderStyle.None;
            ((TextBox)dialogType.GetField("first", Private)!.GetValue(credentials)!).Text = secret;
            ((TextBox)dialogType.GetField("second", Private)!.GetValue(credentials)!).Text = secret;
            Render(credentials, Path.Combine(output, "02-password.png"));
        }

        Type helloDialogType = typeof(MainWindow).Assembly.GetType("Folderlock.HelloSetupDialog", true)!;
        using (var hello = (Form)Activator.CreateInstance(helloDialogType, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            binder: null, args: new object[] { false }, culture: null)!)
        {
            hello.FormBorderStyle = FormBorderStyle.None;
            Render(hello, Path.Combine(output, "02b-hello-setup.png"));
        }

        ProtectedFolder folder = ProtectedFolder.Prepare(sample, secret);
        try
        {
            dataKey = folder.Vault.PasswordKey(secret);
            Set(window, "vault", folder.Vault);
            Set(window, "protectedFolder", folder);
            folder.Lock(dataKey);
            Require(!Directory.Exists(sample), "Original removed after verified lock");
            Require(!folder.Vault.HasWorkspace && folder.Vault.PendingCleanup.Length == 0, "No accessible working copies");
            CryptographicOperations.ZeroMemory(dataKey); dataKey = null;
            Set(window, "lockVerified", true);
            Capture(window, output, "03-locked", sample, "Encrypted snapshot verified; original folder absent", true);

            ((TextBox)Get(window, "password")!).Text = secret;
            Capture(window, output, "04-unlock", sample, "Enter the vault password", true);
            // Use the actual dashboard unlock handler, not a simulated status change.
            Invoke(window, "UnlockPassword");
            dataKey = (byte[])Get(window, "key")!;
            Verify(sample, hashes);
            Capture(window, output, "05-open", sample, "Original sample files restored with matching SHA-256", true);

            File.AppendAllText(Path.Combine(sample, "Notes", "Checklist.txt"), "Edited while open.\n");
            hashes = Hashes(sample);
            Invoke(window, "LockVault"); dataKey = null;
            Require(!Directory.Exists(sample), "Original absent after relocking edits");
            Capture(window, output, "06-relocked", sample, "Edits saved and verified; original folder absent", true);

            // Verify edited bytes survived a second encrypted round trip.
            ((TextBox)Get(window, "password")!).Text = secret;
            Invoke(window, "UnlockPassword");
            dataKey = (byte[])Get(window, "key")!;
            Verify(sample, hashes);
            string restored = folder.RemoveProtection(dataKey);
            Verify(restored, hashes);
            Require(Directory.Exists(folder.Vault.Root), "Final encrypted backup retained");
            string backup = folder.Vault.Root;
            typeof(MainWindow).GetMethod("FinishRemoval", Private)!.Invoke(window, new object[] { restored, backup });
            dataKey = null;
            Capture(window, output, "07-removed", sample, "Ordinary folder accessible; final encrypted backup retained", true);
        }
        finally
        {
            if (dataKey != null) CryptographicOperations.ZeroMemory(dataKey);
            Set(window, "key", null);
            folder.Vault.Dispose();
        }
        File.WriteAllText(Path.Combine(output, "capture.json"), JsonSerializer.Serialize(new
        {
            method = "Actual WinForms controls rendered offscreen; disposable encrypted filesystem round trip. Not a live desktop recording.",
            createdUtc = DateTimeOffset.UtcNow,
            assemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(MainWindow).Assembly.Location))),
            dimensions = new[] { 1100, 810 },
            scenes = Scenes,
            verification = "Original and edited file hashes matched after unlock; locked original absent; no staging leftovers; removal retained final encrypted backup."
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Capture and filesystem verification passed: " + output);
    }

    private static object? Get(MainWindow window, string field) => typeof(MainWindow).GetField(field, Private)!.GetValue(window);
    private static void Set(MainWindow window, string field, object? value) => typeof(MainWindow).GetField(field, Private)!.SetValue(window, value);
    private static void Invoke(MainWindow window, string method)
    {
        // No UI message loop runs for offscreen capture. Let asynchronous
        // continuations complete without waiting for that loop.
        SynchronizationContext.SetSynchronizationContext(null);
        ((Task)typeof(MainWindow).GetMethod(method, Private)!.Invoke(window, null)!).GetAwaiter().GetResult();
    }
    private static void Capture(MainWindow window, string output, string name, string sample, string check, bool encrypted)
    {
        typeof(MainWindow).GetMethod("RefreshState", Private)!.Invoke(window, null);
        string badge = ((Control)Get(window, "statusBadge")!).Text;
        string? expected = name switch
        {
            "03-locked" or "04-unlock" or "06-relocked" => "LOCKED",
            "05-open" => "UNLOCKED", "07-removed" => "UNPROTECTED", _ => null
        };
        if (expected != null)
        {
            Require(badge == expected, "Dashboard badge matches " + expected);
            string root = (Get(window, "vault") as Vault)?.Root ?? (string)Get(window, "retainedVaultPath")!;
            string suffix = expected == "LOCKED" ? "Locked" : expected == "UNLOCKED" ? "Open" : "Removed";
            Require(File.ReadAllText(Path.Combine(root, "desktop.ini"), System.Text.Encoding.Unicode).Contains("Folderlock-" + suffix + ".ico"),
                "Explorer folder indicator matches " + expected);
        }
        Render(window, Path.Combine(output, name + ".png"));
        Scenes.Add(new { name, check, originalPresent = Directory.Exists(sample), encryptedPresent = encrypted,
            status = ((Control)Get(window, "status")!).Text, badge,
            files = Directory.Exists(sample) ? Directory.GetFiles(sample, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(sample, f)).ToArray() : Array.Empty<string>() });
    }
    private static void Render(Form form, string path)
    {
        if (!form.Visible)
        {
            // Prevent the dashboard's startup IPC/recovery hooks from running.
            var events = (EventHandlerList)typeof(Component).GetProperty("Events", Private)!.GetValue(form)!;
            foreach (var field in typeof(Form).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
                .Where(f => f.Name.Contains("shown", StringComparison.OrdinalIgnoreCase) && f.FieldType == typeof(object)))
                events[field.GetValue(null)!] = null;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-30000, -30000);
            form.ShowInTaskbar = false;
            form.Show();
        }
        _ = form.Handle;
        void Create(Control control) { control.CreateControl(); foreach (Control child in control.Controls) Create(child); }
        Create(form); form.PerformLayout();
        using var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
        form.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
        image.Save(path, ImageFormat.Png);
    }
    private static Dictionary<string, string> Hashes(string root) => Directory.GetFiles(root, "*", SearchOption.AllDirectories)
        .ToDictionary(f => Path.GetRelativePath(root, f), f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))));
    private static void Verify(string root, Dictionary<string, string> expected) => Require(
        JsonSerializer.Serialize(Hashes(root).OrderBy(x => x.Key)) == JsonSerializer.Serialize(expected.OrderBy(x => x.Key)), "Restored file SHA-256 hashes match");
    private static void Require(bool passed, string message)
    { if (!passed) throw new InvalidOperationException(message); Console.WriteLine("PASS: " + message); }
}
