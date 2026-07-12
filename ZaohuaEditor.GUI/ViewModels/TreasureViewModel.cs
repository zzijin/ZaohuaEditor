using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using ZaohuaEditor.Core.Models;
using ZaohuaEditor.Core.Services;

namespace ZaohuaEditor.GUI.ViewModels;

public partial class TreasureViewModel : ViewModel
{
    private readonly SaveFileService _saveFileService;
    private readonly ConfigLookupService _config;
    private readonly ItemDatabase _itemDb;

    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _treasureName = "";
    [ObservableProperty] private int _activeGemId;
    [ObservableProperty] private int _treeMoneyDisplay;
    [ObservableProperty] private int _treeAllMoneyDisplay;
    [ObservableProperty] private bool _isShenNong;  // gemId==2
    [ObservableProperty] private string _plotCapacity = "";

    // Tree nodes for current gem
    public ObservableCollection<TreeItem> TreeNodes { get; } = [];
    // Talents
    public ObservableCollection<TalentItem> Talents { get; } = [];
    // Pasture (ShenNong only) — 合并灵地与建筑为一个列表
    public ObservableCollection<PastureSlotItem> PastureSlots { get; } = [];
    public ObservableCollection<UnlockBuildItem> UnlockBuilds { get; } = [];

    // Store original full treeStoList to preserve other gem's nodes
    private List<TreeSto>? _allTreeStos;

    public TreasureViewModel(SaveFileService saveFileService, ConfigLookupService config, ItemDatabase itemDb)
    {
        _saveFileService = saveFileService;
        _config = config;
        _itemDb = itemDb;
        _saveFileService.SaveDataChanged += () => LoadFromSaveCommand.Execute(null);
        if (_saveFileService.CurrentSave != null)
            LoadFromSaveCommand.Execute(null);
    }

    [RelayCommand]
    private void LoadFromSave()
    {
        try
        {
            var save = _saveFileService.CurrentSave;
            if (save?.PlayerSto == null) { StatusText = "请先加载存档"; return; }

            ActiveGemId = save.PlayerSto.GemId;
            IsShenNong = ActiveGemId == 2;
            TreasureName = ActiveGemId switch { 1 => "造化混沌珠", 2 => "造化神农鼎", _ => "未知至宝" };
            TreeMoneyDisplay = save.PlayerSto.TreeMoney;
            TreeAllMoneyDisplay = save.PlayerSto.TreeAllMoney;

            // Load tree nodes (filter by active gemId)
            _allTreeStos = save.TreeStoList ?? [];
            TreeNodes.Clear();
            foreach (var tree in _config.Trees.Values.Where(t => t.GemId == ActiveGemId).OrderBy(t => t.StoreyId).ThenBy(t => t.GroupId).ThenBy(t => t.Index))
            {
                var sto = _allTreeStos.FirstOrDefault(s => s.TreeId == tree.Id);
                TreeNodes.Add(new TreeItem(tree, sto?.IsStudy ?? false, sto?.IsNew ?? true));
            }

            // Load talents
            Talents.Clear();
            var talentDic = save.FileSto?.TalentDic ?? new Dictionary<string, int>();
            foreach (var t in _config.Talents.Values.OrderBy(t => t.Id))
            {
                Talents.Add(new TalentItem(t, talentDic.ContainsKey(t.Key)));
            }

            // Load pasture data (ShenNong only)
            PastureSlots.Clear();
            UnlockBuilds.Clear();
            if (IsShenNong)
            {
                var allBuilds = save.PastureBuildStoList ?? [];
                foreach (var plot in save.PasturePlotStoList ?? [])
                {
                    var build = allBuilds.FirstOrDefault(b => b.Id == plot.BuildStoId);
                    PastureSlots.Add(new PastureSlotItem(plot, build, _config, _itemDb));
                }
                // 没有对应灵地的孤立建筑也加入
                foreach (var b in allBuilds)
                {
                    if (!PastureSlots.Any(s => s.Build?.Id == b.Id))
                        PastureSlots.Add(new PastureSlotItem(new PasturePlotSto { Id = 0, Pos = b.Pos, BuildStoId = b.Id }, b, _config, _itemDb));
                }

                var unlockDic = save.PlayerSto?.UnlockPastureBuildDic ?? new Dictionary<string, int>();
                foreach (var pb in _config.PastureBuilds.Values.OrderBy(p => p.Id))
                    UnlockBuilds.Add(new UnlockBuildItem(pb, unlockDic.ContainsKey(pb.Id.ToString())));

                // 容量: 基础4 + 扩灵天赋激活+5
                var baseCapacity = 4;
                var hasKuoLing = talentDic.ContainsKey("KuoLing");
                var capacity = baseCapacity + (hasKuoLing ? 5 : 0);
                PlotCapacity = $"容量 {capacity}（已用 {PastureSlots.Count}，可用 {capacity - PastureSlots.Count}）";
            }

            StatusText = $"已加载至宝数据: {TreasureName} (gemId={ActiveGemId})";
        }
        catch (Exception ex) { StatusText = $"加载失败: {ex.Message}"; }
    }

