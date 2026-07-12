using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Appearance;
using ZaohuaEditor.GUI.Services;

namespace ZaohuaEditor.GUI.Views;

public partial class AboutPage : Page, INotifyPropertyChanged
{
    private static readonly string LogSettingFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZaohuaEditor", "logging_enabled.txt");

    private readonly UpdateService _updateService;

    private bool _isLoggingEnabled = File.Exists(LogSettingFile);
    private string _currentVersion = "";
    private string _statusText = "";

    public bool IsLoggingEnabled
    {
        get => _isLoggingEnabled;
        set
        {
            if (_isLoggingEnabled == value) return;
            _isLoggingEnabled = value;
            if (value)
                File.WriteAllText(LogSettingFile, "1");
            else if (File.Exists(LogSettingFile))
                File.Delete(LogSettingFile);
            OnPropertyChanged();
        }
    }

    public string CurrentVersion
    {
        get => _currentVersion;
        set { _currentVersion = value; OnPropertyChanged(); }
    }

    public string StatusText
    {
        get => _statusText;
        set { _statusText = value; OnPropertyChanged(); }
    }

    public AboutPage(UpdateService updateService)
    {
        _updateService = updateService;
        CurrentVersion = _updateService.GetCurrentVersionString();
        StatusText = _updateService.LastCheckStatus;
        _updateService.CheckCompleted += () => Dispatcher.Invoke(() => StatusText = _updateService.LastCheckStatus);
        Dialogs.UpdateDialog.DownloadProgressChanged += msg => Dispatcher.Invoke(() => StatusText = msg);
        DataContext = this;
        InitializeComponent();
    }

    private void OnDarkThemeClick(object sender, RoutedEventArgs e)
    {
        ApplicationThemeManager.Apply(ApplicationTheme.Dark);
    }

    private void OnLightThemeClick(object sender, RoutedEventArgs e)
    {
        ApplicationThemeManager.Apply(ApplicationTheme.Light);
    }

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        var btn = sender as Button;
        if (btn is not null)
            btn.IsEnabled = false;

        StatusText = "正在检查更新...";

        try
        {
            var result = await _updateService.CheckForUpdateAsync();

            if (result.HasUpdate && result.LatestVersion is not null)
            {
                var msg = $"当前版本: {_updateService.GetCurrentVersionString()}";
                if (!string.IsNullOrWhiteSpace(result.ReleaseNotes))
                    msg += $"\n\n更新说明:\n{result.ReleaseNotes}";
                Dialogs.UpdateDialog.ShowOrCreate($"发现新版本 v{result.LatestVersion}", msg, showYesNo: true, assets: result.Assets);
                StatusText = $"发现新版本 v{result.LatestVersion}";
            }
            else if (!string.IsNullOrEmpty(result.ErrorMessage))
            {
                StatusText = result.ErrorMessage;
            }
            else
            {
                StatusText = $"已是最新版本 ({_updateService.GetCurrentVersionString()})";
            }
        }
        catch (Exception ex)
        {
            StatusText = $"检查更新失败: {ex.Message}";
        }
        finally
        {
            if (btn is not null)
                btn.IsEnabled = true;
        }
    }

    private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
