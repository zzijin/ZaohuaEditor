using System.Windows.Controls; using ZaohuaEditor.GUI.ViewModels;
namespace ZaohuaEditor.GUI.Views; public partial class ReincarnationTalentPage : Page { public ReincarnationTalentPage(ReincarnationViewModel vm) { DataContext = vm; InitializeComponent(); } }
