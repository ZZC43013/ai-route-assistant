using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

internal static class UpdateWorker
{
    internal static string Stage(string root, string id) => Path.Combine(root, ".airoute-" + id);
    static string Event(string id, string step) => @"Local\AIRoute-" + id + "-" + step;
    internal static Process Run(string exe, params string[] args)
    {
        var info = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
        foreach (string arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException("无法启动更新程序。");
    }

    // The helper must acquire a handle to the running parent before the UI closes.
    internal static async Task Prepare(string folder, string id, bool resume)
    {
        using var waiting = new EventWaitHandle(false, EventResetMode.ManualReset, Event(id, "waiting"));
        var helper = Path.Combine(folder, "worker.exe");
        string digest = await Task.Run(() =>
        {
            File.Copy(Environment.ProcessPath, helper);
            using var input = File.OpenRead(Path.Combine(folder, "AIRoute.exe"));
            return Convert.ToHexString(SHA256.HashData(input));
        });
        using var worker = Run(helper, "--replace", id,
            Environment.ProcessId.ToString(), resume ? "resume" : "idle", digest);
        if (!await Task.Run(() => waiting.WaitOne(20000)) || worker.HasExited)
            throw new IOException("更新程序未能启动，已保留当前版本。");
    }

    internal static int Apply(string[] args)
    {
        if (args.Length != 5 || !Guid.TryParseExact(args[1], "N", out _) || !int.TryParse(args[2], out int pid)) return 2;
        var id = args[1];
        using var parent = Process.GetProcessById(pid);
        var target = parent.MainModule.FileName;
        var folder = Stage(Path.GetDirectoryName(target), id);
        if (!Path.GetFileName(target).Equals("AIRoute.exe", StringComparison.OrdinalIgnoreCase) ||
            !Path.Combine(folder, "worker.exe").Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) return 2;
        using var waiting = EventWaitHandle.OpenExisting(Event(id, "waiting"));
        _ = parent.Handle;
        waiting.Set();
        if (!parent.WaitForExit(30000) || parent.ExitCode != 0) return 3;
        var resume = args[3] == "resume";
        try
        {
            Replace(target, folder, args[4], () => LaunchAndCheck(target, id, resume));
            return 0;
        }
        catch (Exception ex)
        {
            try { using var old = Run(target, "--rollback", id, resume ? "--start" : "--idle"); }
            catch { MessageBox.Show($"请手动启动 {target}\n备份位置 {folder}\n{ex.Message}", "更新失败"); }
            return 1;
        }
    }

    static void Replace(string target, string folder, string digest, Func<bool> launch)
    {
        var backup = Path.Combine(folder, "previous.exe");
        var next = Path.Combine(folder, "next.exe");
        File.Move(Path.Combine(folder, "AIRoute.exe"), next);
        using (var input = File.OpenRead(next))
            if (Convert.ToHexString(SHA256.HashData(input)) != digest)
                throw new InvalidDataException("候选程序已更改。");
        Swap(next, target, backup);
        try
        {
            if (!launch()) throw new IOException("新版启动超时或意外退出。");
        }
        catch
        {
            Swap(backup, target, null);
            throw;
        }
        try { File.Delete(backup); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static void Swap(string source, string target, string backup)
    {
        for (int i = 0; ; i++)
        {
            try { File.Replace(source, target, backup); return; }
            catch (IOException) when (i < 20 && File.Exists(source)) { Thread.Sleep(150); }
        }
    }

    static bool LaunchAndCheck(string target, string id, bool resume)
    {
        using var healthy = new EventWaitHandle(false, EventResetMode.ManualReset, Event(id, "healthy"));
        using var app = Run(target, "--updated", id, resume ? "--start" : "--idle");
        var clock = Stopwatch.StartNew();
        while (!app.HasExited && clock.Elapsed.TotalSeconds < 65)
            if (healthy.WaitOne(200)) return !app.HasExited;
        if (!app.HasExited) { app.Kill(); app.WaitForExit(5000); }
        return false;
    }

    internal static void Confirm(string id)
    {
        using var healthy = EventWaitHandle.OpenExisting(Event(id, "healthy"));
        healthy.Set();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ZZC43013.AIRoute_is1", true);
            if (string.Equals(key?.GetValue("DisplayIcon") as string, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
            {
                key.SetValue("DisplayVersion", ReleaseFeed.Current.ToString());
                key.SetValue("DisplayName", "AI Route version " + ReleaseFeed.Current);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
    }

    internal static async Task Clean(string folder)
    {
        for (int i = 0; i < 20; i++)
        {
            try
            {
                if (!Directory.Exists(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0 ||
                    File.Exists(Path.Combine(folder, "previous.exe"))) return;
                foreach (var name in new[] { "AIRoute.exe", "next.exe", "worker.exe" }) File.Delete(Path.Combine(folder, name));
                Directory.Delete(folder, false);
                return;
            }
            catch (DirectoryNotFoundException) { return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { await Task.Delay(500); }
        }
    }
}
