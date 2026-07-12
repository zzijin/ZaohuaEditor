using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.IO;
using ZaohuaEditor.Core.Models;
using ZaohuaEditor.Core.Services;

namespace ZaohuaEditor.GUI.ViewModels;

public partial class HomeViewModel : ViewModel
{
    private readonly SaveFileService _saveFileService;
    private readonly ILogger<HomeViewModel> _logger;

    [ObservableProperty]
    private string _statusText = "未加载存档";

    [ObservableProperty]
    private string? _selectedSavePath;

    [ObservableProperty]
    private SaveData? _saveData;

    [ObservableProperty]
    private ObservableCollection<string> _saveFiles = [];

    // Save file filters
    [ObservableProperty] private bool _showAutoSave;
    [ObservableProperty] private bool _showQuickSave = true;
    [ObservableProperty] private bool _showManualSave = true;
    private List<string> _allSaveFiles = [];

    // Save info display
    [ObservableProperty]
    private string _versionText = "";

    [ObservableProperty]
    private string _characterName = "";

    [ObservableProperty]
    private string _gameTime = "";

    [ObservableProperty]
    private string _difficulty = "";

    [ObservableProperty]
    private ObservableCollection<BackupInfo> _backups = [];

    public HomeViewModel(SaveFileService saveFileService, ILogger<HomeViewModel> logger)
    {
        _saveFileService = saveFileService;
        _logger = logger;
        RefreshSaveFiles();
    }

    [RelayCommand]
    private void RefreshSaveFiles()
    {
        _allSaveFiles = _saveFileService.FindSaveFiles();
        ApplyFilter();
    }

    partial void OnShowAutoSaveChanged(bool value) => ApplyFilter();
    partial void OnShowQuickSaveChanged(bool value) => ApplyFilter();
    partial void OnShowManualSaveChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        var filtered = _allSaveFiles.Where(f =>
        {
            var name = Path.GetFileNameWithoutExtension(f);
            if (name.Contains("auto_data") && !ShowAutoSave) return false;
            if (name.Contains("quick_data") && !ShowQuickSave) return false;
            if (name.Contains("manual_data") && !ShowManualSave) return false;
            // 不匹配任何已知类型的文件，始终显示
            return true;
        }).ToList();

        SaveFiles = new ObservableCollection<string>(filtered);
        StatusText = $"找到 {filtered.Count} 个存档文件（共 {_allSaveFiles.Count} 个）";
    }

    [RelayCommand]
    private void LoadSave(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return;

        //try
        {
            SaveData = _saveFileService.Load(filePath);
            SelectedSavePath = filePath;

            // Update display
            var player = SaveData.GetPlayerNpc();
            VersionText = SaveData.FileSto?.Version ?? "?";
            CharacterName = $"{SaveData.PlayerSto?.Surname ?? ""}{SaveData.PlayerSto?.Name ?? ""}";
            GameTime = SaveData.FileSto != null
                ? $"第{SaveData.FileSto.Year}年{SaveData.FileSto.Month}月{SaveData.FileSto.Day}日"
                : "?";
            Difficulty = SaveData.FileSto?.DifficultySto?.AllDifficulty switch
            {
                0 => "简单",
                1 => "普通",
                2 => "困难",
                _ => "?"
            };

            StatusText = $"已加载存档: {Path.GetFileName(filePath)}";
            RefreshBackups();
            _logger.LogInformation("Loaded save from {Path}", filePath);
        }
        //catch (Exception ex)
        //{
        //    StatusText = $"加载失败: {ex.Message}";
        //    _logger.LogError(ex, "Failed to load save");
        //}
    }

    [RelayCommand]
    private void BrowseAndLoad()
    {
        var initialDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "Low",
            "XiaMenLeiYun", "Zaohua", "Save");

        // Try to find the first available slot directory as initial folder
        if (Directory.Exists(initialDir))
        {
            var firstSlot = Directory.GetDirectories(initialDir)
                .FirstOrDefault(d => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(d), @"^\d{2}$"));
            if (firstSlot != null)
                initialDir = firstSlot;
        }

        var dialog = new OpenFileDialog
        {
            Title = "选择造化存档文件",
            Filter = "存档文件 (*.sav)|*.sav|所有文件 (*.*)|*.*",
            InitialDirectory = Directory.Exists(initialDir) ? initialDir : "",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            SelectedSavePath = dialog.FileName;
        }
    }

    /// <summary>
    /// Auto-load when ComboBox selection changes.
    /// </summary>
    partial void OnSelectedSavePathChanged(string? value)
    {
        if (!string.IsNullOrEmpty(value))
            LoadSave(value);
    }

    [RelayCommand]
    private void Reload()
    {
        if (string.IsNullOrEmpty(SelectedSavePath)) return;
        try
        {
            LoadSave(SelectedSavePath);
            StatusText = $"已重新加载: {Path.GetFileName(SelectedSavePath)}";
        }
        catch (Exception ex)
        {
            StatusText = $"重新加载失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private void Save()
    {
        try
        {
            _saveFileService.Save();
            RefreshBackups();
            StatusText = $"已保存: {Path.GetFileName(SelectedSavePath)}（原存档已备份）";
        }
        catch (Exception ex)
        {
            StatusText = $"保存失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RestoreBackup(string? backupPath)
    {
        if (string.IsNullOrEmpty(backupPath) || string.IsNullOrEmpty(SelectedSavePath)) return;
        try
        {
            SaveFileService.RestoreBackup(backupPath, SelectedSavePath);
            LoadSave(SelectedSavePath);
            StatusText = $"已从备份恢复: {Path.GetFileName(backupPath)}";
        }
        catch (Exception ex)
        {
            StatusText = $"恢复失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private void DeleteBackup(string? backupPath)
    {
        if (string.IsNullOrEmpty(backupPath)) return;
        try
        {
            File.Delete(backupPath);
            RefreshBackups();
            StatusText = $"已删除备份: {Path.GetFileName(backupPath)}";
        }
        catch (Exception ex)
        {
            StatusText = $"删除失败: {ex.Message}";
        }
    }

    private void RefreshBackups()
    {
        if (SelectedSavePath != null)
            Backups = new ObservableCollection<BackupInfo>(SaveFileService.GetBackups(SelectedSavePath));
    }
}
