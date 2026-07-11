namespace ZaohuaEditor.Core.Models;

/// <summary>
/// Spirit root (灵根) config.
/// </summary>
public record GemConfig(int Id, string Name, string Des);

/// <summary>
/// Talent (天赋) config.
/// </summary>
public record TalentConfig(int Id, string Name, string Key, string Des);

/// <summary>
/// End reward / reincarnation shop item config.
/// Effect format: "UpdateAttribute,hp,1" or "AddItem,30013" etc.
/// </summary>
public record EndRewardConfig(int Id, string Name, string Description, int Price, string Effect,
    int CreateItemId = 0, int CreateValue = 0);

/// <summary>
/// Achievement config.
/// </summary>
public record AchieveConfig(int Id, string Name, string Des, int Value);
