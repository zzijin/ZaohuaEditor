using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using ZaohuaEditor.Core.Models;
using ZaohuaEditor.Core.Services;

namespace ZaohuaEditor.GUI.ViewModels;

public partial class CharacterViewModel : ViewModel
{
    private readonly SaveFileService _saveFileService;
    private readonly ILogger<CharacterViewModel> _logger;

    // Player info
    [ObservableProperty] private string _characterName = "";
    [ObservableProperty] private int _age;
    [ObservableProperty] private int _chapterId;
    [ObservableProperty] private int _roleId;

    // Core stats (from npcStoList dicAttrib)
    [ObservableProperty] private double _year;        // 寿元
    [ObservableProperty] private double _hp;           // 气血
    [ObservableProperty] private double _action;       // 精力
    [ObservableProperty] private double _mind;         // 神魂
    [ObservableProperty] private double _advance;      // 速度
    [ObservableProperty] private double _sorAtt;       // 术攻
    [ObservableProperty] private double _sorDef;       // 术防
    [ObservableProperty] private double _phyAtt;       // 物攻
    [ObservableProperty] private double _phyDef;       // 物防
    [ObservableProperty] private double _armor;        // 护甲
    [ObservableProperty] private double _shield;       // 护罩
    [ObservableProperty] private double _fate;         // 气运
    [ObservableProperty] private double _justice;      // 威望

    // Five elements (灵根)
    [ObservableProperty] private double _gold;
    [ObservableProperty] private double _water;
    [ObservableProperty] private double _wood;
    [ObservableProperty] private double _fire;
    [ObservableProperty] private double _soil;
    [ObservableProperty] private double _ice;
    [ObservableProperty] private double _wind;
    [ObservableProperty] private double _thunder;

    // PlayerSto fields
    [ObservableProperty] private int _treeMoney;
    [ObservableProperty] private double _exp;
    [ObservableProperty] private double _expRatio;
    [ObservableProperty] private double _battleSpeed;
    [ObservableProperty] private int _speedFactor;
    [ObservableProperty] private int _fly;
    [ObservableProperty] private int _exploreLv;

    // Status
    [ObservableProperty] private string _statusText = "";

    // NPC fields
    [ObservableProperty] private int _npcMoney;
    [ObservableProperty] private int _lvId;
    [ObservableProperty] private int _dantianCount;
    [ObservableProperty] private string _dantianUsedText = "";

    public CharacterViewModel(SaveFileService saveFileService, ILogger<CharacterViewModel> logger)
    {
        _saveFileService = saveFileService;
        _logger = logger;
        _saveFileService.SaveDataChanged += () => LoadFromSaveCommand.Execute(null);
        if (_saveFileService.CurrentSave != null)
            LoadFromSaveCommand.Execute(null);
    }

    [RelayCommand]
    private void LoadFromSave()
    {
        var save = _saveFileService.CurrentSave;
        if (save == null)
        {
            StatusText = "请先在存档管理加载存档";
            return;
        }

        var player = save.PlayerSto;
        var npc = save.GetPlayerNpc();

        // PlayerSto
        CharacterName = $"{player?.Surname ?? ""}{player?.Name ?? ""}";
        Age = player?.Age ?? 0;
        RoleId = player?.RoleId ?? 0;
        ChapterId = player?.ChapterId ?? 0;
        TreeMoney = player?.TreeMoney ?? 0;
        Exp = player?.Exp ?? 0;
        ExpRatio = player?.ExpRatio ?? 1;
        BattleSpeed = player?.BattleSpeed ?? 1;
        SpeedFactor = player?.SpeedFactor ?? 1;
        Fly = player?.Fly ?? 0;
        ExploreLv = player?.ExploreLv ?? 1;

        // NPC attributes
        if (npc?.DicAttrib?.Dic != null)
        {
            var d = npc.DicAttrib.Dic;
            Year = GetNum(d, "year");
            Hp = GetNum(d, "hp");
            Action = GetNum(d, "action");
            Mind = GetNum(d, "mind");
            Advance = GetNum(d, "advance");
            SorAtt = GetNum(d, "sorAtt");
            SorDef = GetNum(d, "sorDef");
            PhyAtt = GetNum(d, "phyAtt");
            PhyDef = GetNum(d, "phyDef");
            Armor = GetNum(d, "armor");
            Shield = GetNum(d, "shield");
            Fate = GetNum(d, "fate");
            Justice = GetNum(d, "justice");

            // Elements
            Gold = GetNum(d, "gold");
            Water = GetNum(d, "water");
            Wood = GetNum(d, "wood");
            Fire = GetNum(d, "fire");
            Soil = GetNum(d, "soil");
            Ice = GetNum(d, "ice");
            Wind = GetNum(d, "wind");
            Thunder = GetNum(d, "thunder");
        }
        else
        {
            _logger.LogWarning("Npc dicAttrib is null; character stats not loaded.");
        }

        NpcMoney = npc?.Money ?? 0;
        LvId = npc?.LvId ?? 0;
        var dic = npc?.DicAttrib?.Dic;
        DantianCount = dic != null ? (int)GetNum(dic, "dantianCount") : 0;
        // Dantian grid: player uses npcStoId=0 in dantianStoList (not 10000)
        var slots = save.DantianStoList?
            .Where(d => d.NpcStoId == 0)
            .ToList() ?? [];
        _logger.LogInformation("Dantian: count={Count}, slots={Slots}", DantianCount, slots.Count);
        if (slots.Count > 0)
        {
            var minY = slots.Min(s => s.Y);
            var maxY = slots.Max(s => s.Y);
            // Build row-by-row count (top to bottom) to show layouts like 3-3-3 or 4-3-4
            var rows = Enumerable.Range(minY, maxY - minY + 1)
                .Select(y => slots.Count(s => s.Y == y))
                .ToList();
            DantianUsedText = $"{slots.Count} 格 ({string.Join("-", rows)})";
        }
        else
        {
            DantianUsedText = "0 格";
        }

        StatusText = !string.IsNullOrEmpty(CharacterName) ? $"已加载: {CharacterName}" : "";
        _logger.LogInformation("Character loaded: {CharacterName} (age: {Age}, lv: {LvId})", CharacterName, Age, LvId);
    }