    [RelayCommand]
    private void Apply()
    {
        try
        {
            var save = _saveFileService.CurrentSave;
            if (save?.PlayerSto == null) return;

            // Ensure talentDic initialized
            save.FileSto ??= new FileSto();
            save.FileSto.TalentDic ??= [];
            var talentDic = save.FileSto.TalentDic;

            // Ensure lists initialized
            save.TreeStoList ??= [];
            save.ArtStoList ??= [];
            save.MagicStoList ??= [];

            // Process node state changes and apply effects
            foreach (var item in TreeNodes.Where(n => n.HasChanged))
            {
                var effStr = item.IsStudy ? item.Config.Eff : item.Config.ResetEff;
                if (string.IsNullOrEmpty(effStr)) continue;

                foreach (var part in ParseEffects(effStr))
                {
                    ApplyEffect(part, item.IsStudy, save, talentDic);
                }
            }

            // treeStoList: replace nodes for active gem, keep other gem's nodes unchanged
            var updatedNodes = (_allTreeStos ?? [])
                .Where(s => _config.Trees.TryGetValue(s.TreeId, out var tc) && tc.GemId != ActiveGemId)
                .ToList();
            foreach (var item in TreeNodes)
            {
                updatedNodes.Add(new TreeSto
                {
                    Id = ActiveGemId,
                    TreeId = item.Config.Id,
                    IsNew = item.IsNew,
                    IsStudy = item.IsStudy
                });
            }
            save.TreeStoList = updatedNodes;

            // Sync talentDic back
            save.FileSto.TalentDic = talentDic;

            _saveFileService.MarkTreeModified();

            // pasture (ShenNong only)
            if (IsShenNong)
            {
                save.PlayerSto.UnlockPastureBuildDic ??= [];
                foreach (var ub in UnlockBuilds.Where(u => u.Selected))
                    save.PlayerSto.UnlockPastureBuildDic[ub.Config.Id.ToString()] = -1;
                foreach (var ub in UnlockBuilds.Where(u => !u.Selected))
                    save.PlayerSto.UnlockPastureBuildDic.Remove(ub.Config.Id.ToString());
                _saveFileService.MarkPastureModified();
            }

            // Save pasture data back
            if (IsShenNong)
            {
                // 检查坐标不重叠
                var positions = new HashSet<(int, int)>();
                var plots = new List<PasturePlotSto>();
                var builds = new List<PastureBuildSto>();
                var usedBuildIds = new HashSet<int>();

                // 先收集所有已有建筑 ID，防止重复
                foreach (var slot in PastureSlots)
                    if (slot.Build != null && slot.Build.Id > 0)
                        usedBuildIds.Add(slot.Build.Id);
                int nextBuildId = usedBuildIds.Count > 0 ? usedBuildIds.Max() + 1 : 1;

                foreach (var slot in PastureSlots)
                {
                    var key = (slot.X, slot.Y);
                    if (slot.X < 0 || slot.X > 9 || slot.Y < 0 || slot.Y > 9)
                    { StatusText = $"坐标 ({slot.X},{slot.Y}) 越界（0-9）"; return; }
                    if (!positions.Add(key)) { StatusText = $"坐标 ({slot.X},{slot.Y}) 重复，请修正"; return; }

                    if (slot.BuildId > 0)
                    {
                        slot.Build ??= new PastureBuildSto();
                        // 新建筑或无 ID → 分配唯一 ID
                        if (slot.Build.Id == 0 || usedBuildIds.Contains(slot.Build.Id))
                        {
                            if (slot.Build.Id > 0) usedBuildIds.Remove(slot.Build.Id);
                            slot.Build.Id = nextBuildId++;
                        }
                        usedBuildIds.Add(slot.Build.Id);
                        slot.SyncToBuild();
                        builds.Add(slot.Build);
                    }
                    else
                    {
                        slot.Build = null;
                    }

                    slot.SyncToPlot();   // Build?.Id 此时已确定，Plot.BuildStoId 必然正确
                    plots.Add(slot.Plot);
                }

                // 最终一致性：清理所有指向不存在建筑的 buildStoId
                var validBuildIds = new HashSet<int>(builds.Select(b => b.Id));
                foreach (var plot in plots)
                    if (plot.BuildStoId > 0 && !validBuildIds.Contains(plot.BuildStoId))
                        plot.BuildStoId = 0;

                save.PasturePlotStoList = plots;
                save.PastureBuildStoList = builds;
            }

            StatusText = "更改已应用（需在存档管理页面保存）";
        }
        catch (Exception ex) { StatusText = $"应用失败: {ex.Message}"; }
    }

