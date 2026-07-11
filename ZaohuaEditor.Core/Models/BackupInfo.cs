namespace ZaohuaEditor.Core.Models;

/// <summary>
/// Metadata for a backup file.
/// </summary>
public record BackupInfo(string FilePath, string FileName, DateTime BackupTime);
