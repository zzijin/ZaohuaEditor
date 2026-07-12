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

    /// <summary>
    /// 更新底部导航栏"关于"项的显示文字（例如在检测到新版本时改为"关于（存在版本更新）"）。
    /// 通过整体替换集合来保证 NavigationView 正确刷新。
    /// </summary>
    public void SetAboutFooterText(string text)
    {
        var newFooter = new ObservableCollection<object>();
        foreach (var item in NavigationFooter)
        {
            if (item is NavigationViewItem navItem && navItem.TargetPageType == typeof(Views.AboutPage))
            {
                newFooter.Add(new NavigationViewItem
                {
                    Content = text,
                    Icon = new SymbolIcon { Symbol = SymbolRegular.Info24 },
                    TargetPageType = typeof(Views.AboutPage),
                });
            }
            else
            {
                newFooter.Add(item);
            }
        }
        NavigationFooter = newFooter;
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
            new NavigationViewItem
            {
                Content = "至宝管理",
                Icon = new SymbolIcon { Symbol = SymbolRegular.Diamond24 },
                TargetPageType = typeof(Views.TreasurePage),
            },
            new NavigationViewItemSeparator(),
            new NavigationViewItem { Content = "轮回管理", Icon = new SymbolIcon { Symbol = SymbolRegular.ArrowSyncCircle24 }, TargetPageType = typeof(Views.ReincarnationManagerPage) },
            new NavigationViewItem { Content = "额外属性", Icon = new SymbolIcon { Symbol = SymbolRegular.NumberSymbol24 }, TargetPageType = typeof(Views.ReincarnationAttrPage) },
            new NavigationViewItem { Content = "初始灵根", Icon = new SymbolIcon { Symbol = SymbolRegular.Sparkle24 }, TargetPageType = typeof(Views.ReincarnationGemPage) },
            new NavigationViewItem { Content = "初始天赋", Icon = new SymbolIcon { Symbol = SymbolRegular.Star24 }, TargetPageType = typeof(Views.ReincarnationTalentPage) },
            new NavigationViewItem { Content = "可选功法", Icon = new SymbolIcon { Symbol = SymbolRegular.Book24 }, TargetPageType = typeof(Views.ReincarnationArtPage) },
            new NavigationViewItem { Content = "可选术法", Icon = new SymbolIcon { Symbol = SymbolRegular.Wand24 }, TargetPageType = typeof(Views.ReincarnationMagicPage) },
            new NavigationViewItem { Content = "可选道具", Icon = new SymbolIcon { Symbol = SymbolRegular.Gift24 }, TargetPageType = typeof(Views.ReincarnationPackPage) },
            new NavigationViewItemSeparator(),
            new NavigationViewItem
            {
                Content = "成就编辑",
                Icon = new SymbolIcon { Symbol = SymbolRegular.Trophy24 },
                TargetPageType = typeof(Views.AchievementPage),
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