    [RelayCommand]
    private void AddPlot()
    {
        if (PastureSlots.Count >= 100) { StatusText = "灵地数量已达上限 100"; return; }
        // 找一个不重复的空坐标 (0-9, 10×10 网格)
        var used = new HashSet<(int, int)>(PastureSlots.Select(s => (s.X, s.Y)));
        int nx = 0, ny = 0;
        while (used.Contains((nx, ny)) || nx > 9 || ny > 9)
        {
            nx++; if (nx > 9) { nx = 0; ny++; }
            if (ny > 9) break;
        }
        if (nx > 9 || ny > 9) { StatusText = "10×10 网格已满，无法添加"; return; }

        var plotId = PastureSlots.Count > 0 ? PastureSlots.Max(s => s.Plot.Id) + 1 : 1;
        var plot = new PasturePlotSto { Id = plotId, Pos = new Pos { X = nx, Y = ny }, BuildStoId = 0 };
        PastureSlots.Add(new PastureSlotItem(plot, null, _config, _itemDb));
    }

    [RelayCommand]
    private void RemovePlot(PastureSlotItem? item)
    {
        if (item == null) return;
        PastureSlots.Remove(item);
    }

    [RelayCommand]
    private void ClearPlot(PastureSlotItem? item)
    {
        if (item == null) return;
        item.BuildId = 0;
        item.Build = null;
        item.ItemSedId = 0;
        item.Number = 0;
    }

    // ---- Effect Parsing & Application ----

    /// <summary>按 & 拆分效果字符串，忽略空段（处理 && 的情况）。</summary>
    private static List<string> ParseEffects(string eff)
    {
        return eff.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
    }

    /// <summary>应用单条效果指令到存档数据。</summary>
    private void ApplyEffect(string part, bool isActivating, SaveData save, Dictionary<string, int> talentDic)
    {
        var parts = part.Split(',');
        if (parts.Length < 2) return;
        var cmd = parts[0];

        switch (cmd)
        {
            case "UpdateTalent":
                // eff="UpdateTalent,talentId,1" → 激活，value=1
                // resetEff="UpdateTalent,talentId,-1" → 移除
                if (int.TryParse(parts[1], out var talentId))
                {
                    var talent = _config.Talents.GetValueOrDefault(talentId);
                    if (talent != null)
                    {
                        if (isActivating)
                            talentDic[talent.Key] = 1;
                        else
                            talentDic.Remove(talent.Key);

                        // Reflect in UI
                        var talentItem = Talents.FirstOrDefault(t => t.Config.Id == talentId);
                        if (talentItem != null)
                            talentItem.Selected = isActivating;
                    }
                }
                break;

            case "UpdateMagic":
                // eff="UpdateMagic,sedId,1" → 习得术法
                if (int.TryParse(parts[1], out var magicSedId))
                {
                    if (isActivating)
                        AddMagicOrArt(save, magicSedId, isArt: false);
                    else
                        RemoveMagicOrArt(save, magicSedId, isArt: false);
                }
                break;

            case "UpdateArt":
                // eff="UpdateArt,sedId,1" → 习得功法
                if (int.TryParse(parts[1], out var artSedId))
                {
                    if (isActivating)
                        AddMagicOrArt(save, artSedId, isArt: true);
                    else
                        RemoveMagicOrArt(save, artSedId, isArt: true);
                }
                break;

            case "UpdatePastureBuild":
                // eff="UpdatePastureBuild,buildId,-1" → 解锁
                // resetEff="UpdatePastureBuild,buildId,1" → 锁定
                if (int.TryParse(parts[1], out var buildId))
                {
                    var key = buildId.ToString();
                    save.PlayerSto!.UnlockPastureBuildDic ??= [];
                    if (isActivating)
                        save.PlayerSto.UnlockPastureBuildDic[key] = -1;
                    else
                        save.PlayerSto.UnlockPastureBuildDic.Remove(key);

                    // Reflect in UI
                    var ubItem = UnlockBuilds.FirstOrDefault(u => u.Config.Id == buildId);
                    if (ubItem != null)
                        ubItem.Selected = isActivating;
                }
                _saveFileService.MarkPastureModified();
                break;
        }
    }

