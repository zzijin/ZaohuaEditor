using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using ZaohuaEditor.Core.Json;
using ZaohuaEditor.Core.Models;
using ZaohuaEditor.Core.Services;

using var loggerFactory = LoggerFactory.Create(builder =>
{
    builder.AddConsole();
    builder.SetMinimumLevel(LogLevel.Information);
});

var saveFileLogger = loggerFactory.CreateLogger<SaveFileService>();
var itemDbLogger = loggerFactory.CreateLogger<ItemDatabase>();

var service = new SaveFileService(saveFileLogger);

if (args.Length == 0)
{
    Console.WriteLine("造化 Save Editor CLI");
    Console.WriteLine("Usage:");
    Console.WriteLine("  ZaohuaEditor.CLI <save_file>                  Load and display save info");
    Console.WriteLine("  ZaohuaEditor.CLI <save_file> --export-json    Export save as JSON");
    Console.WriteLine("  ZaohuaEditor.CLI <save_file> --import-json <json_file>  Import JSON as save");
    Console.WriteLine("  ZaohuaEditor.CLI --list                        List all save files");
    return;
}

if (args[0] == "--list")
{
    var files = service.FindSaveFiles();
    Console.WriteLine($"Found {files.Count} save files:");
    saveFileLogger.LogInformation("Listed {FileCount} save files.", files.Count);
    foreach (var f in files)
    {
        var info = new FileInfo(f);
        Console.WriteLine($"  {info.Name}  ({info.Length} bytes)  {info.LastWriteTime}");
    }
    return;
}

var savePath = args[0];
if (!File.Exists(savePath))
{
    Console.WriteLine($"File not found: {savePath}");
    saveFileLogger.LogError("Save file not found: {SavePath}", savePath);
    return;
}

try
{
    var data = service.Load(savePath);
    saveFileLogger.LogInformation("Save loaded: {SavePath}", savePath);

    // Load item database
    ItemDatabase? itemDb = null;
    try
    {
        itemDb = ItemDatabase.LoadEmbedded(itemDbLogger);
        itemDbLogger.LogInformation("Item database loaded successfully.");
    }
    catch (Exception ex)
    {
        itemDbLogger.LogError(ex, "Failed to load item database; item names will not be available.");
    }

    Console.WriteLine($"Loaded: {savePath}");

    if (args.Length >= 2 && args[1] == "--export-json")
    {
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        var outPath = Path.ChangeExtension(savePath, ".json");
        File.WriteAllText(outPath, json);
        Console.WriteLine($"Exported JSON to: {outPath}");
        saveFileLogger.LogInformation("Exported JSON to: {OutPath}", outPath);
        return;
    }

    if (args.Length >= 3 && args[1] == "--import-json")
    {
        var jsonPath = args[2];
        if (!File.Exists(jsonPath))
        {
            Console.WriteLine($"JSON file not found: {jsonPath}");
            saveFileLogger.LogError("Import JSON file not found: {JsonPath}", jsonPath);
            return;
        }

        var json = File.ReadAllText(jsonPath);
        var newData = JsonSerializer.Deserialize<SaveData>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
            Converters = { new SafeIntConverter(), new SafeFloatConverter() }
        });
        if (newData == null)
        {
            Console.WriteLine("Failed to parse JSON");
            saveFileLogger.LogError("Failed to parse JSON from: {JsonPath}", jsonPath);
            return;
        }

        // Normalize dicAttrib keys (same as FixupDuplicateKeys does on normal load)
        if (newData.NpcStoList != null)
            foreach (var n in newData.NpcStoList)
                SaveFileService.NormalizeDicAttrib(n.DicAttrib?.Dic);

        service.CurrentSave = newData;
        service.MarkNpcsModified();
        service.MarkPacksModified();
        service.Save(savePath);
        Console.WriteLine($"Imported JSON and saved to: {savePath}");
        saveFileLogger.LogInformation("Imported JSON from {JsonPath} and saved to: {SavePath}", jsonPath, savePath);
        return;
    }

    // Display save info
    Console.WriteLine();
    Console.WriteLine($"  Version:    {data.FileSto?.Version}");
    Console.WriteLine($"  Character:  {data.PlayerSto?.Surname}{data.PlayerSto?.Name}");
    Console.WriteLine($"  Time:       Year {data.FileSto?.Year}, Month {data.FileSto?.Month}, Day {data.FileSto?.Day}");
    Console.WriteLine($"  Difficulty: {data.FileSto?.DifficultySto?.AllDifficulty}");
    Console.WriteLine($"  Age:        {data.PlayerSto?.Age}");
    Console.WriteLine($"  Exp:        {data.PlayerSto?.Exp}");
    Console.WriteLine($"  HP:         {data.PlayerSto?.HpNow}");
    Console.WriteLine($"  TreeMoney:  {data.PlayerSto?.TreeMoney}");

    var npc = data.GetPlayerNpc();
    if (npc?.DicAttrib?.Dic != null)
    {
        var d = npc.DicAttrib.Dic;
        Console.WriteLine();
        Console.WriteLine("  Combat Attributes:");
        PrintStat(d, "year", "寿元");
        PrintStat(d, "hp", "气血");
        PrintStat(d, "mp", "灵力");
        PrintStat(d, "action", "精力");
        PrintStat(d, "mind", "神魂");
        PrintStat(d, "advance", "速度");
        PrintStat(d, "sorAtt", "术攻");
        PrintStat(d, "sorDef", "术防");
        PrintStat(d, "phyAtt", "物攻");
        PrintStat(d, "phyDef", "物防");
        PrintStat(d, "armor", "护甲");
        PrintStat(d, "shield", "护罩");
        PrintStat(d, "fate", "气运");
        PrintStat(d, "justice", "威望");
    }

    var items = data.GetPlayerItems();
    Console.WriteLine();
    Console.WriteLine($"  Inventory ({items.Count} items):");
    foreach (var item in items.OrderBy(i => i.Flag).ThenBy(i => i.Id))
    {
        var slotName = item.Flag switch
        {
            0 => "背包", 1 => "道具1", 2 => "道具2", 19 => "法宝",
            101 => "头盔", 102 => "衣服", 103 => "鞋子",
            104 => "饰品", 105 => "饰品", 106 => "饰品",
            202 => "丹炉", _ => $"槽{item.Flag}"
        };
        var name = itemDb?.GetName(item.ItemId?.SedId ?? 0) ?? $"道具#{item.ItemId?.SedId}";
        Console.WriteLine($"    [{slotName}] {name} (sedId={item.ItemId?.SedId}) x{item.HaveCount} (id={item.Id})");
    }

    saveFileLogger.LogInformation("Displayed save info for: {SavePath}", savePath);
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
    saveFileLogger.LogError(ex, "Unexpected error processing: {SavePath}", savePath);
}

static void PrintStat(Dictionary<string, JsonNode> d, string key, string label)
{
    var val = 0.0;
    if (d.TryGetValue(key, out var n) && n != null)
    {
        if (n.GetValueKind() == System.Text.Json.JsonValueKind.String)
            val = double.TryParse(n.GetValue<string>(), out var p) ? p : 0;
        else
            val = n.GetValue<double>();
    }
    Console.WriteLine($"    {label,-6}: {val}");
}
