using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ZaohuaEditor.Core.Services;
using ZaohuaEditor.GUI.Services;
using ZaohuaEditor.GUI.ViewModels;
using ZaohuaEditor.GUI.Views;
using System.IO;
using System.Windows;
using Wpf.Ui;
using Wpf.Ui.DependencyInjection;
using ZLogger;

namespace ZaohuaEditor.GUI;

public partial class App : Application
{
    private static readonly IHost _host = Host.CreateDefaultBuilder()
        .ConfigureLogging(logging =>
        {
            var logSettingFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZaohuaEditor", "logging_enabled.txt");

            logging.ClearProviders();
            if (File.Exists(logSettingFile))
            {
                logging.SetMinimumLevel(LogLevel.Information);
                var logDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ZaohuaEditor", "Logs");
                Directory.CreateDirectory(logDir);
                logging.AddZLoggerRollingFile(options =>
                {
                    options.FilePathSelector = (timestamp, seq) =>
                        $"{logDir}/ZaohuaEditor-{timestamp.ToLocalTime():yyyyMMdd}-{seq:000}.log";
                    options.RollingSizeKB = 1024;
                });
                logging.AddZLoggerConsole();
            }
            else
            {
                logging.SetMinimumLevel(LogLevel.None);
            }
        })
        .ConfigureServices((context, services) =>
        {
            ConfigureServices(services);
        })
        .Build();

    private static void ConfigureServices(IServiceCollection services)
    {
        // Hosted service
        services.AddSingleton<ApplicationHostService>();
        services.AddHostedService(sp => sp.GetRequiredService<ApplicationHostService>());

        // Navigation
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<INavigationWindow, MainWindow>();
        services.AddNavigationViewPageProvider();

        // Window & ViewModels
        services.AddSingleton<MainWindowViewModel>();

        // Pages & ViewModels
        services.AddSingleton<HomePage>();
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<CharacterPage>();
        services.AddSingleton<CharacterViewModel>();
        services.AddSingleton<InventoryPage>();
        services.AddSingleton<InventoryViewModel>();
        services.AddSingleton<AboutPage>();
        services.AddSingleton<ReincarnationViewModel>();
        services.AddSingleton<ReincarnationManagerPage>();
        services.AddSingleton<ReincarnationAttrPage>();
        services.AddSingleton<ReincarnationGemPage>();
        services.AddSingleton<ReincarnationTalentPage>();
        services.AddSingleton<ReincarnationArtPage>();
        services.AddSingleton<ReincarnationMagicPage>();
        services.AddSingleton<ReincarnationPackPage>();
        services.AddSingleton<AchievementPage>();
        services.AddSingleton<AchievementViewModel>();
        services.AddSingleton<TreasurePage>();
        services.AddSingleton<TreasureViewModel>();

        // Services
        services.AddSingleton<SaveFileService>();
        services.AddSingleton(_ => ItemDatabase.LoadEmbedded());
        services.AddSingleton<ConfigLookupService>();
        services.AddSingleton<UpdateService>();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        await _host.StartAsync();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        base.OnExit(e);
        _host.Dispose();
    }
}