    private void AddMagicOrArt(SaveData save, int sedId, bool isArt)
    {
        var entry = _itemDb.AllItems.FirstOrDefault(e => e.SedId == sedId);
        if (entry == null) return;

        var blendEnum = entry.TypeId switch { >= 201 and <= 206 => 1, >= 221 and <= 226 => 2, _ => isArt ? 1 : 2 };

        if (isArt)
        {
            if (save.ArtStoList!.Any(a => a.ArtId?.SedId == sedId && a.NpcStoId == 10000)) return;
            var maxId = save.ArtStoList!.Count > 0 ? save.ArtStoList.Max(a => a.Id) : 0;
            save.ArtStoList!.Add(new ArtSto
            {
                Id = maxId + 1,
                NpcStoId = 10000,
                ArtId = new BlendId { BlendEnum = blendEnum, SedId = sedId },
                Flag = 7
            });
        }
        else
        {
            if (save.MagicStoList!.Any(m => m.MagicId?.SedId == sedId && m.NpcStoId == 10000)) return;
            var maxId = save.MagicStoList!.Count > 0 ? save.MagicStoList.Max(m => m.Id) : 0;
            save.MagicStoList!.Add(new MagicSto
            {
                Id = maxId + 1,
                NpcStoId = 10000,
                MagicId = new BlendId { BlendEnum = blendEnum, SedId = sedId },
                Flag = 7
            });
        }
    }

    private static void RemoveMagicOrArt(SaveData save, int sedId, bool isArt)
    {
        if (isArt)
        {
            var existing = save.ArtStoList?.FirstOrDefault(a => a.ArtId?.SedId == sedId && a.NpcStoId == 10000);
            if (existing != null) save.ArtStoList!.Remove(existing);
        }
        else
        {
            var existing = save.MagicStoList?.FirstOrDefault(m => m.MagicId?.SedId == sedId && m.NpcStoId == 10000);
            if (existing != null) save.MagicStoList!.Remove(existing);
        }
    }

    // ---- Internal Bindable Items ----

    public partial class TreeItem(TreeConfig config, bool isStudy, bool isNew) : ObservableObject
    {
        public TreeConfig Config => config;
        public string Name => config.Name;
        public string Des => config.Des;
        public int StoreyId => config.StoreyId;
        public int GroupId => config.GroupId;
        public string Eff => config.Eff;
        public string LimitDes => config.LimitDes;
        public bool OriginalIsStudy { get; } = isStudy;

        [ObservableProperty] private bool _isStudy = isStudy;
        [ObservableProperty] private bool _isNew = isNew;

        partial void OnIsStudyChanged(bool value) => OnPropertyChanged(nameof(HasChanged));
        public bool HasChanged => IsStudy != OriginalIsStudy;

        /// <summary>静态描述：研究此节点后效果能否完整生效。</summary>
        public string EffectStatus
        {
            get
            {
                var eff = config.Eff;
                if (string.IsNullOrEmpty(eff)) return "—";
                var parts = ParseEffects(eff);
                if (parts.Count == 0) return "—";

                var supported = parts.Count(IsSupportedEffect);
                if (supported == parts.Count) return "完整生效";
                if (supported == 0) return "暂不生效";
                return "部分生效";
            }
        }
    }

