using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ZaohuaEditor.Core.Json;
using ZaohuaEditor.Core.Models;

namespace ZaohuaEditor.Core.Services;

/// <summary>
/// Service for reading and writing .sav save files (gzip-compressed JSON).
/// Uses original JSON merge strategy to preserve unknown game fields.
/// </summary>
public class SaveFileService
{
    private readonly ILogger<SaveFileService> _logger;

    public SaveFileService() : this(NullLogger<SaveFileService>.Instance) { }
    public SaveFileService(ILogger<SaveFileService> logger) => _logger = logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        WriteIndented = false,
        Converters = { new SafeIntConverter() }
    };

    public string? CurrentSavePath { get; private set; }
    public SaveData? CurrentSave { get; set; }

    private byte[]? _originalJsonBytes;
    private JsonObject? _originalJson;          // parsed original, preserved for precise patching
    private bool _packsModified;                 // set when inventory edits are applied
    private bool _npcsModified;                  // set when character edits are applied

    /// <summary>Fired when a save is loaded or reloaded.</summary>
    public event Action? SaveDataChanged;

    /// <summary>Mark that inventory items have been modified and need saving.</summary>
    public void MarkPacksModified() => _packsModified = true;
    /// <summary>Mark that NPC/character attributes have been modified and need saving.</summary>
    public void MarkNpcsModified() => _npcsModified = true;

    /// <summary>
    /// Load a .sav file: decompress gzip → parse JSON.
    /// </summary>
    public SaveData Load(string filePath)
    {
        _logger.LogInformation("Loading save file: {FilePath}", filePath);

        try
        {
            var compressed = File.ReadAllBytes(filePath);
            using var ms = new MemoryStream(compressed);
            using var gzip = new GZipStream(ms, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            var jsonBytes = output.ToArray();
            var json = Encoding.UTF8.GetString(jsonBytes);

            // Store original JSON for precise patching on save
            _originalJsonBytes = jsonBytes;
            _originalJson = JsonNode.Parse(jsonBytes) as JsonObject;
            _packsModified = false;
            _npcsModified = false;

            var data = JsonSerializer.Deserialize<SaveData>(json, JsonOptions)
                ?? throw new InvalidOperationException("Failed to deserialize save file.");

            // Normalize dicAttrib keys to lowercase (game stores both "hp" and "Hp")
            FixupDuplicateKeys(data);

            CurrentSavePath = filePath;
            CurrentSave = data;

            SaveDataChanged?.Invoke();

            var version = data.FileSto?.Version ?? "unknown";
            _logger.LogInformation("Save loaded successfully: {FilePath} (version: {Version})", filePath, version);
            return data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load save file: {FilePath}", filePath);
            throw;
        }
    }

    /// <summary>
    /// <summary>
    /// Save: patch specific fields in the original JSON tree, preserving unknown fields.
    /// Only dicAttrib.dic (per NPC) and packStoList are replaced; everything else is untouched.
    /// </summary>
    public void Save(string? filePath = null)
    {
        var targetPath = filePath ?? CurrentSavePath
            ?? throw new InvalidOperationException("No save path specified.");

        if (CurrentSave == null)
            throw new InvalidOperationException("No save data loaded.");

        if (_originalJson == null || _originalJsonBytes == null)
        {
            SaveDirect(targetPath);
            return;
        }

        _logger.LogInformation("Saving: {FilePath} (npcMod={NpcMod}, packMod={PackMod})", targetPath, _npcsModified, _packsModified);

        try
        {
            BackupBeforeSave(targetPath);

            // Clone original to avoid mutating it for future saves
            var root = JsonNode.Parse(_originalJsonBytes)!;

            // Only patch NPC-related data if character edits were applied
            if (_npcsModified)
            {
                if (CurrentSave.NpcStoList != null)
                    foreach (var npc in CurrentSave.NpcStoList)
                        ExpandForSave(npc.DicAttrib?.Dic);

                if (root["npcStoList"] is JsonArray origNpcs)
                {
                    foreach (var modelNpc in CurrentSave.NpcStoList)
                    {
                        foreach (var origNpc in origNpcs)
                        {
                            if (origNpc?["id"]?.GetValue<int>() != modelNpc.Id) continue;

                            // Patch dicAttrib.dic
                            if (modelNpc.DicAttrib?.Dic != null &&
                                origNpc["dicAttrib"]?["dic"] is JsonObject dicObj)
                            {
                                foreach (var kvp in modelNpc.DicAttrib.Dic)
                                {
                                    if (kvp.Value != null)
                                        dicObj[kvp.Key] = kvp.Value.DeepClone();
                                }
                            }

                            // Patch top-level NPC fields (money, lvId)
                            origNpc["money"] = modelNpc.Money;
                            origNpc["lvId"] = modelNpc.LvId;
                            break;
                        }
                    }
                }

                // Patch playerSto fields
                if (CurrentSave.PlayerSto != null && root["playerSto"] is JsonObject playerObj)
                {
                    playerObj["age"] = CurrentSave.PlayerSto.Age;
                    playerObj["treeMoney"] = CurrentSave.PlayerSto.TreeMoney;
                    playerObj["exp"] = CurrentSave.PlayerSto.Exp;
                    playerObj["expRatio"] = CurrentSave.PlayerSto.ExpRatio;
                    playerObj["battleSpeed"] = CurrentSave.PlayerSto.BattleSpeed;
                    playerObj["speedFactor"] = CurrentSave.PlayerSto.SpeedFactor;
                    playerObj["fly"] = CurrentSave.PlayerSto.Fly;
                    playerObj["exploreLv"] = CurrentSave.PlayerSto.ExploreLv;
                }
            }

            // Only replace packStoList if inventory edits were applied
            if (_packsModified && CurrentSave.PackStoList != null)
            {
                root["packStoList"] = JsonNode.Parse(JsonSerializer.Serialize(CurrentSave.PackStoList, JsonOptions));
            }

            var json = root.ToJsonString(JsonOptions);
            var jsonBytes = Encoding.UTF8.GetBytes(json);
            using var output = new FileStream(targetPath, FileMode.Create);
            using var gzip = new GZipStream(output, CompressionLevel.Optimal);
            gzip.Write(jsonBytes, 0, jsonBytes.Length);

            _logger.LogInformation("Save complete ({Size} bytes)", jsonBytes.Length);

            // Refresh original for next save
            _originalJsonBytes = jsonBytes;
            _originalJson = (JsonObject?)root;
            _packsModified = false;
            _npcsModified = false;

            SaveDataChanged?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save file: {FilePath}", targetPath);
            throw;
        }
    }

    private void SaveDirect(string targetPath)
    {
        _logger.LogInformation("Saving to: {FilePath} (direct mode)", targetPath);
        BackupBeforeSave(targetPath);
        if (CurrentSave!.NpcStoList != null)
        {
            foreach (var npc in CurrentSave.NpcStoList)
                ExpandForSave(npc.DicAttrib?.Dic);
        }
        var json = JsonSerializer.Serialize(CurrentSave, JsonOptions);
        using var output = new FileStream(targetPath, FileMode.Create);
        using var gzip = new GZipStream(output, CompressionLevel.Optimal);
        var jsonBytes = Encoding.UTF8.GetBytes(json);
        gzip.Write(jsonBytes, 0, jsonBytes.Length);
        _logger.LogInformation("Save completed (direct): {FilePath}", targetPath);
    }

    /// <summary>
    /// Find available save files in the default save directory.
    /// </summary>
    public List<string> FindSaveFiles(string? baseDir = null)
    {
        var dir = baseDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "Low",
            "XiaMenLeiYun", "Zaohua", "Save", "01");

        if (!Directory.Exists(dir))
            return [];

        return Directory.GetFiles(dir, "*.sav")
            .OrderByDescending(f => File.GetLastWriteTime(f))
            .ToList();
    }

    // ---- Backup ----

    private static void BackupBeforeSave(string savePath)
    {
        if (!File.Exists(savePath)) return;

        var backupDir = Path.Combine(Path.GetDirectoryName(savePath)!, "Backup");
        Directory.CreateDirectory(backupDir);

        // Check if latest backup has identical content — skip if unchanged
        var baseName = Path.GetFileNameWithoutExtension(savePath);
        var latestBackup = Directory.GetFiles(backupDir, $"{baseName}_*.sav")
            .OrderByDescending(f => f)
            .FirstOrDefault();

        if (latestBackup != null)
        {
            var currentHash = ComputeFileHash(savePath);
            var backupHash = ComputeFileHash(latestBackup);
            if (currentHash == backupHash)
                return; // skip: content unchanged from last backup
        }

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var backupPath = Path.Combine(backupDir, $"{baseName}_{timestamp}.sav");
        File.Copy(savePath, backupPath, overwrite: true);
    }

    private static string ComputeFileHash(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexStringLower(hash);
    }

    public static List<BackupInfo> GetBackups(string savePath)
    {
        var backupDir = Path.Combine(Path.GetDirectoryName(savePath)!, "Backup");
        if (!Directory.Exists(backupDir)) return [];

        var baseName = Path.GetFileNameWithoutExtension(savePath);
        return Directory.GetFiles(backupDir, $"{baseName}_*.sav")
            .Select(f => new BackupInfo(
                FilePath: f,
                FileName: Path.GetFileName(f),
                BackupTime: File.GetLastWriteTime(f)))
            .OrderByDescending(b => b.BackupTime)
            .ToList();
    }

    public static void RestoreBackup(string backupPath, string targetPath)
    {
        if (!File.Exists(backupPath))
            throw new FileNotFoundException("Backup file not found.", backupPath);
        File.Copy(backupPath, targetPath, overwrite: true);
    }

    // ---- DicAttrib case normalization ----

    private void FixupDuplicateKeys(SaveData data)
    {
        if (data.NpcStoList == null) return;
        foreach (var npc in data.NpcStoList)
            NormalizeDicAttrib(npc.DicAttrib?.Dic);
    }

    public static void NormalizeDicAttrib(Dictionary<string, JsonNode>? dic)
    {
        if (dic == null) return;

        var toAdd = new Dictionary<string, JsonNode>();
        var toRemove = new List<string>();

        foreach (var kvp in dic)
        {
            // Only lowercase the first character, preserving camelCase like "dantianCount"
            var normalized = string.IsNullOrEmpty(kvp.Key) ? kvp.Key :
                char.ToLowerInvariant(kvp.Key[0]) + kvp.Key[1..];
            if (normalized != kvp.Key)
            {
                if (!dic.ContainsKey(normalized) && kvp.Value != null)
                    toAdd[normalized] = kvp.Value.DeepClone();
                toRemove.Add(kvp.Key);
            }
        }

        foreach (var (k, v) in toAdd)
            dic[k] = v;
        foreach (var k in toRemove)
            dic.Remove(k);
    }

    private void ExpandForSave(Dictionary<string, JsonNode>? dic)
    {
        if (dic == null) return;

        var toAdd = new List<KeyValuePair<string, JsonNode>>();
        foreach (var kvp in dic)
        {
            if (string.IsNullOrEmpty(kvp.Key)) continue;
            var pascal = char.ToUpperInvariant(kvp.Key[0]) + kvp.Key[1..];
            if (pascal != kvp.Key && !dic.ContainsKey(pascal) && kvp.Value != null)
                toAdd.Add(new KeyValuePair<string, JsonNode>(pascal, kvp.Value.DeepClone()));
        }

        foreach (var kvp in toAdd)
            dic[kvp.Key] = kvp.Value;

        if (toAdd.Count > 0)
            _logger.LogInformation("Created {Count} PascalCase dicAttrib variants for save compatibility.", toAdd.Count);
    }
}
