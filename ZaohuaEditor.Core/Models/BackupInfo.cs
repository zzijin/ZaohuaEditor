namespace ZaohuaEditor.Core.Models;

/// <summary>
/// 备份文件的元数据。
/// </summary>
public record BackupInfo(string FilePath, string FileName, DateTime BackupTime);