    [RelayCommand]
    private void ApplyChanges()
    {
        var save = _saveFileService.CurrentSave;
        if (save == null) return;

        // Update PlayerSto
        if (save.PlayerSto != null)
        {
            save.PlayerSto.Age = Age;
            save.PlayerSto.TreeMoney = TreeMoney;
            save.PlayerSto.Exp = Exp;
            save.PlayerSto.ExpRatio = ExpRatio;
            save.PlayerSto.BattleSpeed = BattleSpeed;
            save.PlayerSto.SpeedFactor = SpeedFactor;
            save.PlayerSto.Fly = Fly;
            save.PlayerSto.ExploreLv = ExploreLv;
        }

        // Update NPC attributes (SaveFileService handles case duplication on save)
        var npc = save.GetPlayerNpc();
        if (npc?.DicAttrib?.Dic != null)
        {
            var d = npc.DicAttrib.Dic;
            SetNum(d, "year", Year);
            SetNum(d, "hp", Hp);
            SetNum(d, "action", Action);
            SetNum(d, "mind", Mind);
            SetNum(d, "advance", Advance);
            SetNum(d, "sorAtt", SorAtt);
            SetNum(d, "sorDef", SorDef);
            SetNum(d, "phyAtt", PhyAtt);
            SetNum(d, "phyDef", PhyDef);
            SetNum(d, "armor", Armor);
            SetNum(d, "shield", Shield);
            SetNum(d, "fate", Fate);
            SetNum(d, "justice", Justice);

            // Elements
            SetNum(d, "gold", Gold);
            SetNum(d, "water", Water);
            SetNum(d, "wood", Wood);
            SetNum(d, "fire", Fire);
            SetNum(d, "soil", Soil);
            SetNum(d, "ice", Ice);
            SetNum(d, "wind", Wind);
            SetNum(d, "thunder", Thunder);
        }

        if (npc != null)
        {
            npc.Money = NpcMoney;
            npc.LvId = LvId;
        }

        // dantianCount is in dicAttrib.dic
        if (npc?.DicAttrib?.Dic != null)
            SetNum(npc.DicAttrib.Dic, "dantianCount", DantianCount);

        StatusText = "更改已应用（需在存档管理页面点击保存后生效）";
        _saveFileService.MarkNpcsModified();
        _logger.LogInformation("Character changes applied for: {CharacterName}", CharacterName);
    }

    private static double GetNum(Dictionary<string, JsonNode> dic, string key)
    {
        if (dic.TryGetValue(key, out var node) && node != null)
        {
            // Handle both numeric and string-backed JSON values
            if (node.GetValueKind() == System.Text.Json.JsonValueKind.String)
                return double.TryParse(node.GetValue<string>(), out var n) ? n : 0;
            return node.GetValue<double>();
        }
        return 0;
    }

    private static void SetNum(Dictionary<string, JsonNode> dic, string key, double value)
    {
        dic[key] = JsonValue.Create(value);
    }
}
