using System.Reflection;
using System.Xml.Linq;
using ZaohuaEditor.Core.Models;

namespace ZaohuaEditor.Core.Services;

/// <summary>
/// 从嵌入的 XML 资源加载游戏配置表（灵根、天赋、轮回商店、成就）。
/// </summary>
public class ConfigLookupService
{
    private readonly Dictionary<int, GemConfig> _gems = [];
    private readonly Dictionary<int, TalentConfig> _talents = [];
    private readonly Dictionary<int, EndRewardConfig> _endRewards = [];
    private readonly Dictionary<int, AchieveConfig> _achieves = [];
    private readonly Dictionary<int, TreeConfig> _trees = [];
    private readonly Dictionary<int, PastureBuildConfig> _pastureBuilds = [];

    public IReadOnlyDictionary<int, GemConfig> Gems => _gems;
    public IReadOnlyDictionary<int, TalentConfig> Talents => _talents;
    public IReadOnlyDictionary<int, EndRewardConfig> EndRewards => _endRewards;
    public IReadOnlyDictionary<int, AchieveConfig> Achieves => _achieves;
    public IReadOnlyDictionary<int, TreeConfig> Trees => _trees;
    public IReadOnlyDictionary<int, PastureBuildConfig> PastureBuilds => _pastureBuilds;

    public ConfigLookupService()
    {
        var assembly = typeof(ConfigLookupService).Assembly;
        _gems = LoadGemCfg(assembly);
        _talents = LoadTalentCfg(assembly);
        _endRewards = LoadEndRewardCfg(assembly);
        _achieves = LoadAchieveCfg(assembly);
        _trees = LoadTreeCfg(assembly);
        _pastureBuilds = LoadPastureBuildCfg(assembly);
        GenerateAttribDescriptions(assembly);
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

    private static readonly Dictionary<string, string> ElementLabels = new() {
        ["gold"]="金",["water"]="水",["wood"]="木",["fire"]="火",["soil"]="土",["ice"]="冰",["wind"]="风",["thunder"]="雷"
    };

    private void GenerateAttribDescriptions(Assembly assembly)
    {
        var attrXml = LoadXml(assembly, "TbAttribCfg.xml");
        if (attrXml == null) return;
        var attribs = new Dictionary<int, string>();
        foreach (var el in attrXml.Descendants("TbAttribCfg"))
        {
            var id = (int?)el.Element("id") ?? 0;
            var parts = new List<string>();
            foreach (var kv in ElementLabels)
            {
                var v = (string?)el.Element(kv.Key);
                if (!string.IsNullOrEmpty(v) && v != "0")
                    parts.Add($"{kv.Value}{v}");
            }
            if (parts.Count > 0) attribs[id] = "初始灵根属性: " + string.Join(" ", parts);
        }
        foreach (var er in _endRewards.Values)
        {
            if (string.IsNullOrEmpty(er.Description) && er.Effect.StartsWith("attribId,"))
            {
                var parts = er.Effect.Split(',');
                if (parts.Length >= 2 && int.TryParse(parts[1], out var aid) && attribs.TryGetValue(aid, out var desc))
                    _endRewards[er.Id] = er with { Description = desc };
            }
        }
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

    private static Dictionary<int, TreeConfig> LoadTreeCfg(Assembly assembly)
    {
        var result = new Dictionary<int, TreeConfig>();
        var local = LoadLocalDict(assembly, "TbTreeCfgLocal.xml");
        var xml = LoadXml(assembly, "TbTreeCfg.xml");
        if (xml == null) return result;
        foreach (var el in xml.Descendants("TbTreeCfg"))
        {
            var id = (int?)el.Element("id") ?? 0;
            var nameKey = (string?)el.Element("name") ?? "";
            var gemId = (int?)el.Element("gemId") ?? 0;
            var groupId = (int?)el.Element("groupId") ?? 0;
            var storeyId = (int?)el.Element("storeyId") ?? 0;
            var index = (int?)el.Element("index") ?? 0;
            var desKey = (string?)el.Element("des") ?? "";
            var eff = (string?)el.Element("eff") ?? "";
            var resetEff = (string?)el.Element("resetEff") ?? "";
            var limitDesKey = (string?)el.Element("limitDes") ?? "";
            local.TryGetValue(nameKey, out var name);
            local.TryGetValue(desKey, out var des);
            local.TryGetValue(limitDesKey, out var limitDes);
            result[id] = new TreeConfig(id, name ?? nameKey, gemId, groupId, storeyId, index,
                des ?? desKey, eff, resetEff, limitDes ?? limitDesKey);
        }
        return result;
    }

    private static Dictionary<int, PastureBuildConfig> LoadPastureBuildCfg(Assembly assembly)
    {
        var result = new Dictionary<int, PastureBuildConfig>();
        var local = LoadLocalDict(assembly, "TbPastureBuildCfgLocal.xml");
        var xml = LoadXml(assembly, "TbPastureBuildCfg.xml");
        if (xml == null) return result;
        foreach (var el in xml.Descendants("TbPastureBuildCfg"))
        {
            var id = (int?)el.Element("id") ?? 0;
            var nameKey = (string?)el.Element("name") ?? "";
            var effDesKey = (string?)el.Element("effDes") ?? "";
            local.TryGetValue(nameKey, out var name);
            local.TryGetValue(effDesKey, out var effDes);
            result[id] = new PastureBuildConfig(id, name ?? nameKey, effDes ?? effDesKey);
        }
        return result;
    }
}
