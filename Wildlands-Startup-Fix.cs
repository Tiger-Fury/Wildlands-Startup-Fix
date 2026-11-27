using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class WildlandsLauncher
{
    const string GamePath = @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Tom Clancy's Ghost Recon Wildlands\GRW.exe";
    static readonly string BasePath = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string LogPath = Path.Combine(BasePath, "Wildlands-Startup-Fix.log");
    [StructLayout(LayoutKind.Sequential)]
    struct PowerState { public uint Version, ControlMask, StateMask; }
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetProcessInformation(IntPtr process, int infoClass, ref PowerState state, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessInformation(IntPtr process, int infoClass, ref PowerState state, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint GetPriorityClass(IntPtr process);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetPriorityClass(IntPtr process, uint priority);

    static void Log(string message)
    {
        try { File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine); }
        catch { }
    }
    static void Check(bool success, string operation)
    {
        if (!success) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), operation);
    }
    static Process FindGame()
    {
        foreach (Process process in Process.GetProcessesByName("GRW"))
        {
            try
            {
                if (!process.HasExited && String.Equals(process.MainModule.FileName, GamePath, StringComparison.OrdinalIgnoreCase)) return process;
            }
            catch { }
            process.Dispose();
        }
        return null;
    }
    static Process WaitForGame(int seconds)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(seconds);
        do
        {
            Process process = FindGame();
            if (process != null) return process;
            Thread.Sleep(500);
        } while (DateTime.UtcNow < deadline);
        return null;
    }
    static string DesktopFolder()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (Directory.Exists(desktop)) return desktop;
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
        {
            if (key != null)
            {
                desktop = Environment.ExpandEnvironmentVariables(Convert.ToString(key.GetValue("Desktop", "")));
                if (Directory.Exists(desktop)) return desktop;
            }
        }
        desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"OneDrive\Desktop");
        if (Directory.Exists(desktop)) return desktop;
        throw new IOException("Desktop folder could not be found.");
    }
    static string InstallShortcut()
    {
        string path = Path.Combine(DesktopFolder(), "Wildlands - Fast Start.lnk");
        object shell = null, shortcut = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            shortcut = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
            Type type = shortcut.GetType();
            type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { Application.ExecutablePath });
            type.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { "" });
            type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { BasePath });
            type.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "Wildlands startup fix: temporary Efficiency Mode, then normal scheduling." });
            if (File.Exists(GamePath)) type.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { GamePath + ",0" });
            type.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            return path;
        }
        finally
        {
            if (shortcut != null) Marshal.FinalReleaseComObject(shortcut);
            if (shell != null) Marshal.FinalReleaseComObject(shell);
        }
    }
    static void RunGame()
    {
        using (Process existing = FindGame())
        {
            if (existing != null) { MessageBox.Show("Wildlands is already running. Close it before using the startup shortcut.", "Wildlands Startup Fix"); return; }
        }
        Log("Launching Wildlands through Ubisoft Connect (standalone executable).");
        Process.Start(new ProcessStartInfo("uplay://launch/1771/0") { UseShellExecute = true });
        using (Process initial = WaitForGame(120))
        {
            if (initial == null) throw new IOException("Wildlands did not start within two minutes. Check Ubisoft Connect.");
        }
        Thread.Sleep(12000); // Allow the launcher's GRW-to-GRW handoff.
        Process game = WaitForGame(5);
        if (game == null) throw new IOException("Wildlands closed before startup scheduling could be applied.");
        DateTime overallDeadline = DateTime.UtcNow.AddSeconds(180);
        while (game != null && DateTime.UtcNow < overallDeadline)
        {
            bool exited;
            using (game)
            {
                IntPtr handle = OpenProcess(0x1000 | 0x0200, false, game.Id);
                if (handle == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "Cannot open Wildlands process.");
                PowerState original = new PowerState { Version = 1 };
                bool saved = false;
                uint priority = 0;
                try
                {
                    Check(GetProcessInformation(handle, 4, ref original, 12), "Cannot read original power scheduling.");
                    priority = GetPriorityClass(handle);
                    Check(priority != 0, "Cannot read original priority.");
                    saved = true;
                    PowerState temporary = new PowerState { Version = 1, ControlMask = 1, StateMask = 1 };
                    Check(SetProcessInformation(handle, 4, ref temporary, 12), "Cannot enable Efficiency Mode.");
                    Check(SetPriorityClass(handle, 0x4000), "Cannot set startup priority.");
                    Log("Efficiency Mode enabled for process " + game.Id + "; restoring after 60 seconds.");
                    DateTime restoreAt = DateTime.UtcNow.AddSeconds(60);
                    do { Thread.Sleep(500); game.Refresh(); }
                    while (!game.HasExited && DateTime.UtcNow < restoreAt);
                    exited = game.HasExited;
                }
                finally
                {
                    try
                    {
                        game.Refresh();
                        if (saved && !game.HasExited)
                        {
                            bool powerRestored = SetProcessInformation(handle, 4, ref original, 12);
                            bool priorityRestored = SetPriorityClass(handle, priority);
                            Check(powerRestored && priorityRestored, "Could not restore scheduling. Close Wildlands to reset it.");
                            Log("Original power scheduling and priority restored for process " + game.Id + ".");
                        }
                    }
                    finally { CloseHandle(handle); }
                }
            }
            if (!exited) return;
            Log("Game process exited; checking for a replacement process.");
            game = WaitForGame(8);
        }
        if (game != null) game.Dispose();
        Log("Launcher finished; no active replacement process.");
    }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--install") { Log("Shortcut installed: " + InstallShortcut()); return 0; }
            if (args.Length == 1 && args[0] == "--self-test")
            {
                PowerState state = new PowerState { Version = 1 };
                using (Process self = Process.GetCurrentProcess())
                {
                    Check(GetProcessInformation(self.Handle, 4, ref state, 12), "Power scheduling API test failed.");
                    uint priority = GetPriorityClass(self.Handle);
                    Check(priority != 0, "Priority query test failed.");
                    try
                    {
                        PowerState test = new PowerState { Version = 1, ControlMask = 1, StateMask = 1 };
                        Check(SetProcessInformation(self.Handle, 4, ref test, 12), "Efficiency Mode test failed.");
                        Check(SetPriorityClass(self.Handle, 0x4000), "Priority test failed.");
                    }
                    finally
                    {
                        Check(SetProcessInformation(self.Handle, 4, ref state, 12), "Scheduling restoration test failed.");
                        Check(SetPriorityClass(self.Handle, priority), "Priority restoration test failed.");
                    }
                }
                Log("Self-test passed: Efficiency Mode enabled and original scheduling restored on helper process.");
                return 0;
            }
            WindowsPrincipal principal = new WindowsPrincipal(WindowsIdentity.GetCurrent());
            if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = true, Verb = "runas", WorkingDirectory = BasePath });
                return 0;
            }
            using (Mutex mutex = new Mutex(false, @"Local\WildlandsStartupFix"))
            {
                bool acquired;
                try { acquired = mutex.WaitOne(0); } catch (AbandonedMutexException) { acquired = true; }
                if (!acquired) return 0;
                try { RunGame(); } finally { mutex.ReleaseMutex(); }
            }
            return 0;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log("ERROR: " + ex.Message);
            if (ex.NativeErrorCode != 1223) MessageBox.Show(ex.Message, "Wildlands Startup Fix", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        catch (Exception ex)
        {
            Log("ERROR: " + ex.Message);
            MessageBox.Show(ex.Message, "Wildlands Startup Fix", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
