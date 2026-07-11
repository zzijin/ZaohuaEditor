using System.Reflection;
using System.Xml.Linq;
using ZaohuaEditor.Core.Models;

namespace ZaohuaEditor.Core.Services;

/// <summary>
/// Loads game config tables (Gem, Talent, EndReward) from embedded XML resources.
/// </summary>
public class ConfigLookupService
{
    private readonly Dictionary<int, GemConfig> _gems = [];
    private readonly Dictionary<int, TalentConfig> _talents = [];
    private readonly Dictionary<int, EndRewardConfig> _endRewards = [];
    private readonly Dictionary<int, AchieveConfig> _achieves = [];

    public IReadOnlyDictionary<int, GemConfig> Gems => _gems;
    public IReadOnlyDictionary<int, TalentConfig> Talents => _talents;
    public IReadOnlyDictionary<int, EndRewardConfig> EndRewards => _endRewards;
    public IReadOnlyDictionary<int, AchieveConfig> Achieves => _achieves;

    public ConfigLookupService()
    {
        var assembly = typeof(ConfigLookupService).Assembly;
        _gems = LoadGemCfg(assembly);
        _talents = LoadTalentCfg(assembly);
        _endRewards = LoadEndRewardCfg(assembly);
        _achieves = LoadAchieveCfg(assembly);
    }

    private static Dictionary<int, GemConfig> LoadGemCfg(Assembly assembly)
    {
        var result = new Dictionary<int, GemConfig>();
        var local = LoadLocalDict(assembly, "TbGemCfgLocal.xml");
        var xml = LoadXml(assembly, "TbGemCfg.xml");
        if (xml == null) return result;
        foreach (var el in xml.Descendants("TbGemCfg"))
        {
            var id = (int?)el.Element("id") ?? 0;
            var nameKey = (string?)el.Element("name") ?? "";
            var desKey = (string?)el.Element("des") ?? "";
            local.TryGetValue(nameKey, out var name);
            local.TryGetValue(desKey, out var des);
            result[id] = new GemConfig(id, name ?? nameKey, des ?? desKey);
        }
        return result;
    }

    private static Dictionary<int, TalentConfig> LoadTalentCfg(Assembly assembly)
    {
        var result = new Dictionary<int, TalentConfig>();
        var local = LoadLocalDict(assembly, "TbTalentCfgLocal.xml");
        var xml = LoadXml(assembly, "TbTalentCfg.xml");
        if (xml == null) return result;
        foreach (var el in xml.Descendants("TbTalentCfg"))
        {
            var id = (int?)el.Element("id") ?? 0;
            var nameKey = (string?)el.Element("name") ?? "";
            var key = (string?)el.Element("key") ?? "";
            var desKey = (string?)el.Element("des") ?? "";
            local.TryGetValue(nameKey, out var name);
            local.TryGetValue(desKey, out var des);
            result[id] = new TalentConfig(id, name ?? nameKey, key, des ?? desKey);
        }
        return result;
    }

    private static Dictionary<int, EndRewardConfig> LoadEndRewardCfg(Assembly assembly)
    {
        var result = new Dictionary<int, EndRewardConfig>();
        var local = LoadLocalDict(assembly, "TbEndRewardCfgLocal.xml");
        var xml = LoadXml(assembly, "TbEndRewardCfg.xml");
        if (xml == null) return result;
        foreach (var el in xml.Descendants("TbEndRewardCfg"))
        {
            var id = (int?)el.Element("id") ?? 0;
            var nameKey = (string?)el.Element("name") ?? "";
            var descKey = (string?)el.Element("description") ?? "";
            var price = (int?)el.Element("price") ?? 0;
            var effect = (string?)el.Element("effect") ?? "";
            var createItemId = (int?)el.Element("createItemId") ?? 0;
            var createValue = (int?)el.Element("createValue") ?? 0;
            local.TryGetValue(nameKey, out var name);
            local.TryGetValue(descKey, out var desc);
            result[id] = new EndRewardConfig(id, name ?? nameKey, desc ?? descKey, price, effect, createItemId, createValue);
        }
        return result;
    }

    private static Dictionary<int, AchieveConfig> LoadAchieveCfg(Assembly assembly)
    {
        var result = new Dictionary<int, AchieveConfig>();
        var local = LoadLocalDict(assembly, "TbAchieveCfgLocal.xml");
        var xml = LoadXml(assembly, "TbAchieveCfg.xml");
        if (xml == null) return result;
        foreach (var el in xml.Descendants("TbAchieveCfg"))
        {
            var id = (int?)el.Element("id") ?? 0;
            var nameKey = (string?)el.Element("name") ?? "";
            var desKey = (string?)el.Element("des") ?? "";
            var value = (int?)el.Element("value") ?? 0;
            local.TryGetValue(nameKey, out var name);
            local.TryGetValue(desKey, out var des);
            result[id] = new AchieveConfig(id, name ?? nameKey, des ?? desKey, value);
        }
        return result;
    }

    private static Dictionary<string, string> LoadLocalDict(Assembly assembly, string resourceName)
    {
        var result = new Dictionary<string, string>();
        var xml = LoadXml(assembly, resourceName);
        if (xml == null) return result;
        foreach (var el in xml.Descendants("TbLanguageCfg"))
        {
            var id = (string?)el.Element("id") ?? "";
            var chinese = (string?)el.Element("Chinese") ?? "";
            result[id] = chinese;
        }
        return result;
    }

    private static XElement? LoadXml(Assembly assembly, string resourceName)
    {
        var fullName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(resourceName, StringComparison.OrdinalIgnoreCase));
        if (fullName == null) return null;
        using var stream = assembly.GetManifestResourceStream(fullName);
        if (stream == null) return null;
        return XElement.Load(stream);
    }
}
