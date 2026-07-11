using System.Windows.Controls; using ZaohuaEditor.GUI.ViewModels;
namespace ZaohuaEditor.GUI.Views; public partial class ReincarnationPackPage : Page { public ReincarnationPackPage(ReincarnationViewModel vm) { DataContext = vm; InitializeComponent(); } }
