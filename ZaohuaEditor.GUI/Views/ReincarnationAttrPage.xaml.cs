using System.Windows.Controls; using ZaohuaEditor.GUI.ViewModels;
namespace ZaohuaEditor.GUI.Views;
public partial class ReincarnationAttrPage : Page { public ReincarnationAttrPage(ReincarnationViewModel vm) { DataContext = vm; InitializeComponent(); } }
