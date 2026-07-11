using System.Windows.Controls;
using ZaohuaEditor.GUI.ViewModels;

namespace ZaohuaEditor.GUI.Views;

public partial class HomePage : Page
{
    public HomeViewModel ViewModel { get; }

    public HomePage(HomeViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }
}
