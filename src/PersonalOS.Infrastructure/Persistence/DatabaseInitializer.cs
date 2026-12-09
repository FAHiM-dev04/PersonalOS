using Microsoft.EntityFrameworkCore;
using PersonalOS.Domain.Entities.Finance;
using PersonalOS.Domain.Entities.Study;
using PersonalOS.Domain.Entities.System;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
        await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys=ON;", ct);

        await SeedDefaultCategoriesAsync(db, ct);
        await SeedDefaultSettingsAsync(db, ct);
        await SeedDefaultStudyGoalAsync(db, ct);
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedDefaultCategoriesAsync(ApplicationDbContext db, CancellationToken ct)
    {
        if (await db.TransactionCategories.AnyAsync(ct)) return;

        var defaults = new List<TransactionCategory>
        {
            new() { Name = "Salary", Type = TransactionType.Income, ColorHex = "#92D5C6", IconKey = "BriefcaseOutline", IsSystemDefault = true },
            new() { Name = "Freelancing", Type = TransactionType.Income, ColorHex = "#A8C7FA", IconKey = "Laptop", IsSystemDefault = true },
            new() { Name = "Scholarship", Type = TransactionType.Income, ColorHex = "#E6927E", IconKey = "SchoolOutline", IsSystemDefault = true },
            new() { Name = "Family Support", Type = TransactionType.Income, ColorHex = "#92D5C6", IconKey = "HomeHeart", IsSystemDefault = true },
            new() { Name = "Business", Type = TransactionType.Income, ColorHex = "#F59E0B", IconKey = "StoreOutline", IsSystemDefault = true },
            new() { Name = "Other", Type = TransactionType.Income, ColorHex = "#94A3B8", IconKey = "PlusCircleOutline", IsSystemDefault = true },

            new() { Name = "Education", Type = TransactionType.Expense, ColorHex = "#A8C7FA", IconKey = "BookOpenPageVariantOutline", IsSystemDefault = true },
            new() { Name = "Food", Type = TransactionType.Expense, ColorHex = "#E6927E", IconKey = "SilverwareForkKnife", IsSystemDefault = true },
            new() { Name = "Transport", Type = TransactionType.Expense, ColorHex = "#92D5C6", IconKey = "Bus", IsSystemDefault = true },
            new() { Name = "Internet", Type = TransactionType.Expense, ColorHex = "#A8C7FA", IconKey = "Wifi", IsSystemDefault = true },
            new() { Name = "Shopping", Type = TransactionType.Expense, ColorHex = "#E6927E", IconKey = "ShoppingOutline", IsSystemDefault = true },
            new() { Name = "Entertainment", Type = TransactionType.Expense, ColorHex = "#F59E0B", IconKey = "GamepadVariantOutline", IsSystemDefault = true },
            new() { Name = "Health", Type = TransactionType.Expense, ColorHex = "#92D5C6", IconKey = "HeartPulse", IsSystemDefault = true },
            new() { Name = "Utilities", Type = TransactionType.Expense, ColorHex = "#94A3B8", IconKey = "LightningBoltOutline", IsSystemDefault = true },
            new() { Name = "Subscriptions", Type = TransactionType.Expense, ColorHex = "#A8C7FA", IconKey = "CreditCardRefreshOutline", IsSystemDefault = true },
            new() { Name = "Other", Type = TransactionType.Expense, ColorHex = "#94A3B8", IconKey = "DotsHorizontalCircleOutline", IsSystemDefault = true }
        };

        await db.TransactionCategories.AddRangeAsync(defaults, ct);
    }

    private static async Task SeedDefaultSettingsAsync(ApplicationDbContext db, CancellationToken ct)
    {
        if (await db.ApplicationSettings.AnyAsync(ct)) return;

        var defaults = new List<ApplicationSetting>
        {
            new() { Key = "ThemeMode", Value = nameof(AppThemeMode.Dark), Category = "Appearance", Description = "Application color theme" },
            new() { Key = "CurrencySymbol", Value = "৳", Category = "Finance", Description = "Default currency symbol" },
            new() { Key = "CurrencyCode", Value = "BDT", Category = "Finance", Description = "Default currency ISO code" },
            new() { Key = "UserDisplayName", Value = "Scholar", Category = "Profile", Description = "Display name for greeting" },
            new() { Key = "EnableNotifications", Value = "True", Category = "Notifications", Description = "Enable reminders and deadline alerts" },
            new() { Key = "EnableAutomaticStudyTracking", Value = "False", Category = "StudyObserver", Description = "Opt-in automatic study observer" },
            new() { Key = "IdleThresholdMinutes", Value = "3", Category = "StudyObserver", Description = "Minutes before idle detection triggers" },
            new() { Key = "PomodoroFocusMinutes", Value = "25", Category = "StudyObserver", Description = "Pomodoro focus interval" },
            new() { Key = "PomodoroShortBreakMinutes", Value = "5", Category = "StudyObserver", Description = "Pomodoro short break interval" },
            new() { Key = "PomodoroLongBreakMinutes", Value = "15", Category = "StudyObserver", Description = "Pomodoro long break interval" },
            new() { Key = "AutoBackupEnabled", Value = "True", Category = "Backup", Description = "Create automatic periodic database backups" },
            new() { Key = "BackupDirectory", Value = AppDataPaths.BackupsDirectory, Category = "Backup", Description = "Backup storage directory" }
        };

        await db.ApplicationSettings.AddRangeAsync(defaults, ct);
    }

    private static async Task SeedDefaultStudyGoalAsync(ApplicationDbContext db, CancellationToken ct)
    {
        if (await db.StudyGoals.AnyAsync(ct)) return;

        await db.StudyGoals.AddAsync(new StudyGoal
        {
            Title = "Daily & Weekly Focus Target",
            DailyTargetMinutes = 120,
            WeeklyTargetMinutes = 840,
            IsActive = true
        }, ct);
    }
}
