using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Appearance;

namespace ZaohuaEditor.GUI.Views;

public partial class AboutPage : Page, INotifyPropertyChanged
{
    private static readonly string LogSettingFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZaohuaEditor", "logging_enabled.txt");

    private bool _isLoggingEnabled = File.Exists(LogSettingFile);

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

    public AboutPage()
    {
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

    private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
