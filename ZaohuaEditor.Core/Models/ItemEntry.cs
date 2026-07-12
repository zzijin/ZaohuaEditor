namespace ZaohuaEditor.Core.Models;

/// <summary>
/// 表示来自 TbItemCfg 数据库的道具定义。
/// </summary>
public record ItemEntry(int SedId, string Name, int TypeId, int GradeId, int Price, int MaxCount,
    string Des = "", string EffDes = "", string Attribute = "无", int BlendEnum = 0)
{
    /// <summary>
    /// 中文品阶名称（例如 "黄阶下品"、"下品法器"）。
    /// </summary>
    public string GradeName => GradeLookup.GetName(GradeId);

    /// <summary>
    /// 道具类别名称（例如 "法宝-飞剑"、"防具-头饰"）。
    /// 由 ItemDatabase 在加载时从 type_category.csv 设置。
    /// </summary>
    public static Func<int, string>? CategoryLookup { get; set; }
    public string CategoryName => CategoryLookup?.Invoke(TypeId) ?? "";
}
