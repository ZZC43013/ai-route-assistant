using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Router
{
    readonly CancellationTokenSource updateLife = new();
    bool updating;
    void SetupUpdates(bool start)
    {
        var auto = Get<CheckBox>("autoUpdate");
        var button = B("checkUpdate");
        var status = L("updateStatus");
        w.Title = "AI 分流助手    ·    " + ReleaseFeed.Current;
        status.Text = "当前版本 v" + ReleaseFeed.Current + " · GitHub 正式版";
        var disabled = Path.Combine(data, "no-update-check");
        auto.IsChecked = !File.Exists(disabled);
        auto.Click += delegate
        {
            try
            {
                if (auto.IsChecked == true) File.Delete(disabled);
                else File.WriteAllText(disabled, "");
            }
            catch (Exception ex) { auto.IsChecked = !File.Exists(disabled); Alert(ex.Message); }
        };
        button.Click += async delegate { await CheckRelease(false); };
        if (testing) return;
        w.Closed += delegate { updateLife.Cancel(); };
        var args = Environment.GetCommandLineArgs();
        if (args.Length == 4 && args[1] is "--updated" or "--rollback" && Guid.TryParseExact(args[2], "N", out _))
        {
            string id = args[2];
            w.ContentRendered += async delegate
            {
                if (args[1] == "--updated")
                {
                    // Do not require user traffic. For a running route, wait for a fresh engine readiness signal.
                    if (start)
                    {
                        while (!ready && !updateLife.IsCancellationRequested) await Task.Delay(250);
                        if (!ready) return;
                    }
                    try { UpdateWorker.Confirm(id); }
                    catch (WaitHandleCannotBeOpenedException) { return; }
                    notice = "已更新到 v" + ReleaseFeed.Current + (start ? "，分流引擎已就绪。" : "。");
                }
                else notice = "更新未完成，已重新启动 v" + ReleaseFeed.Current + "。";
                Paint();
                await Task.Delay(1500);
                await UpdateWorker.Clean(UpdateWorker.Stage(AppContext.BaseDirectory, id));
            };
            return;
        }
        w.ContentRendered += async delegate
        {
            await Task.Delay(2500);
            if (!updateLife.IsCancellationRequested && auto.IsChecked == true) await CheckRelease(true);
        };
    }

    async Task CheckRelease(bool automatic)
    {
        if (updating || updateLife.IsCancellationRequested) return;
        var status = L("updateStatus");
        var button = B("checkUpdate");
        var auto = Get<CheckBox>("autoUpdate");
        updating = true;
        button.IsEnabled = false;
        string folder = null;
        bool handingOff = false;
        var token = updateLife.Token;
        try
        {
            status.ToolTip = null;
            status.Text = "正在检查 GitHub 正式版…";
            var release = await ReleaseFeed.Latest(token);
            token.ThrowIfCancellationRequested();
            if (release == null) { status.Text = $"v{ReleaseFeed.Current} 已是最新正式版"; return; }
            status.Text = $"v{ReleaseFeed.Current} → v{release.Version} 可用";
            if (automatic && (auto.IsChecked != true || !w.IsVisible || busy)) return;
            if (busy || DirtyPort()) { status.Text = "请等待操作完成并保存端口后重试"; return; }
            if (MessageBox.Show(w, $"发现正式版 v{release.Version}（{release.Size / 1048576.0:F1} MB）。\n\n下载校验完成后将自动重启助手。分流会短暂中断，配置保留，运行中的分流将自动恢复。\n\n现在更新吗？",
                "AI 分流助手 · 软件更新", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            if (!Path.GetFileName(self).Equals("AIRoute.exe", StringComparison.OrdinalIgnoreCase))
                throw new IOException("请将程序恢复为 AIRoute.exe 后重试。");
            string id = Guid.NewGuid().ToString("N");
            folder = UpdateWorker.Stage(AppContext.BaseDirectory, id);
            Directory.CreateDirectory(folder);
            var progress = new Progress<int>(pct =>
            {
                if (updating && !token.IsCancellationRequested) status.Text = pct == 100 ? "正在校验更新包…" : $"正在下载 v{release.Version} · {pct}%";
            });
            status.Text = "正在连接 GitHub…";
            await Task.Run(() => release.Fetch(folder, progress, token), token);
            token.ThrowIfCancellationRequested();
            if (busy || DirtyPort()) throw new IOException("请先完成当前操作或保存端口，再更新。");
            status.Text = "校验通过，准备重启…";
            Save();
            bool resume = child != null;
            busy = true;
            w.IsEnabled = false;
            tray.ContextMenuStrip.Enabled = false;
            try
            {
                await UpdateWorker.Prepare(folder, id, resume);
                if (child != null) Stop();
                handingOff = true;
            }
            finally { busy = false; w.IsEnabled = true; tray.ContextMenuStrip.Enabled = true; }
            quitting = true;
            w.Close();
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            status.Text = "更新失败 · 请稍后重试";
            status.ToolTip = ex.Message;
            if (!automatic || folder != null) Alert(ex is OperationCanceledException ? "连接超时，请检查网络后重试。" : ex.Message);
        }
        finally
        {
            if (!handingOff && folder != null) await UpdateWorker.Clean(folder);
            updating = false;
            button.IsEnabled = true;
        }
    }
}
