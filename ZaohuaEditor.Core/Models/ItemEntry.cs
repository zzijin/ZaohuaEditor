namespace ZaohuaEditor.Core.Models;

/// <summary>
/// Represents one item definition from the TbItemCfg database.
/// </summary>
public record ItemEntry(int SedId, string Name, int TypeId, int GradeId, int Price, int MaxCount,
    string Des = "", string EffDes = "")
{
    /// <summary>
    /// Chinese grade name (e.g. "黄阶下品", "下品法器").
    /// </summary>
    public string GradeName => GradeLookup.GetName(GradeId);
}
