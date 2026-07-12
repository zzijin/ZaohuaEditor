using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ZaohuaEditor.Core.Models;

/// <summary>
/// 表示完整的存档数据结构。
/// 未知的 JSON 属性通过 ExtensionData 保留。
/// </summary>
public class SaveData
{
    public int Id { get; set; }
    public long RandomSeed { get; set; }
    public FileSto? FileSto { get; set; }
    public PlayerSto? PlayerSto { get; set; }
    public LastBattleRecordSto? LastBattleRecordSto { get; set; }
    public List<ArtSto>? ArtStoList { get; set; }
    public List<MagicSto>? MagicStoList { get; set; }
    public List<SkillSto>? SkillStoList { get; set; }
    public List<DantianSto>? DantianStoList { get; set; }
    public List<DantianUpSto>? DantianUpStoList { get; set; }
    public List<NpcSto>? NpcStoList { get; set; }
    public List<PackSto>? PackStoList { get; set; }
    public List<TreeSto>? TreeStoList { get; set; }
    public List<PasturePlotSto>? PasturePlotStoList { get; set; }
    public List<PastureBuildSto>? PastureBuildStoList { get; set; }

    /// <summary>
    /// 从 npcStoList 获取玩家 NPC 条目 (id=10000)。
    /// </summary>
    public NpcSto? GetPlayerNpc() => NpcStoList?.FirstOrDefault(n => n.Id == 10000);

    /// <summary>
    /// 从 packStoList 获取玩家的背包物品。
    /// </summary>
    public List<PackSto> GetPlayerItems() => PackStoList?.Where(p => p.NpcStoId == 10000).ToList() ?? [];
}

public class FileSto
{
    public string? Version { get; set; }
    public long BuildTime { get; set; }
    public long TotalTime { get; set; }
    public int SaveMode { get; set; }
    public int Difficulty { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Day { get; set; }
    public int Weather { get; set; }
    public int Speed { get; set; }
    public long LastTime { get; set; }
    public int SaveType { get; set; }
    public int CharacterId { get; set; }
    public DifficultySto? DifficultySto { get; set; }
    public JsonObject? Global_valDic { get; set; }
    public Dictionary<string, int>? TalentDic { get; set; }
}

public class DifficultySto
{
    public int AllDifficulty { get; set; }
    public int RoleAttrDifficulty { get; set; }
    public int RoleNumberDifficulty { get; set; }
    public int EnemyAttrDifficulty { get; set; }
    public int EnemyCombatAIDifficulty { get; set; }
}

public class PlayerSto
{
    public int Id { get; set; }
    public int RoleId { get; set; }
    public int GemId { get; set; }
    public int ChapterId { get; set; }
    public string? Surname { get; set; }
    public string? Name { get; set; }
    public int Age { get; set; }
    public double Exp { get; set; }
    public int HpNow { get; set; }
    public int MpNow { get; set; }
    public int ExploreLv { get; set; }
    public int SpeedFactor { get; set; }
    public double BattleSpeed { get; set; }
    public double ExpRatio { get; set; }
    public int TreeMoney { get; set; }
    public int TreeAllMoney { get; set; }
    public Dictionary<string, int>? UnlockPastureBuildDic { get; set; }
    public int Fly { get; set; }
    public Pos? CellPosition { get; set; }
    public Pos? LastPosition { get; set; }
}

public class LastBattleRecordSto
{
    public int BattleMode { get; set; }
    public int BattleType { get; set; }
    public int BattleResult { get; set; }
}

public class ArtSto
{
    public int Id { get; set; }
    public int NpcStoId { get; set; }
    public BlendId? ArtId { get; set; }
    public int Flag { get; set; }
}

public class MagicSto
{
    public int Id { get; set; }
    public int NpcStoId { get; set; }
    public BlendId? MagicId { get; set; }
    public int Flag { get; set; }
    public int EpwNow { get; set; }
}

public class SkillSto
{
    public int Id { get; set; }
    public int NpcStoId { get; set; }
}

public class DantianSto
{
    public int Id { get; set; }
    public int NpcStoId { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public BlendId? ArtMagicId { get; set; }
}

public class DantianUpSto
{
    public int NpcStoId { get; set; }
    public BlendId? FromUpdate { get; set; }
    public BlendId? BeUpdate { get; set; }
    public int UpMultiplier { get; set; }
    public int DrawStateId { get; set; }
}

/// <summary>
/// NPC 数据，包括玩家 (id=10000) 和所有其他角色/敌人。
/// </summary>
public class NpcSto
{
    public int Id { get; set; }
    public int NpcId { get; set; }
    public int PlayerType { get; set; }
    public DicAttribWrapper? DicAttrib { get; set; }
    public int Flag { get; set; }
    public string? Name { get; set; }
    public int Favor { get; set; }
    public int Money { get; set; }
    public int Species { get; set; }
    public int AttribId { get; set; }
    public string? Introduce { get; set; }
    public int Sex { get; set; }
    public int LvId { get; set; }
    public int Fly { get; set; }
    public int SectId { get; set; }
    public int DeptId { get; set; }
    public int PostId { get; set; }
}

public class DicAttribWrapper
{
    public Dictionary<string, JsonNode>? Dic { get; set; }
}

public class Pos
{
    public int X { get; set; }
    public int Y { get; set; }
}

public class BlendId
{
    public int BlendEnum { get; set; }
    public int SedId { get; set; }
}

/// <summary>
/// 物品/背包存储条目。
/// </summary>
public class PackSto
{
    public int Id { get; set; }
    public BlendId? ItemId { get; set; }
    public int NpcStoId { get; set; }
    public int Flag { get; set; }
    public int Seq { get; set; }
    public long GetTime { get; set; }
    public bool IsNew { get; set; }
    public int UseCount { get; set; }
    public int HaveCount { get; set; }
    public int ShopCount { get; set; }
    public bool IsLock { get; set; }
    public bool IsWaitSale { get; set; }
    public bool IsBattleTemporary { get; set; }
}
