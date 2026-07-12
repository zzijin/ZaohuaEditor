using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ZaohuaEditor.Core.Json;
using ZaohuaEditor.Core.Models;
using ZaohuaEditor.Core.Services;

namespace ZaohuaEditor.GUI.ViewModels;

public partial class ReincarnationViewModel : ViewModel
{
    private static readonly string GlobalDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "Low",
        "XiaMenLeiYun", "Zaohua", "Save");
    private static readonly string FilePath = Path.Combine(GlobalDir, "endReward.sav");
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true, WriteIndented = false,
        NumberHandling = JsonNumberHandling.AllowReadingFromString, Converters = { new SafeIntConverter(), new SafeFloatConverter() } };

    private readonly ItemDatabase _itemDb;
    private Dictionary<string, JsonElement>? _rootDict;

    [ObservableProperty] private string _statusText = "";

    // -- Editable items --
    public class EditableItem(EndRewardConfig c, int cnt) : ObservableObject
    {
        public EndRewardConfig Config => c; public string Name => c.Name; public int Id => c.Id;
        private int _count = cnt; public int Count { get => _count; set => SetProperty(ref _count, value); }
        private bool _selected; public bool Selected { get => _selected; set => SetProperty(ref _selected, value); }
        public void SyncToCount() => Count = Selected ? 1 : 0;
    }
    public List<EditableItem> AttributeItems { get; } = [];
    public List<EditableItem> GemItems { get; } = [];
    public List<EditableItem> TalentItems { get; } = [];

    // -- Unlockable items --
    public class UnlockableItem(ItemEntry e, ItemDatabase itemDb) : ObservableObject
    {
        private readonly ItemEntry _entry = e;
        public int SedId => _entry.SedId; public string Name => _entry.Name; public string GradeName => _entry.GradeName;
        public string Des => _entry.Des; public string EffDes => _entry.EffDes; public string Attribute => _entry.Attribute; public int TypeId => _entry.TypeId;
        public string CategoryName => itemDb.GetCategoryName(_entry.TypeId);
        public string TypeName => _entry.TypeId switch {
            201=>"心法",202=>"武技",203=>"功法",204=>"功法",205=>"功法",206=>"功法",
            221=>"术法",222=>"术法",223=>"术法",224=>"术法",225=>"术法",226=>"术法",
            _=>"道具" };
        private bool _unlocked; public bool Unlocked { get=>_unlocked; set=>SetProperty(ref _unlocked, value); }
        private bool _enabled; public bool Enabled { get=>_enabled; set=>SetProperty(ref _enabled, value); }
    }
    private List<UnlockableItem> _allArts = [], _allMagics = [], _allPacks = [];
    public List<UnlockableItem> FilteredArts { get; set; } = [];
    public List<UnlockableItem> FilteredMagics { get; set; } = [];
    public List<UnlockableItem> FilteredPacks { get; set; } = [];
    /// <summary>每页独立的筛选/搜索状态。</summary>
    public partial class FilterState : ObservableObject
    {
        [ObservableProperty] private string _searchText = "";
        [ObservableProperty] private bool _showUnlockedOnly, _showEnabledOnly;

        partial void OnSearchTextChanged(string value) => OnFiltersChanged();
        partial void OnShowUnlockedOnlyChanged(bool value) => OnFiltersChanged();
        partial void OnShowEnabledOnlyChanged(bool value) => OnFiltersChanged();

        public static readonly string[] ElemNames = ["无", "金", "木", "水", "火", "土", "冰", "风", "雷"];
        public List<ElemItem> ElemFilters { get; } = ElemNames.Select(n => new ElemItem(n)).ToList();

        public static readonly CatItem[] DefaultPackCatFilters =
        [
            new("防具", [101,102,103,104]),
            new("法宝", [151,152,153,154,155,156,157,158,159,160,161,162,163,164,165,166,167,168,169,170,171,172,173,174,175,176,177,178,179,180,181,182,183,200]),
            new("丹药", [241,242,243,244,245,246,260]),
            new("灵草", [341,342,343,360]),
            new("材料", [361,362,363,364,380]),
            new("符箓", [261,262,263,264,265,280]),
            new("丹炉", [906]),
        ];

        public List<CatItem> PackCatFilters { get; } = DefaultPackCatFilters.Select(c => new CatItem(c.Name, c.TypeIds)).ToList();

        public FilterState()
        {
            foreach (var e in ElemFilters) e.SelectedChanged += () => OnFiltersChanged();
            foreach (var c in PackCatFilters) c.SelectedChanged += () => OnFiltersChanged();
        }

        public event Action? FiltersChanged;
        private void OnFiltersChanged() => FiltersChanged?.Invoke();
    }

    public class ElemItem(string name) : ObservableObject
    {
        public string Name => name;
        private bool _selected;
        public bool Selected { get => _selected; set { if (SetProperty(ref _selected, value)) SelectedChanged?.Invoke(); } }
        public event Action? SelectedChanged;
    }

    public class CatItem(string name, int[] typeIds) : ObservableObject
    {
        public string Name => name;
        public int[] TypeIds => typeIds;
        private bool _selected;
        public bool Selected { get => _selected; set { if (SetProperty(ref _selected, value)) SelectedChanged?.Invoke(); } }
        public event Action? SelectedChanged;
    }

    [ObservableProperty] private ObservableCollection<BackupInfo> _backups = [];

    // 每页独立筛选状态
    public FilterState ArtFilter { get; } = new();
    public FilterState MagicFilter { get; } = new();
    public FilterState PackFilter { get; } = new();

    public ReincarnationViewModel(ConfigLookupService config, ItemDatabase itemDb)
    {
        _itemDb = itemDb;
        foreach (var er in config.EndRewards.Values.OrderBy(e => e.Id))
        {
            var item = new EditableItem(er, 0);
            if (er.Effect.StartsWith("UpdateAttribute,")) AttributeItems.Add(item);
            else if (er.Effect.StartsWith("attribId,")) GemItems.Add(item);
            else if (er.CreateItemId == 0) TalentItems.Add(item); // exclude item-reward entries (use createItemId)
        }
        _allArts = itemDb.AllItems.Where(e => e.TypeId is >= 201 and <= 207).OrderBy(e => e.Name).Select(e => new UnlockableItem(e, itemDb)).ToList();
        _allMagics = itemDb.AllItems.Where(e => e.TypeId is >= 221 and <= 227).OrderBy(e => e.Name).Select(e => new UnlockableItem(e, itemDb)).ToList();
        // Packs: 仅包含分类筛选器已定义的类型，排除功法/术法
        var packTypeIds = new HashSet<int>(FilterState.DefaultPackCatFilters.SelectMany(c => c.TypeIds));
        _allPacks = itemDb.AllItems.Where(e => e.TypeId > 0 && e.TypeId is not (>=201 and <=207) and not (>=221 and <=227) && packTypeIds.Contains(e.TypeId)).OrderBy(e => e.TypeId).ThenBy(e => e.Name).Select(e => new UnlockableItem(e, itemDb)).ToList();
        FilteredArts = _allArts; FilteredMagics = _allMagics; FilteredPacks = _allPacks;
        ArtFilter.FiltersChanged += () => ApplySearch();
        MagicFilter.FiltersChanged += () => ApplySearch();
        PackFilter.FiltersChanged += () => ApplySearch();
        if (File.Exists(FilePath)) LoadCommand.Execute(null);
    }

    [RelayCommand] private void Load()
    {
        try
        {
            var bytes = File.ReadAllBytes(FilePath);
            using var ms = new MemoryStream(bytes); using var gzip = new GZipStream(ms, CompressionMode.Decompress);
            using var outMs = new MemoryStream(); gzip.CopyTo(outMs);
            var json = Encoding.UTF8.GetString(outMs.ToArray());
            _rootDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, JsonOpts) ?? [];

            var stos = new Dictionary<string, int>();
            if (_rootDict.TryGetValue("unlockEndRewardStos", out var s)) stos = JsonSerializer.Deserialize<Dictionary<string, int>>(s.GetRawText(), JsonOpts) ?? [];
            foreach (var item in AttributeItems) item.Count = stos.TryGetValue(item.Id.ToString(), out var c) ? c : 0;
            foreach (var item in GemItems) { var v = stos.TryGetValue(item.Id.ToString(), out var c) ? c : 0; item.Selected = v != 0; }
            foreach (var item in TalentItems) { var v = stos.TryGetValue(item.Id.ToString(), out var c) ? c : 0; item.Selected = v != 0; }

            var unlocked = new HashSet<int>(); var enabled = new HashSet<int>();
            if (_rootDict.TryGetValue("unlockItems", out var u)) foreach (var p in JsonSerializer.Deserialize<List<BlendId>>(u.GetRawText(), JsonOpts)!) unlocked.Add(p.SedId * 10 + p.BlendEnum);
            if (_rootDict.TryGetValue("unlockEndRewardItemStos", out var e)) foreach (var p in JsonSerializer.Deserialize<List<BlendId>>(e.GetRawText(), JsonOpts)!) enabled.Add(p.SedId * 10 + p.BlendEnum);
            foreach (var item in _allArts.Concat(_allMagics).Concat(_allPacks))
            {
                var key = item.SedId * 10 + (item.TypeId switch { >=201 and <=206 => 1, >=221 and <=226 => 2, _ => 3 });
                item.Unlocked = unlocked.Contains(key); item.Enabled = enabled.Contains(key);
            }
            ApplySearch(); RefreshBackups(); StatusText = "已加载";
        }
        catch (Exception ex) { StatusText = $"加载失败: {ex.Message}"; }
    }

    [RelayCommand] private void Reload() => Load();

    private void ApplySearch()
    {
        FilteredArts = FilterList(_allArts, ArtFilter);
        FilteredMagics = FilterList(_allMagics, MagicFilter);
        FilteredPacks = FilterList(_allPacks, PackFilter);
        OnPropertyChanged(nameof(FilteredArts)); OnPropertyChanged(nameof(FilteredMagics)); OnPropertyChanged(nameof(FilteredPacks));
    }
    private static List<UnlockableItem> FilterList(List<UnlockableItem> src, FilterState f)
    {
        var q = src.AsEnumerable();
        var s = f.SearchText?.Trim();
        if (!string.IsNullOrEmpty(s)) q = q.Where(i => i.Name.Contains(s, StringComparison.OrdinalIgnoreCase) || i.SedId.ToString() == s);
        if (f.ShowUnlockedOnly) q = q.Where(i => i.Unlocked);
        if (f.ShowEnabledOnly) q = q.Where(i => i.Enabled);

        // 二级分类筛选
        var selCats = f.PackCatFilters.Where(c => c.Selected).ToList();
        if (selCats.Count > 0 && selCats.Count < f.PackCatFilters.Count)
        {
            var typeIds = new HashSet<int>(selCats.SelectMany(c => c.TypeIds));
            q = q.Where(i => typeIds.Contains(i.TypeId));
        }

        // 元素属性筛选
        var active = f.ElemFilters.Where(e => e.Selected).Select(e => e.Name).ToHashSet();
        if (active.Count > 0 && active.Count < f.ElemFilters.Count)
            q = q.Where(i =>
            {
                var a = i.Attribute;
                if (string.IsNullOrEmpty(a) || a == "无") return active.Contains("无");
                return active.Any(x => a.Contains(x));
            });

        return q.ToList();
    }

    [RelayCommand] private void Apply()
    {
        if (_rootDict == null) return;
        foreach (var item in GemItems) item.SyncToCount();
        foreach (var item in TalentItems) item.SyncToCount();
        var stos = new Dictionary<string, int>();
        foreach (var item in AttributeItems) if (item.Count != 0) stos[item.Id.ToString()] = item.Count;
        foreach (var item in GemItems) if (item.Count != 0) stos[item.Id.ToString()] = item.Count;
        foreach (var item in TalentItems) if (item.Count != 0) stos[item.Id.ToString()] = item.Count;
        _rootDict["unlockEndRewardStos"] = JsonSerializer.SerializeToElement(stos, JsonOpts);
        var unlocks = new List<BlendId>(); var enabled = new List<BlendId>();
        foreach (var item in _allArts.Concat(_allMagics).Concat(_allPacks))
        {
            var be = item.TypeId switch { >=201 and <=206 => 1, >=221 and <=226 => 2, _ => 3 };
            if (item.Unlocked) unlocks.Add(new BlendId { BlendEnum = be, SedId = item.SedId });
            if (item.Enabled) enabled.Add(new BlendId { BlendEnum = be, SedId = item.SedId });
        }
        var unlocksJson = unlocks.Select(x => new { blendEnum = x.BlendEnum, sedId = x.SedId }).ToList();
        var enabledJson = enabled.Select(x => new { blendEnum = x.BlendEnum, sedId = x.SedId }).ToList();
        _rootDict["unlockItems"] = JsonSerializer.SerializeToElement(unlocksJson, JsonOpts);
        _rootDict["unlockEndRewardItemStos"] = JsonSerializer.SerializeToElement(enabledJson, JsonOpts);
        StatusText = "更改已应用（需在轮回管理页面保存）";
    }

    [RelayCommand] private void Save() { try { Apply(); WriteFile(); RefreshBackups(); StatusText = "已保存"; } catch (Exception ex) { StatusText = $"保存失败: {ex.Message}"; } }
    [RelayCommand] private void RestoreBackup(string? p) { if (p!=null) { try { File.Copy(p,FilePath,true); Load(); StatusText = "已从备份恢复"; } catch (Exception ex) { StatusText = $"恢复失败: {ex.Message}"; } } }
    [RelayCommand] private void DeleteBackup(string? p) { if (p!=null) { File.Delete(p); RefreshBackups(); } }

    private void WriteFile() { var json = JsonSerializer.Serialize(_rootDict, JsonOpts); BackupBeforeSave(); using var fs = new FileStream(FilePath, FileMode.Create); using var gz = new GZipStream(fs, CompressionLevel.Optimal); var b = Encoding.UTF8.GetBytes(json); gz.Write(b,0,b.Length); }
    private void BackupBeforeSave()
    {
        if (!File.Exists(FilePath)) return;
        var d = Path.Combine(GlobalDir,"Backup"); Directory.CreateDirectory(d);
        var baseName = Path.GetFileNameWithoutExtension(FilePath);
        var latest = Directory.GetFiles(d,$"endReward_*.sav").OrderByDescending(f=>f).FirstOrDefault();
        if (latest != null && ComputeHash(FilePath) == ComputeHash(latest)) return;
        File.Copy(FilePath,Path.Combine(d,$"endReward_{DateTime.Now:yyyyMMdd_HHmmss}.sav"),true);
    }
    private static string ComputeHash(string p) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(p)));
    private void RefreshBackups() { var d = Path.Combine(GlobalDir,"Backup"); if (!Directory.Exists(d)) { Backups = []; return; } Backups = new ObservableCollection<BackupInfo>(Directory.GetFiles(d,"endReward_*.sav").Select(f => new BackupInfo(f,Path.GetFileName(f),File.GetLastWriteTime(f))).OrderByDescending(b=>b.BackupTime)); }
}
