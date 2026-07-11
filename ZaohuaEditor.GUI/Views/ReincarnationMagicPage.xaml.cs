using System.Windows.Controls; using ZaohuaEditor.GUI.ViewModels;
namespace ZaohuaEditor.GUI.Views; public partial class ReincarnationMagicPage : Page { public ReincarnationMagicPage(ReincarnationViewModel vm) { DataContext = vm; InitializeComponent(); } }