    private static bool IsSupportedEffect(string part)
    {
        var cmd = part.Split(',')[0];
        return cmd is "UpdateTalent" or "UpdateMagic" or "UpdateArt" or "UpdatePastureBuild";
    }

    private static string GetEffectStatus(string part)
    {
        return IsSupportedEffect(part) ? "完整生效" : "部分生效";
    }

    public partial class TalentItem(TalentConfig config, bool selected) : ObservableObject
    {
        public TalentConfig Config => config;
        public string Name => config.Name;
        public string Des => config.Des;
        [ObservableProperty] private bool _selected = selected;
    }

    /// <summary>合并的灵地+建筑行。每行代表一块灵地，可关联一个建筑。</summary>
    public partial class PastureSlotItem : ObservableObject
    {
        private readonly ConfigLookupService _config;
        private readonly ItemDatabase _itemDb;
        public PasturePlotSto Plot { get; }
        public PastureBuildSto? Build { get; set; }

        [ObservableProperty] private int _x;
        [ObservableProperty] private int _y;
        [ObservableProperty] private int _buildId;       // 0=空地, >0 = TbPastureBuildCfg.id
        [ObservableProperty] private int _itemSedId;      // 种植物品 sedId
        [ObservableProperty] private int _number;         // 产量

        public List<BuildOption> BuildOptions
        {
            get
            {
                var list = new List<BuildOption> { new(0, "空地") };
                list.AddRange(_config.PastureBuilds.Values.OrderBy(b => b.Id)
                    .Select(b => new BuildOption(b.Id, b.Name)));
                return list;
            }
        }

        public string BuildTypeName => _config.PastureBuilds.TryGetValue(BuildId, out var bc) ? bc.Name : "空地";
        public bool HasBuilding => BuildId > 0;

        partial void OnBuildIdChanged(int value)
        {
            OnPropertyChanged(nameof(BuildTypeName));
            OnPropertyChanged(nameof(HasBuilding));
            if (value == 0) { ItemSedId = 0; Number = 0; }
            else if (value == 9)
            {
                ItemSedId = 990005;           // 灵石洞：固定产出下品灵石
                if (Build != null)
                {
                    Build.GrowTime = 15;       // 初始生长时间
                    Build.IsAutoCollect = true; // 自动收集
                }
            }
            else if (ItemSedId == 990005) { ItemSedId = 0; }
        }

        public PastureSlotItem(PasturePlotSto plot, PastureBuildSto? build, ConfigLookupService config, ItemDatabase itemDb)
        {
            _config = config; _itemDb = itemDb;
            Plot = plot;
            Build = build;
            X = plot.Pos?.X ?? (build?.Pos?.X ?? 0);
            Y = plot.Pos?.Y ?? (build?.Pos?.Y ?? 0);
            BuildId = build?.BuildId ?? 0;
            ItemSedId = build?.ItemId?.SedId ?? 0;
            Number = build?.Number ?? 0;
        }

        public void SyncToPlot()
        {
            Plot.Pos ??= new Pos();
            Plot.Pos.X = X; Plot.Pos.Y = Y;
            Plot.BuildStoId = Build?.Id ?? 0;
        }

        public void SyncToBuild()
        {
            if (Build == null) return;
            Build.Pos ??= new Pos();
            Build.Pos.X = X; Build.Pos.Y = Y;
            Build.BuildId = BuildId;
            Build.ItemId ??= new BlendId();
            Build.ItemId.SedId = ItemSedId;
            Build.ItemId.BlendEnum = ItemSedId > 0 ? GetBlendEnum(ItemSedId) : 0;
            Build.Number = Number;
        }

        private int GetBlendEnum(int sedId)
        {
            var entry = _itemDb.AllItems.FirstOrDefault(e => e.SedId == sedId);
            if (entry == null) return 3;
            return entry.TypeId switch { >= 201 and <= 206 => 1, >= 221 and <= 226 => 2, _ => 3 };
        }
    }

    public record BuildOption(int Id, string Name);

    public partial class UnlockBuildItem(PastureBuildConfig config, bool selected) : ObservableObject
    {
        public PastureBuildConfig Config => config;
        public string Name => config.Name;
        public string EffDes => config.EffDes;
        [ObservableProperty] private bool _selected = selected;
    }
}
