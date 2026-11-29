using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Setup
{
    internal const string AppName = "Windows IPTV";
    internal const string ExeName = "WindowsIPTV.exe";
    internal const string UninstallScript = "Uninstall.ps1";
    internal const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WindowsIPTV";

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var directory = Path.Combine(local, "Programs", "WindowsIPTV");
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var desktopLink = Path.Combine(desktop, AppName + ".lnk");
        using (var window = new Form {
            Text = AppName + " Setup", ClientSize = new Size(460, 194), StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            Font = new Font("Segoe UI", 10), Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        })
        {
            var details = new Label {
                Text = "Install Windows IPTV for your Windows account.\r\n\r\nPlayback requires 64-bit VLC 3 in its default location.",
                AutoSize = true, Location = new Point(20, 20)
            };
            var shortcut = new CheckBox {
                Text = "Create a desktop shortcut", AutoSize = true, Location = new Point(20, 99),
                Checked = File.Exists(desktopLink)
            };
            var install = new Button { Text = "Install", AutoSize = true, Location = new Point(253, 145) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, Location = new Point(350, 145) };
            window.Controls.AddRange(new Control[] { details, shortcut, install, cancel });
            window.AcceptButton = install;
            window.CancelButton = cancel;
            install.Click += delegate {
                try
                {
                    Install(directory, programs, desktop, shortcut.Checked);
                    MessageBox.Show(window, "Windows IPTV is ready in the Start menu.", AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    window.Close();
                }
                catch (Exception error)
                {
                    MessageBox.Show(window, "Setup could not finish. Close Windows IPTV and try again.\r\n\r\n" + error.Message,
                        AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            Application.Run(window);
        }
    }

    internal static void Install(string directory, string programs, string desktop, bool desktopShortcut)
    {
        var app = Path.Combine(directory, ExeName);
        var uninstaller = Path.Combine(directory, UninstallScript);
        Directory.CreateDirectory(directory);
        WritePayload(ExeName, app);
        WritePayload(UninstallScript, uninstaller);
        CreateShortcut(Path.Combine(programs, AppName + ".lnk"), app);
        var desktopLink = Path.Combine(desktop, AppName + ".lnk");
        if (desktopShortcut) CreateShortcut(desktopLink, app);
        using (var entry = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            var powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            entry.SetValue("DisplayName", AppName);
            entry.SetValue("Publisher", "CBDesignS");
            entry.SetValue("DisplayVersion", "0.1.5-series-preview.2");
            entry.SetValue("DisplayIcon", app + ",0");
            entry.SetValue("InstallLocation", directory);
            entry.SetValue("UninstallString", "\"" + powershell + "\" -NoProfile -ExecutionPolicy Bypass -File \"" + uninstaller + "\"");
            entry.SetValue("NoModify", 1);
            entry.SetValue("NoRepair", 1);
        }
    }

    internal static void WritePayload(string name, string destination)
    {
        var staging = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var target = File.Create(staging)) source.CopyTo(target);
            if (File.Exists(destination)) File.Replace(staging, destination, null);
            else File.Move(staging, destination);
        }
        finally { File.Delete(staging); }
    }

    private static void CreateShortcut(string path, string target)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut = shell.CreateShortcut(path);
        try
        {
            shortcut.TargetPath = target;
            shortcut.WorkingDirectory = Path.GetDirectoryName(target);
            shortcut.IconLocation = target + ",0";
            shortcut.Save();
        }
        finally
        {
            Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
