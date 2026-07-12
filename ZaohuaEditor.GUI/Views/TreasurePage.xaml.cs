using System.Windows.Controls;
using ZaohuaEditor.GUI.ViewModels;

namespace ZaohuaEditor.GUI.Views;

public partial class TreasurePage : Page
{
    public TreasurePage(TreasureViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
