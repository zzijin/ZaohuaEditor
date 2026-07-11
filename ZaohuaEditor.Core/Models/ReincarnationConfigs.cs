namespace ZaohuaEditor.Core.Models;

/// <summary>
/// 灵根配置。
/// </summary>
public record GemConfig(int Id, string Name, string Des);

/// <summary>
/// 天赋配置。
/// </summary>
public record TalentConfig(int Id, string Name, string Key, string Des);

/// <summary>
/// 轮回商店道具配置。
/// 效果格式："UpdateAttribute,hp,1" 或 "AddItem,30013" 等。
/// </summary>
public record EndRewardConfig(int Id, string Name, string Description, int Price, string Effect,
    int CreateItemId = 0, int CreateValue = 0);

/// <summary>
/// 成就配置。
/// </summary>
public record AchieveConfig(int Id, string Name, string Des, int Value);
