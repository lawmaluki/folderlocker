using System.ComponentModel;
using System.Reflection;
using System.Security.Cryptography;
using Folderlock;

internal static class Program
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static int checks;

    [STAThread]
    private static int Main()
    {
        Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string output = Path.GetFullPath(Path.Combine("artifacts", "keyboard-tests", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(output);
        string priorRoot = Vault.LocalRoot;
        Vault.LocalRoot = Path.Combine(output, "local-state");
        try
        {
            // A real UI message loop keeps async button continuations on the UI
            // thread even when a nested offscreen window is opened and disposed.
            using var host = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-30000, -30000), ShowInTaskbar = false };
            Exception? failure = null;
            host.Shown += (_, _) =>
            {
                try
                {
                    Dashboard(output);
                    Compact();
                    using var reference = new KeyboardShortcutsDialog(false);
                    ShowOffscreen(reference);
                    using var image = new Bitmap(reference.Width, reference.Height);
                    reference.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                    image.Save(Path.Combine(output, "shortcuts.png"));
                    Check(reference.Controls.OfType<FlowLayoutPanel>().Single().AutoScroll, "Shortcut reference scrolls instead of clipping help");
                }
                catch (Exception error) { failure = error; }
                finally { host.Close(); }
            };
            Application.Run(host);
            if (failure != null) throw new InvalidOperationException("Shortcut check failed", failure);
            Console.WriteLine($"Passed {checks} keyboard checks. Synthetic fixtures and capture: {output}");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { Vault.LocalRoot = priorRoot; }
    }

    private static void Dashboard(string output)
    {
        using var window = new MainWindow();
        ShowOffscreen(window);
        Refresh(window);
        Keys lockKeys = Keys.Control | Keys.Shift | Keys.L;
        Check(Dispatch(window, lockKeys) && Get(window, "key") == null, "Lock shortcut with no selection stays unavailable");
        Check(!Dispatch(window, Keys.Control | Keys.C), "Copy shortcut remains available to the focused control");
        Check(!Dispatch(window, Keys.Control | Keys.Shift | Keys.Alt | Keys.L), "Extra modifiers do not accidentally lock");
        // Real encrypted round trip through the dashboard's shortcut and button handlers.
        const string secret = "Keyboard-test-only-42-river";
        using var vault = Vault.Create(Path.Combine(output, "Keyboard.folderlock"), secret);
        Set(window, "vault", vault);
        Refresh(window);
        Check(Dispatch(window, Keys.Control | Keys.I) && !Directory.Exists(vault.Workspace), "Import shortcut stays unavailable while locked");
        Check(Dispatch(window, Keys.Control | Keys.Shift | Keys.H) && Get(window, "key") == null, "Unconfigured Hello shortcut does not authenticate");
        var password = (TextBox)Get(window, "password")!;
        Check(Dispatch(window, Keys.Control | Keys.Shift | Keys.U) && password.Focused, "Password shortcut focuses the actual dashboard field");
        Check(Get(window, "key") == null, "Focusing the password does not authenticate");
        password.Text = secret;
        ((Button)Get(window, "unlock")!).PerformClick();
        PumpUntil(() => !(bool)Get(window, "busy")!);
        Check(Get(window, "key") != null && Directory.Exists(vault.Workspace), "Existing unlock button restores a working session");
        Check(Dispatch(window, Keys.Control | Keys.N) && ReferenceEquals(Get(window, "vault"), vault), "Create-vault shortcut cannot switch an open session");
        Check(Dispatch(window, Keys.Control | Keys.O) && ReferenceEquals(Get(window, "vault"), vault), "Open-vault shortcut cannot switch an open session");
        File.WriteAllText(Path.Combine(vault.Workspace, "note.txt"), "keyboard round-trip content");
        Set(window, "busy", true);
        Check(Dispatch(window, lockKeys) && Directory.Exists(vault.Workspace), "Busy guard blocks keyboard locking");
        Set(window, "busy", false);
        Set(window, "closing", true);
        Check(Dispatch(window, lockKeys) && Directory.Exists(vault.Workspace), "Closing guard blocks keyboard actions");
        Set(window, "closing", false);
        window.Enabled = false;
        Check(Dispatch(window, lockKeys) && Directory.Exists(vault.Workspace), "Disabled/modal owner cannot receive a lock action");
        window.Enabled = true;
        using (var other = new Form())
        {
            ShowOffscreen(other); other.Activate(); Application.DoEvents();
            Check(Dispatch(window, lockKeys) && Directory.Exists(vault.Workspace), "Another active window cannot trigger dashboard shortcuts");
        }
        window.Activate(); Application.DoEvents();
        Check(Dispatch(window, lockKeys), "Dashboard handles Ctrl+Shift+L");
        PumpUntil(() => !(bool)Get(window, "busy")!);
        Check(Get(window, "key") == null && !Directory.Exists(vault.Workspace), "Lock hotkey finishes locking and removes the working copy");
        Check((bool)Get(window, "lockVerified")! && Get(window, "lastError") == null, "Lock hotkey reports verified success");
        Refresh(window);
        window.Activate(); Application.DoEvents();
        Dispatch(window, Keys.Control | Keys.Shift | Keys.U);
        Check(((Button)Get(window, "unlock")!).Enabled && password.Enabled && password.Focused,
            "Password and unlock controls are available again after hotkey locking");
        password.Text = secret;
        ((Button)Get(window, "unlock")!).PerformClick();
        PumpUntil(() => !(bool)Get(window, "busy")!);
        Check(File.ReadAllText(Path.Combine(vault.Workspace, "note.txt")) == "keyboard round-trip content", "Changes survive hotkey lock and password unlock");
        Dispatch(window, lockKeys);
        PumpUntil(() => !(bool)Get(window, "busy")!);
        Check(Get(window, "key") == null, "Repeated lock/unlock cycle finishes closed");
        bool showedHelp = false;
        using var closeHelp = new System.Windows.Forms.Timer { Interval = 50 };
        closeHelp.Tick += (_, _) =>
        {
            var help = Application.OpenForms.OfType<KeyboardShortcutsDialog>().FirstOrDefault();
            if (help == null) return;
            showedHelp = true; closeHelp.Stop(); help.Close();
        };
        closeHelp.Start();
        Dispatch(window, Keys.F1);
        Check(showedHelp && Get(window, "key") == null, "F1 opens and dismisses the actual shortcut reference without changing the session");
        using var dashboardImage = new Bitmap(window.Width, window.Height);
        window.DrawToBitmap(dashboardImage, new Rectangle(Point.Empty, dashboardImage.Size));
        dashboardImage.Save(Path.Combine(output, "dashboard.png"));
    }

    private static void Compact()
    {
        bool opened = false, hello = false;
        QuickVaultState state = new("Disposable.folderlock", false, false, false, null, false,
            HelloEnrolled: true, HelloAvailable: false);
        using var dialog = new QuickVaultDialog(() => state,
            _ => Task.FromResult(true), () => Task.CompletedTask, () => opened = true, () => { },
            _ => Task.FromResult(false), () => { hello = true; return Task.FromResult(true); });
        ShowOffscreen(dialog);
        Check(Dispatch(dialog, Keys.Control | Keys.Shift | Keys.U) && ((TextBox)Get(dialog, "password")!).Focused,
            "Password shortcut focuses the compact field");
        Check(Dispatch(dialog, Keys.Control | Keys.E) && !opened, "Compact Open files hotkey respects locked state");
        Check(Dispatch(dialog, Keys.Control | Keys.Shift | Keys.H) && !hello, "Unavailable Hello shortcut cannot bypass availability");
        state = state with { Authenticated = true, Open = true };
        typeof(QuickVaultDialog).GetMethod("RefreshState", Private)!.Invoke(dialog, null);
        Dispatch(dialog, Keys.Control | Keys.E);
        Check(opened, "Compact Open files shortcut invokes the existing open callback");
        opened = false; Set(dialog, "running", true);
        Dispatch(dialog, Keys.Control | Keys.E);
        Check(!opened, "Compact running guard blocks repeated actions");
        Set(dialog, "running", false);
        state = state with { Authenticated = false, Open = false, HelloAvailable = true };
        typeof(QuickVaultDialog).GetMethod("RefreshState", Private)!.Invoke(dialog, null);
        Dispatch(dialog, Keys.Control | Keys.Shift | Keys.H);
        Check(hello && opened, "Configured Hello shortcut uses the existing verified-unlock callback");
        Check(Dispatch(dialog, Keys.Control | Keys.N), "Dashboard-only shortcut is consumed in compact dialog");
        Check(!Dispatch(dialog, Keys.Control | Keys.V), "Paste remains available in the password field");
    }

    private static bool Dispatch(Form form, Keys keys)
    {
        object[] args = { Message.Create(form.Handle, 0x100, IntPtr.Zero, IntPtr.Zero), keys };
        return (bool)form.GetType().GetMethod("ProcessCmdKey", Private)!.Invoke(form, args)!;
    }
    private static object? Get(Form form, string field) => form.GetType().GetField(field, Private)!.GetValue(form);
    private static void Set(Form form, string field, object? value) => form.GetType().GetField(field, Private)!.SetValue(form, value);
    private static void Refresh(MainWindow form) => ((Task)typeof(MainWindow).GetMethod("RefreshState", Private)!.Invoke(form, null)!).GetAwaiter().GetResult();
    private static void PumpUntil(Func<bool> done)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        do { Application.DoEvents(); Thread.Sleep(10); } while (!done() && timer.Elapsed < TimeSpan.FromSeconds(20));
        Check(done(), "Async keyboard action completed within the test timeout");
    }
    private static void ShowOffscreen(Form form)
    {
        // Suppress only startup hooks: no real app instance, IPC or recovery prompts.
        var events = (EventHandlerList)typeof(Component).GetProperty("Events", Private)!.GetValue(form)!;
        if (form is MainWindow)
            foreach (var field in typeof(Form).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
                .Where(f => f.Name.Contains("shown", StringComparison.OrdinalIgnoreCase) && f.FieldType == typeof(object)))
                events[field.GetValue(null)!] = null;
        form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-30000, -30000);
        form.ShowInTaskbar = false; form.Show(); form.Activate(); Application.DoEvents();
    }
    private static void Check(bool result, string message)
    {
        if (!result) throw new InvalidOperationException(message);
        checks++; Console.WriteLine("PASS: " + message);
    }
}
