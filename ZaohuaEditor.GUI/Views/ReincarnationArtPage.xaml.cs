using System.Windows.Controls; using ZaohuaEditor.GUI.ViewModels;
namespace ZaohuaEditor.GUI.Views; public partial class ReincarnationArtPage : Page { public ReincarnationArtPage(ReincarnationViewModel vm) { DataContext = vm; InitializeComponent(); } }
