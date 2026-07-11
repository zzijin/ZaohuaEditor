using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace ZaohuaEditor.GUI.ViewModels;

public partial class MainWindowViewModel : ViewModel
{
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    private string _applicationTitle = "造化仙缘存档修改器";

    [ObservableProperty]
    private ObservableCollection<object> _navigationItems = [];

    [ObservableProperty]
    private ObservableCollection<object> _navigationFooter = [];

    public MainWindowViewModel(INavigationService navigationService)
    {
        _navigationService = navigationService;
        InitializeViewModel();
    }

    private void InitializeViewModel()
    {
        NavigationItems =
        [
            new NavigationViewItem
            {
                Content = "存档管理",
                Icon = new SymbolIcon { Symbol = SymbolRegular.Home24 },
                TargetPageType = typeof(Views.HomePage),
            },
            new NavigationViewItem
            {
                Content = "人物属性",
                Icon = new SymbolIcon { Symbol = SymbolRegular.Person24 },
                TargetPageType = typeof(Views.CharacterPage),
            },
            new NavigationViewItem
            {
                Content = "背包道具",
                Icon = new SymbolIcon { Symbol = SymbolRegular.Box24 },
                TargetPageType = typeof(Views.InventoryPage),
            },
        ];

        NavigationFooter =
        [
            new NavigationViewItem
            {
                Content = "关于",
                Icon = new SymbolIcon { Symbol = SymbolRegular.Info24 },
                TargetPageType = typeof(Views.AboutPage),
            },
        ];
    }
}
