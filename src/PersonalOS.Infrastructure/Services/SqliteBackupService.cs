using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Infrastructure.Persistence;

namespace PersonalOS.Infrastructure.Services;

public sealed class SqliteBackupService : IBackupService
{
    private readonly string _databaseFilePath;
    private readonly ILogger<SqliteBackupService> _logger;

    public SqliteBackupService(ILogger<SqliteBackupService> logger, string? databaseFilePath = null, string? defaultBackupDir = null)
    {
        _logger = logger;
        _databaseFilePath = databaseFilePath ?? AppDataPaths.DatabaseFilePath;
        DefaultBackupDirectory = defaultBackupDir ?? AppDataPaths.BackupsDirectory;
    }

    public string DefaultBackupDirectory { get; }

    public async Task<BackupFileInfo> CreateBackupAsync(string? destinationDirectory = null, CancellationToken ct = default)
    {
        var targetDir = string.IsNullOrWhiteSpace(destinationDirectory) ? DefaultBackupDirectory : destinationDirectory;
        Directory.CreateDirectory(targetDir);

        var fileName = $"PersonalOS_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.db";
        var destPath = Path.Combine(targetDir, fileName);

        await using var source = new SqliteConnection($"Data Source={_databaseFilePath};Mode=ReadOnly");
        await source.OpenAsync(ct);

        await using var destination = new SqliteConnection($"Data Source={destPath}");
        await destination.OpenAsync(ct);

        // SQLite native online backup API guarantees transactional consistency even during WAL writes
        source.BackupDatabase(destination);

        await destination.CloseAsync();
        await source.CloseAsync();
        SqliteConnection.ClearAllPools();

        var info = new FileInfo(destPath);
        _logger.LogInformation("Created database backup at {BackupPath} ({SizeBytes} bytes)", destPath, info.Length);
        return new BackupFileInfo(fileName, destPath, info.CreationTime, info.Length);
    }

    public async Task<BackupValidationResult> ValidateBackupAsync(string backupFilePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
        {
            return new BackupValidationResult(false, "Backup file does not exist.");
        }

        var fileInfo = new FileInfo(backupFilePath);
        if (fileInfo.Length < 4096)
        {
            return new BackupValidationResult(false, "File is too small to be a valid PersonalOS SQLite backup.");
        }

        try
        {
            await using var conn = new SqliteConnection($"Data Source={backupFilePath};Mode=ReadOnly;Pooling=False");
            await conn.OpenAsync(ct);

            await using var integrityCmd = conn.CreateCommand();
            integrityCmd.CommandText = "PRAGMA integrity_check;";
            var integrity = (await integrityCmd.ExecuteScalarAsync(ct))?.ToString();
            if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
            {
                return new BackupValidationResult(false, $"SQLite integrity check failed: {integrity}");
            }

            await using var tableCmd = conn.CreateCommand();
            tableCmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Semesters','Courses','FinancialTransactions','StudySessions');";
            var tableCount = Convert.ToInt32(await tableCmd.ExecuteScalarAsync(ct));
            if (tableCount < 4)
            {
                return new BackupValidationResult(false, "Backup schema does not match PersonalOS database tables.");
            }

            return new BackupValidationResult(true, "Valid PersonalOS database backup.", fileInfo.LastWriteTimeUtc, fileInfo.Length);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Backup validation failed for {BackupPath}", backupFilePath);
            return new BackupValidationResult(false, $"Backup file could not be read: {ex.Message}");
        }
    }

    public async Task RestoreFromBackupAsync(string backupFilePath, CancellationToken ct = default)
    {
        var validation = await ValidateBackupAsync(backupFilePath, ct);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException($"Backup validation failed: {validation.Message}");
        }

        // Preserve a pre-restore safety backup before replacing the active database
        if (File.Exists(_databaseFilePath))
        {
            var safetyDir = Path.Combine(DefaultBackupDirectory, "PreRestoreSafety");
            await CreateBackupAsync(safetyDir, ct);
        }

        SqliteConnection.ClearAllPools();
        GC.Collect();
        GC.WaitForPendingFinalizers();

        var walPath = _databaseFilePath + "-wal";
        var shmPath = _databaseFilePath + "-shm";
        if (File.Exists(walPath)) File.Delete(walPath);
        if (File.Exists(shmPath)) File.Delete(shmPath);

        await using (var backupConn = new SqliteConnection($"Data Source={backupFilePath};Mode=ReadOnly;Pooling=False"))
        await using (var targetConn = new SqliteConnection($"Data Source={_databaseFilePath};Pooling=False"))
        {
            await backupConn.OpenAsync(ct);
            await targetConn.OpenAsync(ct);
            backupConn.BackupDatabase(targetConn);
        }

        SqliteConnection.ClearAllPools();

        // Ensure restored database runs any newer migrations cleanly
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"Data Source={_databaseFilePath}")
            .Options;
        await using var db = new ApplicationDbContext(options);
        await DatabaseInitializer.InitializeAsync(db, ct);

        _logger.LogInformation("Successfully restored database from {BackupPath}", backupFilePath);
    }

    public Task<IReadOnlyList<BackupFileInfo>> ListBackupsAsync(string? directory = null, CancellationToken ct = default)
    {
        var dir = string.IsNullOrWhiteSpace(directory) ? DefaultBackupDirectory : directory;
        if (!Directory.Exists(dir))
        {
            return Task.FromResult<IReadOnlyList<BackupFileInfo>>([]);
        }

        var files = new DirectoryInfo(dir)
            .GetFiles("*.db")
            .OrderByDescending(f => f.CreationTimeUtc)
            .Select(f => new BackupFileInfo(f.Name, f.FullName, f.CreationTime, f.Length))
            .ToList();

        return Task.FromResult<IReadOnlyList<BackupFileInfo>>(files);
    }
}
