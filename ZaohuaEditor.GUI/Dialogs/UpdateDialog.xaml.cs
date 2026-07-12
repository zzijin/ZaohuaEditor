using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using ZaohuaEditor.GUI.Services;

namespace ZaohuaEditor.GUI.Dialogs;

/// <summary>
/// 版本更新提示弹窗，支持显示 Release Notes 和下载 Assets。
/// </summary>
public partial class UpdateDialog : Window
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private static UpdateDialog? _current;

    /// <summary>下载进度变化时触发，参数为状态文字。</summary>
    public static event Action<string>? DownloadProgressChanged;

    /// <summary>显示或复用弹窗（下载进行中时复用实例避免丢失进度）。</summary>
    public static void ShowOrCreate(string title, string message, bool showYesNo = false, List<ReleaseAsset>? assets = null, Version? version = null)
    {
        if (_current != null)
        {
            _current.Title = title;
            _current.TxtMessage.Text = message;
            _current._latestVersion = version;
            _current.ApplyButtonMode(showYesNo);
            _current.Assets.Clear();
            if (assets != null) foreach (var a in assets) _current.Assets.Add(new AssetItem(a.Name, a.DownloadUrl, a.Size, _current._downloadDir));
            _current.Show();
            _current.Activate();
            return;
        }
        _current = new UpdateDialog(title, message, showYesNo, assets, version);
        _current.Closed += (_, _) => _current = null;
        _current.Show();
    }

    private void ApplyButtonMode(bool showYesNo)
    {
        BtnOk.Visibility = showYesNo ? Visibility.Collapsed : Visibility.Visible;
        PanelYesNo.Visibility = showYesNo ? Visibility.Visible : Visibility.Collapsed;
    }

    public ObservableCollection<AssetItem> Assets { get; } = [];
    public bool HasAssets => Assets.Count > 0;

    private readonly string _downloadDir;
    private Version? _latestVersion;

    private UpdateDialog(string title, string message, bool showYesNo = false, List<ReleaseAsset>? assets = null, Version? version = null)
    {
        InitializeComponent();
        DataContext = this;
        Title = title;
        TxtMessage.Text = message;
        _latestVersion = version;
        ApplyButtonMode(showYesNo);
        if (!showYesNo) BtnOk.Focus();

        _downloadDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Downloads");
        Directory.CreateDirectory(_downloadDir);

        if (assets != null)
        {
            foreach (var a in assets)
                Assets.Add(new AssetItem(a.Name, a.DownloadUrl, a.Size, _downloadDir));
        }
    }

    [RelayCommand]
    private async Task DownloadAsync(AssetItem? item)
    {
        if (item == null) return;
        item.Status = "下载中...";
        item.Progress = 0;
        DownloadProgressChanged?.Invoke($"下载 {item.Name}: 0%");

        var destPath = Path.Combine(_downloadDir, item.Name);
        var tmpPath = destPath + ".tmp";
        try
        {
            using var response = await _http.GetAsync(item.DownloadUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            var total = response.Content.Headers.ContentLength ?? -1;
            using var stream = await response.Content.ReadAsStreamAsync();
            using var fileStream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None);

            var buffer = new byte[8192];
            long read = 0;
            int bytes;
            while ((bytes = await stream.ReadAsync(buffer)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytes));
                read += bytes;
                if (total > 0)
                {
                    item.ProgressPercent = read * 100.0 / total;
                    item.Progress = (int)item.ProgressPercent;
                }
                DownloadProgressChanged?.Invoke($"下载 {item.Name}: {item.ProgressPercent:F1}%");
            }

            fileStream.Close();
            // 删除旧文件，重命名 .tmp
            if (File.Exists(destPath)) File.Delete(destPath);
            File.Move(tmpPath, destPath);

            item.Status = "完成";
            item.Progress = 100;
            DownloadProgressChanged?.Invoke($"下载 {item.Name}: 完成");
        }
        catch (Exception ex)
        {
            item.Status = $"失败: {ex.Message}";
            DownloadProgressChanged?.Invoke($"下载 {item.Name}: 失败 - {ex.Message}");
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
        }
    }

    private void OnOkClick(object sender, RoutedEventArgs e) => Hide();
    private void OnCancelClick(object sender, RoutedEventArgs e) => Hide();

    private void OnIgnoreClick(object sender, RoutedEventArgs e)
    {
        if (_latestVersion != null)
            UpdateService.SetIgnoredVersion(_latestVersion);
        Hide();
    }

    private void OnGoClick(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("https://github.com/zzijin/ZaohuaEditor/releases")
        {
            UseShellExecute = true
        });
        Hide();
    }
}

/// <summary>
/// 可下载的 Release Asset 条目，带进度跟踪。
/// </summary>
public partial class AssetItem : ObservableObject
{
    public string Name { get; }
    public string DownloadUrl { get; }
    public long Size { get; }
    public string SizeDisplay => Size > 0 ? $"{Size / 1024.0 / 1024.0:F1} MB" : "?";
    [ObservableProperty] private int _progress;
    [ObservableProperty] private string _status = "";
    public double ProgressPercent;
    public string ProgressDisplay => Status == "完成" ? "完成" : Status.Length > 0 ? $"{ProgressPercent:F1}%" : "";
    public bool IsIdle => Status != "下载中...";

    private readonly string _destDir;

    public AssetItem(string name, string url, long size, string destDir)
    {
        Name = name; DownloadUrl = url; Size = size; _destDir = destDir;
    }

    partial void OnProgressChanged(int value) => OnPropertyChanged(nameof(ProgressDisplay));
    partial void OnStatusChanged(string value)
    {
        OnPropertyChanged(nameof(ProgressDisplay));
        OnPropertyChanged(nameof(IsIdle));
    }
}
