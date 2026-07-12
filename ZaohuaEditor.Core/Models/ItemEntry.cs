namespace ZaohuaEditor.Core.Models;

/// <summary>
/// 表示来自 TbItemCfg 数据库的道具定义。
/// </summary>
public record ItemEntry(int SedId, string Name, int TypeId, int GradeId, int Price, int MaxCount,
    string Des = "", string EffDes = "", string Attribute = "无")
{
    /// <summary>
    /// 中文品阶名称（例如 "黄阶下品"、"下品法器"）。
    /// </summary>
    public string GradeName => GradeLookup.GetName(GradeId);
}
