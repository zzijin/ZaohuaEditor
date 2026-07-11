using System.Windows.Controls;
using ZaohuaEditor.GUI.ViewModels;

namespace ZaohuaEditor.GUI.Views;

public partial class AchievementPage : Page
{
    public AchievementPage(AchievementViewModel vm) { DataContext = vm; InitializeComponent(); }
}
