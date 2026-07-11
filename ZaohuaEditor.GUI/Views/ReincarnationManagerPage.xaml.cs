using System.Windows.Controls;
using ZaohuaEditor.GUI.ViewModels;
namespace ZaohuaEditor.GUI.Views;
public partial class ReincarnationManagerPage : Page
{ public ReincarnationManagerPage(ReincarnationViewModel vm) { DataContext = vm; InitializeComponent(); } }
