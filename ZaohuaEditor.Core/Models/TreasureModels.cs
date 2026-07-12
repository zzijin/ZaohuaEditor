using System.Text.Json.Serialization;

namespace ZaohuaEditor.Core.Models;

/// <summary>
/// 科技树节点运行时状态（treeStoList 数组元素）。
/// </summary>
public class TreeSto
{
    public int Id { get; set; }          // gemId (1=混沌珠, 2=神农鼎)
    public int TreeId { get; set; }      // TbTreeCfg.id
    public bool IsNew { get; set; }      // 是否可研究
    public bool IsStudy { get; set; }    // 是否已研究
}

/// <summary>
/// 小世界灵地地块（pasturePlotStoList 数组元素）。
/// </summary>
public class PasturePlotSto
{
    public int Id { get; set; }
    public Pos? Pos { get; set; }
    public int BuildStoId { get; set; }   // 0=空地，>0=关联的 PastureBuildSto.id
}

/// <summary>
/// 小世界已放置的建筑实例（pastureBuildStoList 数组元素）。
/// </summary>
public class PastureBuildSto
{
    public int Id { get; set; }
    public int BuildId { get; set; }      // TbPastureBuildCfg.id
    public Pos? Pos { get; set; }
    public BlendId? ItemId { get; set; }  // 当前种植/养殖的物品
    public int Number { get; set; }
    public float Completion { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int LastUpdateTime { get; set; }
    public bool IsVariation { get; set; }
    public bool IsAutoCollect { get; set; }
    public int GrowTime { get; set; }
    public int UpdateGrowCount { get; set; }
    public int UpdateGrowSpeed { get; set; }
}

/// <summary>
/// 科技树节点配置（来自 TbTreeCfg.xml）。
/// </summary>
public record TreeConfig(int Id, string Name, int GemId, int GroupId, int StoreyId,
    int Index, string Des, string Eff, string ResetEff, string LimitDes);

/// <summary>
/// 小世界建筑配置（来自 TbPastureBuildCfg.xml）。
/// </summary>
public record PastureBuildConfig(int Id, string Name, string EffDes);
