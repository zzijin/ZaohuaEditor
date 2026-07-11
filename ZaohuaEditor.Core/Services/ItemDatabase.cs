using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ZaohuaEditor.Core.Models;

namespace ZaohuaEditor.Core.Services;

/// <summary>
/// In-memory item database loaded from the embedded CSV resource.
/// Provides name lookup by sedId and search by name/sedId.
/// </summary>
public class ItemDatabase
{
    private readonly Dictionary<int, ItemEntry> _items;
    private readonly ILogger<ItemDatabase> _logger;

    /// <summary>
    /// Parameterless constructor using NullLogger.
    /// </summary>
    public ItemDatabase() : this(NullLogger<ItemDatabase>.Instance)
    {
    }

    /// <summary>
    /// DI-friendly constructor. Loads data from the embedded CSV resource.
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
    /// Load the item database from the embedded CSV resource in the Core assembly.
    /// </summary>
    public static ItemDatabase LoadEmbedded(ILogger<ItemDatabase>? logger = null)
    {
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
    /// Load the item database from a CSV stream. UTF-8 with optional BOM.
    /// Expected columns: sedId, name, typeId, gradeId, price, maxCount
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

                items[sedId] = new ItemEntry(sedId, name, typeId, gradeId, price, maxCount, des, effDes);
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
    /// Get the full item entry by sedId, or null if not found.
    /// </summary>
    public ItemEntry? GetItem(int sedId) =>
        _items.TryGetValue(sedId, out var entry) ? entry : null;

    /// <summary>
    /// Get the Chinese name for an item by sedId.
    /// Returns "道具#{sedId}" when not found.
    /// </summary>
    public string GetName(int sedId) =>
        _items.TryGetValue(sedId, out var entry) ? entry.Name : $"道具#{sedId}";

    /// <summary>
    /// Search items by name substring (case-insensitive) or exact sedId match.
    /// Returns empty if query is null or whitespace.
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
    /// All items in the database.
    /// </summary>
    public IEnumerable<ItemEntry> AllItems => _items.Values;
}
