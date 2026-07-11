using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ZaohuaEditor.Core.Models;
using ZaohuaEditor.Core.Services;

namespace ZaohuaEditor.GUI.ViewModels;

public partial class AchievementViewModel : ViewModel
{
    private static readonly string GlobalDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "Low",
        "XiaMenLeiYun", "Zaohua", "Save");
    private static readonly string FilePath = Path.Combine(GlobalDir, "acheve.sav");
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true, WriteIndented = false };

    private readonly ConfigLookupService _config;
    private AchievementData? _currentData;
    private List<AchieveConfig> _allAchieves = [];

    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private ObservableCollection<int> _achievements = [];
    [ObservableProperty] private ObservableCollection<BackupInfo> _backups = [];

    // Filtered picker list
    public record CompletedItem(int Id, string Name, string Des, int Value);

    public List<AchieveConfig> FilteredAchieves { get; private set; } = [];
    public List<CompletedItem> FilteredCompleted { get; private set; } = [];

    public AchievementViewModel(ConfigLookupService config)
    {
        _config = config;
        _allAchieves = config.Achieves.Values.OrderBy(a => a.Id).ToList();
        ApplyFilter();
        if (File.Exists(FilePath)) LoadCommand.Execute(null);
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var s = SearchText?.Trim();

        // Filter picker
        var q = _allAchieves.AsEnumerable();
        if (!string.IsNullOrEmpty(s))
        {
            if (int.TryParse(s, out var id))
                q = q.Where(a => a.Id == id || a.Name.Contains(s, StringComparison.OrdinalIgnoreCase));
            else
                q = q.Where(a => a.Name.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                                 (a.Des?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        FilteredAchieves = q.Take(200).ToList();
        OnPropertyChanged(nameof(FilteredAchieves));

        // Filter completed list (with name lookup)
        var completed = (Achievements ?? []).Select(id =>
        {
            var cfg = _allAchieves.FirstOrDefault(a => a.Id == id);
            return new CompletedItem(id, cfg?.Name ?? $"#{id}", cfg?.Des ?? "", cfg?.Value ?? 0);
        }).AsEnumerable();

        if (!string.IsNullOrEmpty(s))
        {
            if (int.TryParse(s, out var sid))
                completed = completed.Where(c => c.Id == sid);
            else
                completed = completed.Where(c => c.Name.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                                                  (c.Des?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        FilteredCompleted = completed.OrderBy(c => c.Id).ToList();
        OnPropertyChanged(nameof(FilteredCompleted));
    }

    [RelayCommand] private void Load()
    {
        try
        {
            var bytes = File.ReadAllBytes(FilePath);
            using var ms = new MemoryStream(bytes);
            using var gzip = new GZipStream(ms, CompressionMode.Decompress);
            using var outMs = new MemoryStream();
            gzip.CopyTo(outMs);
            var json = Encoding.UTF8.GetString(outMs.ToArray());
            _currentData = JsonSerializer.Deserialize<AchievementData>(json, JsonOpts) ?? new AchievementData();
            Achievements = new ObservableCollection<int>(_currentData.CompletedAchievement ?? []);
            ApplyFilter();
            RefreshBackups();
            StatusText = $"已加载 {Achievements.Count} 个成就";
        }
        catch (Exception ex) { StatusText = $"加载失败: {ex.Message}"; }
    }

    [RelayCommand] private void Reload() => Load();
    [RelayCommand] private void Apply() { _currentData ??= new AchievementData(); _currentData.CompletedAchievement = [.. Achievements]; StatusText = "更改已应用（需点击保存以写入文件）"; }
    [RelayCommand] private void Save() { try { Apply(); WriteFile(); RefreshBackups(); StatusText = "已保存"; } catch (Exception ex) { StatusText = $"保存失败: {ex.Message}"; } }
    [RelayCommand] private void AddAchieve(int id) { if (!Achievements.Contains(id)) { Achievements.Add(id); ApplyFilter(); StatusText = $"已添加 {id}"; } }
    [RelayCommand] private void Remove(int id) { Achievements.Remove(id); ApplyFilter(); StatusText = $"已删除 {id}"; }
    [RelayCommand] private void RestoreBackup(string? p) { if (p != null) { File.Copy(p, FilePath, true); Load(); } }
    [RelayCommand] private void DeleteBackup(string? p) { if (p != null) { File.Delete(p); RefreshBackups(); } }

    private void WriteFile()
    {
        var json = JsonSerializer.Serialize(_currentData, JsonOpts);
        BackupBeforeSave();
        using var output = new FileStream(FilePath, FileMode.Create);
        using var gzip = new GZipStream(output, CompressionLevel.Optimal);
        var b = Encoding.UTF8.GetBytes(json); gzip.Write(b, 0, b.Length);
    }
    private void BackupBeforeSave()
    {
        if (!File.Exists(FilePath)) return;
        var d = Path.Combine(GlobalDir, "Backup"); Directory.CreateDirectory(d);
        var latest = Directory.GetFiles(d, "acheve_*.sav").OrderByDescending(f => f).FirstOrDefault();
        if (latest != null && Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(FilePath))) == Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(latest)))) return;
        File.Copy(FilePath, Path.Combine(d, $"acheve_{DateTime.Now:yyyyMMdd_HHmmss}.sav"), true);
    }
    private void RefreshBackups()
    {
        var d = Path.Combine(GlobalDir, "Backup");
        if (!Directory.Exists(d)) { Backups = []; return; }
        Backups = new ObservableCollection<BackupInfo>(
            Directory.GetFiles(d, "acheve_*.sav")
                .Select(f => new BackupInfo(f, Path.GetFileName(f), File.GetLastWriteTime(f)))
                .OrderByDescending(b => b.BackupTime));
    }
}
