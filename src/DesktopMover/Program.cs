using DesktopMover.Core;
using Microsoft.Win32;

namespace DesktopMover;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var exe = Environment.ProcessPath ?? Application.ExecutablePath;
        var settingsFile = Settings.FilePath(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

        if (args.Length == 1 && args[0].Equals("--uninstall", StringComparison.OrdinalIgnoreCase))
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Autostart.RunKey, writable: true))
                key?.DeleteValue(Autostart.ValueName, throwOnMissingValue: false);
            var dir = Path.GetDirectoryName(settingsFile)!;
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            MessageBox.Show("Desktop Mover no longer starts with Windows and its settings are removed. You can delete the program folder now.", "Desktop Mover");
            return 0;
        }

        using var single = new Mutex(true, @"Local\DesktopMover-one-copy", out var first);
        if (!first)
        {
            MessageBox.Show("Desktop Mover is already running (look for its icon next to the clock).", "Desktop Mover");
            return 0;
        }

        Application.Run(new TrayContext(settingsFile, exe, DetectSupport()));
        return 0;
    }

    private static Support DetectSupport()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var build = int.TryParse(key?.GetValue("CurrentBuildNumber") as string, out var b) ? b : Environment.OSVersion.Version.Build;
        var ubr = key?.GetValue("UBR") is int u ? u : 0;
        var server = string.Equals(key?.GetValue("InstallationType") as string, "Server", StringComparison.OrdinalIgnoreCase);
        return Builds.Lookup(build, ubr, server);
    }
}
