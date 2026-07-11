using System.Windows.Controls;
using ZaohuaEditor.GUI.ViewModels;

namespace ZaohuaEditor.GUI.Views;

public partial class CharacterPage : Page
{
    public CharacterViewModel ViewModel { get; }

    public CharacterPage(CharacterViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }
}
