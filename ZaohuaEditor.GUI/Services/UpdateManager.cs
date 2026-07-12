using ZaohuaEditor.GUI.Dialogs;
using ZaohuaEditor.GUI.ViewModels;

namespace ZaohuaEditor.GUI.Services;

/// <summary>
/// 统一管理更新检查流程：调用 UpdateService → 弹窗 → 导航栏标记。
/// 单例，全局只有一个检查流程在运行。
/// </summary>
public class UpdateManager
{
    private readonly UpdateService _updateService;
    private readonly MainWindowViewModel _mainVM;
    private bool _isChecking;

    /// <summary>检查完成时触发，参数为状态文字（供 AboutPage 显示）。</summary>
    public event Action<string>? CheckCompleted;

    public UpdateManager(UpdateService updateService, MainWindowViewModel mainVM)
    {
        _updateService = updateService;
        _mainVM = mainVM;
    }

    /// <summary>启动时后台检查（2 秒延迟，静默失败）。</summary>
    public void StartBackgroundCheck()
    {
        _ = BackgroundCheckAsync();
    }

    private async Task BackgroundCheckAsync()
    {
        try
        {
            await Task.Delay(2000);
            await CheckAsync();
        }
        catch { /* 启动检查静默忽略 */ }
    }

    /// <summary>手动检查（供 AboutPage 按钮调用）。</summary>
    public async Task CheckAsync()
    {
        if (_isChecking) return;
        _isChecking = true;
        try
        {
            var result = await _updateService.CheckForUpdateAsync();

            if (result.HasUpdate && result.LatestVersion is not null)
            {
                var msg = $"当前版本: {_updateService.GetCurrentVersionString()}";
                if (!string.IsNullOrWhiteSpace(result.ReleaseNotes))
                    msg += $"{Environment.NewLine}{Environment.NewLine}--Release说明--{Environment.NewLine}{result.ReleaseNotes}";

                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    _mainVM.SetAboutFooterText("关于（存在版本更新）");
                    UpdateDialog.ShowOrCreate(
                        $"发现新版本 v{result.LatestVersion}", msg,
                        showYesNo: true, assets: result.Assets, version: result.LatestVersion);
                });
            }
        }
        finally
        {
            _isChecking = false;
            CheckCompleted?.Invoke(_updateService.LastCheckStatus);
        }
    }
}
