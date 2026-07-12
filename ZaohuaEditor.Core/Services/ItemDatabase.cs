using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ZaohuaEditor.Core.Models;

namespace ZaohuaEditor.Core.Services;

/// <summary>
/// 从嵌入的 CSV 资源加载的内存道具数据库。
/// 提供按 sedId 查找名称和按名称/sedId 搜索的功能。
/// </summary>
public class ItemDatabase
{
    private readonly Dictionary<int, ItemEntry> _items;
    private readonly ILogger<ItemDatabase> _logger;

    /// <summary>
    /// 使用 NullLogger 的无参构造函数。
    /// </summary>
    public ItemDatabase() : this(NullLogger<ItemDatabase>.Instance)
    {
    }

    /// <summary>
    /// 支持依赖注入的构造函数。从嵌入的 CSV 资源加载数据。
    /// </summary>
    public ItemDatabase(ILogger<ItemDatabase> logger)
    {
        _logger = logger;
        _items = [];

        try
        {
            var loaded = LoadEmbedded(logger);
            _items = loaded._items;
            _logger.LogInformation("Loaded {ItemCount} items from embedded resource.", _items.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load item database from embedded resource.");
            _items = [];
        }
    }

    private ItemDatabase(Dictionary<int, ItemEntry> items, ILogger<ItemDatabase>? logger = null)
    {
        _items = items;
        _logger = logger ?? NullLogger<ItemDatabase>.Instance;
    }

    /// <summary>
    /// 从 Core 程序集中的嵌入 CSV 资源加载道具数据库。
    /// </summary>
    private static Dictionary<int, string>? _categoryMap;

    private static Dictionary<int, string> GetCategoryMap()
    {
        var map = new Dictionary<int, string>();
        try
        {
            var assembly = typeof(ItemDatabase).Assembly;
            var resourceName = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("type_category.csv"));
            if (resourceName == null) return map;
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null) return map;
            using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
            while (!reader.EndOfStream)
            {
                var line = reader.ReadLine();
                if (string.IsNullOrEmpty(line)) continue;
                var parts = line.Split(',', 2);
                if (parts.Length == 2 && int.TryParse(parts[0], out var tid))
                    map[tid] = parts[1];
            }
        }
        catch { }
        return map;
    }

    public static ItemDatabase LoadEmbedded(ILogger<ItemDatabase>? logger = null)
    {
        _categoryMap = GetCategoryMap();
        ItemEntry.CategoryLookup = typeId => (_categoryMap?.TryGetValue(typeId, out var cat) ?? false) ? cat : "";
        var log = logger ?? NullLogger<ItemDatabase>.Instance;
        var assembly = typeof(ItemDatabase).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("items_full.csv", StringComparison.OrdinalIgnoreCase));

        if (resourceName == null)
        {
            var available = string.Join(", ", assembly.GetManifestResourceNames());
            log.LogError("Embedded resource 'items_full.csv' not found. Available resources: {Available}", available);
            throw new InvalidOperationException(
                "Embedded resource 'items_full.csv' not found. " +
                $"Available resources: {available}");
        }

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            log.LogError("Failed to open resource stream for '{ResourceName}'.", resourceName);
            throw new InvalidOperationException($"Failed to open resource stream for '{resourceName}'.");
        }
        return LoadFromCsv(stream, log);
    }

    /// <summary>
    /// 从 CSV 流加载道具数据库。UTF-8 编码，可选 BOM。
    /// 预期列：sedId, name, typeId, gradeId, price, maxCount
    /// </summary>
    public static ItemDatabase LoadFromCsv(Stream csvStream, ILogger<ItemDatabase>? logger = null)
    {
        var log = logger ?? NullLogger<ItemDatabase>.Instance;
        var items = new Dictionary<int, ItemEntry>();
        using var reader = new StreamReader(csvStream, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        // Skip header
        reader.ReadLine();

        int lineNum = 1;
        int skippedLines = 0;
        while (!reader.EndOfStream)
        {
            lineNum++;
            var line = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(line)) continue;

            try
            {
                var parts = line.Split(',');
                if (parts.Length < 2)
                {
                    skippedLines++;
                    log.LogWarning("Skipped CSV line {LineNum}: fewer than 2 columns.", lineNum);
                    continue;
                }

                if (!int.TryParse(parts[0], out var sedId))
                {
                    skippedLines++;
                    log.LogWarning("Skipped CSV line {LineNum}: invalid sedId '{First}'.", lineNum, parts[0]);
                    continue;
                }

                var name = parts[1].Trim();
                int.TryParse(parts.ElementAtOrDefault(2), out var typeId);
                int.TryParse(parts.ElementAtOrDefault(3), out var gradeId);
                int.TryParse(parts.ElementAtOrDefault(4), out var price);
                int.TryParse(parts.ElementAtOrDefault(5), out var maxCount);
                if (maxCount <= 0) maxCount = int.MaxValue; // no explicit limit means unlimited stack
                var des = parts.ElementAtOrDefault(6)?.Trim() ?? "";
                var effDes = parts.ElementAtOrDefault(7)?.Trim() ?? "";
                var attribute = parts.ElementAtOrDefault(8)?.Trim() ?? "无";
                int.TryParse(parts.ElementAtOrDefault(9), out var blendEnum);

                items[sedId] = new ItemEntry(sedId, name, typeId, gradeId, price, maxCount, des, effDes, attribute, blendEnum);
            }
            catch (Exception ex)
            {
                skippedLines++;
                log.LogWarning(ex, "Skipped CSV line {LineNum}: {Message}.", lineNum, ex.Message);
            }
        }

        log.LogInformation("Loaded {ItemCount} items from CSV (skipped {SkippedLines} malformed lines).", items.Count, skippedLines);
        return new ItemDatabase(items, log);
    }

    /// <summary>
    /// 通过 sedId 获取完整的道具条目，如果未找到则返回 null。
    /// </summary>
    public ItemEntry? GetItem(int sedId) =>
        _items.TryGetValue(sedId, out var entry) ? entry : null;

    /// <summary>
    /// 通过 sedId 获取道具的中文名称。
    /// 未找到时返回 "道具#{sedId}"。
    /// </summary>
    public string GetName(int sedId) =>
        _items.TryGetValue(sedId, out var entry) ? entry.Name : $"道具#{sedId}";

    /// <summary>
    /// 按名称子串（不区分大小写）或精确 sedId 匹配搜索道具。
    /// 如果查询为 null 或空白则返回空集合。
    /// </summary>
    public IEnumerable<ItemEntry> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        // Exact sedId match
        if (int.TryParse(query, out var sedId) && _items.ContainsKey(sedId))
            return [_items[sedId]];

        // Name substring search
        return _items.Values
            .Where(e => e.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Take(100); // limit results
    }

    /// <summary>
    /// 数据库中的所有道具。
    /// </summary>
    public IEnumerable<ItemEntry> AllItems => _items.Values;

    /// <summary>根据 typeId 返回类别名称（如 "法宝-飞剑"）。</summary>
    public string GetCategoryName(int typeId) => (_categoryMap?.TryGetValue(typeId, out var cat) ?? false) ? cat : "";
}
