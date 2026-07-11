using System.Windows;
using System.Windows.Controls;
using ZaohuaEditor.GUI.ViewModels;

namespace ZaohuaEditor.GUI.Views;

public partial class InventoryPage : Page
{
    public InventoryViewModel ViewModel { get; }

    public InventoryPage(InventoryViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    private void OnCategoryChecked(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.Tag is int catId)
            ViewModel.SelectCategoryCommand.Execute(catId);
    }

    private void OnCategoryUnchecked(object sender, RoutedEventArgs e)
    {
        // Only prevent unchecking the currently selected category
        if (sender is CheckBox cb && cb.Tag is int catId && catId == ViewModel.SelectedCategoryId)
            cb.IsChecked = true;
    }
}
