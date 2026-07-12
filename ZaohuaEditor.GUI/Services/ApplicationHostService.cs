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
                _serviceProvider.GetRequiredService<UpdateManager>().StartBackgroundCheck();
            }
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
