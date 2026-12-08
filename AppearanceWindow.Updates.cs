using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;

namespace PebbleDock;

public partial class AppearanceWindow
{
    private readonly CancellationTokenSource updateLifetime = new();
    private Uri? releasePage;

    private async void CheckForUpdates(object sender, RoutedEventArgs e)
    {
        if (!CheckUpdatesButton.IsEnabled) return;
        var cancellation = updateLifetime.Token;
        CheckUpdatesButton.IsEnabled = false;
        ShowUpdateStatus("正在检查更新…");
        try
        {
            var release = await GitHubUpdates.CheckAsync(cancellation);
            if (cancellation.IsCancellationRequested) return;
            if (release == null) ShowUpdateStatus("GitHub 暂无可访问的正式版本。");
            else if (release.Version > GitHubUpdates.CurrentVersion)
                ShowUpdateStatus($"发现新版本 v{release.Version}", release.Page);
            else ShowUpdateStatus("当前已是最新版本。");
        }
        catch (Exception error) when (error is OperationCanceledException || error is HttpRequestException ||
                                      error is IOException || error is SerializationException)
        {
            if (cancellation.IsCancellationRequested) return;
            var message = error is SerializationException || error is InvalidDataException
                ? "无法识别 GitHub 上的版本信息。"
                : "暂时无法连接 GitHub，请稍后重试。";
            ShowUpdateStatus(message);
        }
        finally
        {
            if (!cancellation.IsCancellationRequested) CheckUpdatesButton.IsEnabled = true;
        }
    }

    private void ShowUpdateStatus(string message, Uri? downloadPage = null)
    {
        releasePage = downloadPage;
        UpdateStatus.Text = message;
        UpdateStatus.Visibility = Visibility.Visible;
        ReleaseDownload.Visibility = downloadPage == null ? Visibility.Collapsed : Visibility.Visible;
        if (downloadPage == null) UpdateStatus.BringIntoView();
        else ReleaseDownload.BringIntoView();
    }

    private void OpenRelease(object sender, RoutedEventArgs e)
    {
        if (releasePage == null) return;
        try
        {
            using var browser = Process.Start(new ProcessStartInfo(releasePage.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception error) when (error is Win32Exception || error is InvalidOperationException)
        {
            ShowUpdateStatus("无法打开 GitHub 下载页。", releasePage);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        updateLifetime.Cancel();
        updateLifetime.Dispose();
        base.OnClosed(e);
    }
}
