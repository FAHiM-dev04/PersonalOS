using Microsoft.Extensions.Logging.Abstractions;
using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Enums;
using PersonalOS.Infrastructure.Services;

namespace PersonalOS.Tests;

public sealed class DatabaseBackupAndReportTests
{
    [Fact]
    public async Task SqliteBackupAndRestore_PreservesDataAndValidatesCorruptedFiles()
    {
        await using var holder = new AsyncDisposableHarness();
        var h = holder.Harness;
        await h.InitializeAsync();

        var backupDir = Path.Combine(h.TempDirectory, "Backups");
        var backupSvc = new SqliteBackupService(NullLogger<SqliteBackupService>.Instance, h.DatabasePath, backupDir);

        // Insert a real semester
        await h.AcademicService.SaveSemesterAsync(new SaveSemesterRequest(
            null, "Spring 2026", "S26", new DateOnly(2026, 1, 10), new DateOnly(2026, 5, 20), true, false, null));

        var backupInfo = await backupSvc.CreateBackupAsync();
        Assert.True(File.Exists(backupInfo.FullPath));

        var validation = await backupSvc.ValidateBackupAsync(backupInfo.FullPath);
        Assert.True(validation.IsValid);

        // Mutate DB after backup
        await h.AcademicService.SaveSemesterAsync(new SaveSemesterRequest(
            null, "Summer 2026", "U26", new DateOnly(2026, 6, 1), new DateOnly(2026, 8, 30), false, false, null));
        Assert.Equal(2, (await h.AcademicService.GetSemestersAsync()).Count);

        // Restore back to Spring 2026 snapshot
        await backupSvc.RestoreFromBackupAsync(backupInfo.FullPath);
        h.Db.ChangeTracker.Clear();
        var restoredSemesters = await h.AcademicService.GetSemestersAsync();
        Assert.Single(restoredSemesters);
        Assert.Equal("Spring 2026", restoredSemesters[0].Name);

        // Corrupted file fails validation
        var badFile = Path.Combine(h.TempDirectory, "corrupt.db");
        await File.WriteAllTextAsync(badFile, new string('X', 8192));
        var badValidation = await backupSvc.ValidateBackupAsync(badFile);
        Assert.False(badValidation.IsValid);
    }

    [Fact]
    public async Task ReportExports_GenerateValidPdfAndExcelFiles()
    {
        await using var holder = new AsyncDisposableHarness();
        var h = holder.Harness;
        await h.InitializeAsync();

        var cat = (await h.FinanceService.GetCategoriesAsync(TransactionType.Expense)).First();
        await h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
            null, TransactionType.Expense, 850m, cat.Id,
            new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Local),
            PaymentMethod.Cash, "Lab Manual", null, null, null));

        var exporter = new ReportExportService(h.FinanceService, h.AcademicService, h.StudyService);

        var pdfPath = Path.Combine(h.TempDirectory, "report.pdf");
        var xlsxPath = Path.Combine(h.TempDirectory, "report.xlsx");
        var acadPath = Path.Combine(h.TempDirectory, "academic.pdf");

        await exporter.ExportFinancialReportPdfAsync(2026, 12, pdfPath);
        await exporter.ExportFinancialReportExcelAsync(2026, 12, xlsxPath);
        await exporter.ExportAcademicStudyReportPdfAsync(acadPath);

        Assert.True(new FileInfo(pdfPath).Length > 1000);
        Assert.True(new FileInfo(xlsxPath).Length > 1000);
        Assert.True(new FileInfo(acadPath).Length > 1000);
    }
}
