using System.Windows.Controls; using ZaohuaEditor.GUI.ViewModels;
namespace ZaohuaEditor.GUI.Views; public partial class ReincarnationGemPage : Page { public ReincarnationGemPage(ReincarnationViewModel vm) { DataContext = vm; InitializeComponent(); } }
