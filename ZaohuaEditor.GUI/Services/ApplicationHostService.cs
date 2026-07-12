using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Windows;
using Wpf.Ui;

namespace ZaohuaEditor.GUI.Services;

public class ApplicationHostService : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ApplicationHostService> _logger;
    private INavigationWindow? _navigationWindow;

    public ApplicationHostService(IServiceProvider serviceProvider, ILogger<ApplicationHostService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!Application.Current.Windows.OfType<MainWindow>().Any())
        {
            _navigationWindow = (_serviceProvider.GetService(typeof(INavigationWindow)) as INavigationWindow)!;
            if (_navigationWindow == null)
            {
                _logger.LogError("Navigation window service not available; application cannot start.");
                Application.Current.Shutdown();
                return Task.CompletedTask;
            }
            else
            {
                _navigationWindow.ShowWindow();
                _navigationWindow.Navigate(typeof(Views.HomePage));
                _logger.LogInformation("Main window shown and navigated to HomePage.");

                // 启动后后台异步检查更新
                _ = CheckForUpdateAsync();
            }
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// 启动后延迟2秒再发起更新检查，避免与窗口初始化竞争。
    /// 检查失败静默忽略，不干扰用户正常使用。
    /// </summary>
    private async Task CheckForUpdateAsync()
    {
        try
        {
            await Task.Delay(2000);

            var updateService = _serviceProvider.GetRequiredService<UpdateService>();
            var result = await updateService.CheckForUpdateAsync();

            if (result.HasUpdate && result.LatestVersion is not null)
            {
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    var mainVM = _serviceProvider.GetRequiredService<ViewModels.MainWindowViewModel>();
                    mainVM.SetAboutFooterText("关于（存在版本更新）");

                    var msg = $"当前版本: {updateService.GetCurrentVersionString()}";
                    if (!string.IsNullOrWhiteSpace(result.ReleaseNotes))
                        msg += $"\n\n更新说明:\n{result.ReleaseNotes}";
                    Dialogs.UpdateDialog.ShowOrCreate($"发现新版本 v{result.LatestVersion}", msg, showYesNo: true, assets: result.Assets);
                });
            }
        }
        catch
        {
            // 启动时检查更新失败静默忽略
        }
    }
}
