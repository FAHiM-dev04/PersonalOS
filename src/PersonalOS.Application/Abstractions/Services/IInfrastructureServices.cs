namespace PersonalOS.Application.Abstractions.Services;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
    DateTime LocalNow { get; }
    DateOnly LocalToday { get; }
    DateTime ToLocal(DateTime utcDateTime);
    DateTime ToUtc(DateTime localDateTime);
    (DateTime StartUtc, DateTime EndUtc) GetLocalDayRangeUtc(DateOnly localDate);
    (DateTime StartUtc, DateTime EndUtc) GetLocalMonthRangeUtc(int year, int month);
}

public sealed record BackupValidationResult(bool IsValid, string Message, DateTime? CreatedAtUtc = null, long FileSizeBytes = 0);

public sealed record BackupFileInfo(string FileName, string FullPath, DateTime CreatedAtLocal, long SizeBytes);

public interface IBackupService
{
    string DefaultBackupDirectory { get; }
    Task<BackupFileInfo> CreateBackupAsync(string? destinationDirectory = null, CancellationToken ct = default);
    Task<BackupValidationResult> ValidateBackupAsync(string backupFilePath, CancellationToken ct = default);
    Task RestoreFromBackupAsync(string backupFilePath, CancellationToken ct = default);
    Task<IReadOnlyList<BackupFileInfo>> ListBackupsAsync(string? directory = null, CancellationToken ct = default);
}

public interface IReportExportService
{
    Task<string> ExportFinancialReportPdfAsync(int year, int month, string outputPath, CancellationToken ct = default);
    Task<string> ExportFinancialReportExcelAsync(int year, int month, string outputPath, CancellationToken ct = default);
    Task<string> ExportAcademicStudyReportPdfAsync(string outputPath, CancellationToken ct = default);
}

public sealed record ActivityObservationSnapshot(
    bool IsIdle,
    TimeSpan SystemIdleDuration,
    string? ActiveProcessName);

public interface IActivityObserverService
{
    ActivityObservationSnapshot CaptureSnapshot(TimeSpan idleThreshold);
}

public interface INotificationService
{
    Task EvaluateAndDispatchAsync(CancellationToken ct = default);
    event EventHandler<string>? NotificationRaised;
}

public interface IThemeService
{
    void ApplyTheme(Domain.Enums.AppThemeMode mode);
    Domain.Enums.AppThemeMode CurrentTheme { get; }
}

public interface IFileStorageService
{
    Task<string> CopyAttachmentAsync(string sourceFilePath, string subfolder, CancellationToken ct = default);
    string GetAttachmentsDirectory(string subfolder);
}
