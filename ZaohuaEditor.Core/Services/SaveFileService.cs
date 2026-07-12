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
/// 用于读取和写入 .sav 存档文件（GZip 压缩的 JSON）的服务。
/// 使用原始 JSON 合并策略以保留未知的游戏字段。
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
        Converters = { new SafeIntConverter(), new SafeFloatConverter() }
    };

    public string? CurrentSavePath { get; private set; }
    public SaveData? CurrentSave { get; set; }

    private byte[]? _originalJsonBytes;
    private JsonObject? _originalJson;          // parsed original, preserved for precise patching
    private bool _packsModified;                 // set when inventory edits are applied
    private bool _npcsModified;                  // set when character edits are applied
    private bool _treeModified;                  // set when treasure tree edits are applied
    private bool _pastureModified;               // set when pasture edits are applied

    /// <summary>当存档被加载或重新加载时触发。</summary>
    public event Action? SaveDataChanged;

    /// <summary>标记背包道具已被修改并需要保存。</summary>
    public void MarkPacksModified() => _packsModified = true;
    /// <summary>标记 NPC/角色属性已被修改并需要保存。</summary>
    public void MarkNpcsModified() => _npcsModified = true;
    /// <summary>标记至宝技能树已被修改。</summary>
    public void MarkTreeModified() => _treeModified = true;
    /// <summary>标记小世界/灵地已被修改。</summary>
    public void MarkPastureModified() => _pastureModified = true;

    /// <summary>
    /// 加载 .sav 文件：解压 gzip → 解析 JSON。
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

            // 预处理非标准 JSON 值 (Infinity, -Infinity, NaN)
            var sanitizedJson = json
                .Replace("Infinity", "1e308")
                .Replace("-Infinity", "-1e308")
                .Replace("NaN", "0");
            _originalJsonBytes = Encoding.UTF8.GetBytes(sanitizedJson);
            _originalJson = JsonNode.Parse(sanitizedJson) as JsonObject;
            _packsModified = false;
            _npcsModified = false;

            var data = JsonSerializer.Deserialize<SaveData>(sanitizedJson, JsonOptions)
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
    /// 保存：修补原始 JSON 树中的特定字段，保留未知字段。
    /// 仅替换 dicAttrib.dic（每个 NPC）和 packStoList；其余部分保持不变。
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

        _logger.LogInformation("Saving: {FilePath} (npcMod={NpcMod}, packMod={PackMod}, treeMod={TreeMod}, pastureMod={PastureMod})",
            targetPath, _npcsModified, _packsModified, _treeModified, _pastureModified);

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

            // Patch treeStoList and talentDic if treasure tree edits were applied
            if (_treeModified)
            {
                if (CurrentSave.TreeStoList != null)
                    root["treeStoList"] = JsonNode.Parse(JsonSerializer.Serialize(CurrentSave.TreeStoList, JsonOptions));

                // Patch talentDic inside fileSto
                if (CurrentSave.FileSto?.TalentDic != null && root["fileSto"] is JsonObject fileObj)
                    fileObj["talentDic"] = JsonNode.Parse(JsonSerializer.Serialize(CurrentSave.FileSto.TalentDic, JsonOptions));
            }

            // Patch pasture data if pasture edits were applied
            if (_pastureModified)
            {
                if (CurrentSave.PasturePlotStoList != null)
                    root["pasturePlotStoList"] = ParseSanitized(JsonSerializer.Serialize(CurrentSave.PasturePlotStoList, JsonOptions));
                if (CurrentSave.PastureBuildStoList != null)
                    root["pastureBuildStoList"] = ParseSanitized(JsonSerializer.Serialize(CurrentSave.PastureBuildStoList, JsonOptions));
            }

            // Patch treeMoney and unlockPastureBuildDic (part of playerSto, may be edited standalone)
            if ((_treeModified || _pastureModified) && CurrentSave.PlayerSto != null && root["playerSto"] is JsonObject playerObj2)
            {
                playerObj2["treeMoney"] = CurrentSave.PlayerSto.TreeMoney;
                playerObj2["treeAllMoney"] = CurrentSave.PlayerSto.TreeAllMoney;
                if (_pastureModified)
                    playerObj2["unlockPastureBuildDic"] = JsonNode.Parse(JsonSerializer.Serialize(CurrentSave.PlayerSto.UnlockPastureBuildDic, JsonOptions));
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
            _treeModified = false;
            _pastureModified = false;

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
    /// 在默认存档目录中查找可用的存档文件。
    /// 扫描 Save 下所有匹配 ^\d{2}$ 格式的目录（每个目录代表一个角色槽位），
    /// 收集槽位目录下所有 .sav 文件。
    /// </summary>
    public List<string> FindSaveFiles(string? baseDir = null)
    {
        var saveRoot = baseDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "Low",
            "XiaMenLeiYun", "Zaohua", "Save");

        if (!Directory.Exists(saveRoot))
            return [];

        var files = new List<string>();

        // 扫描所有匹配 ^\d{2}$ 的子目录（角色槽位）
        foreach (var subDir in Directory.GetDirectories(saveRoot))
        {
            var dirName = Path.GetFileName(subDir);
            if (System.Text.RegularExpressions.Regex.IsMatch(dirName, @"^\d{2}$"))
            {
                files.AddRange(Directory.GetFiles(subDir, "*.sav"));
            }
        }

        return files.OrderByDescending(f => File.GetLastWriteTime(f)).ToList();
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

    private static JsonNode ParseSanitized(string json)
    {
        var sanitized = json
            .Replace("Infinity", "1e308")
            .Replace("-Infinity", "-1e308")
            .Replace("NaN", "0");
        return JsonNode.Parse(sanitized)!;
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
