using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Domain.Entities.System;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.Services;

public sealed record AppSettingsSnapshot(
    AppThemeMode ThemeMode,
    string CurrencySymbol,
    string CurrencyCode,
    string UserDisplayName,
    bool EnableNotifications,
    bool EnableAutomaticStudyTracking,
    int IdleThresholdMinutes,
    int PomodoroFocusMinutes,
    int PomodoroShortBreakMinutes,
    int PomodoroLongBreakMinutes,
    bool AutoBackupEnabled,
    string BackupDirectory);

public sealed class SettingsService
{
    private readonly ISystemRepository _systemRepo;
    private readonly IUnitOfWork _unitOfWork;

    public SettingsService(ISystemRepository systemRepo, IUnitOfWork unitOfWork)
    {
        _systemRepo = systemRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<AppSettingsSnapshot> GetSettingsAsync(string defaultBackupDir, CancellationToken ct = default)
    {
        var all = await _systemRepo.GetAllSettingsAsync(ct);
        var map = all.ToDictionary(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase);

        var themeStr = map.GetValueOrDefault("ThemeMode", nameof(AppThemeMode.Dark));
        var theme = Enum.TryParse<AppThemeMode>(themeStr, out var parsed) ? parsed : AppThemeMode.Dark;

        return new AppSettingsSnapshot(
            theme,
            map.GetValueOrDefault("CurrencySymbol", "৳"),
            map.GetValueOrDefault("CurrencyCode", "BDT"),
            map.GetValueOrDefault("UserDisplayName", "Student"),
            ParseBool(map.GetValueOrDefault("EnableNotifications"), true),
            ParseBool(map.GetValueOrDefault("EnableAutomaticStudyTracking"), false),
            ParseInt(map.GetValueOrDefault("IdleThresholdMinutes"), 3),
            ParseInt(map.GetValueOrDefault("PomodoroFocusMinutes"), 25),
            ParseInt(map.GetValueOrDefault("PomodoroShortBreakMinutes"), 5),
            ParseInt(map.GetValueOrDefault("PomodoroLongBreakMinutes"), 15),
            ParseBool(map.GetValueOrDefault("AutoBackupEnabled"), true),
            map.GetValueOrDefault("BackupDirectory", defaultBackupDir));
    }

    public async Task SaveSettingsAsync(AppSettingsSnapshot snapshot, CancellationToken ct = default)
    {
        await _systemRepo.UpsertSettingAsync("ThemeMode", snapshot.ThemeMode.ToString(), "Appearance", "Application theme", ct);
        await _systemRepo.UpsertSettingAsync("CurrencySymbol", snapshot.CurrencySymbol, "Finance", "Display currency symbol", ct);
        await _systemRepo.UpsertSettingAsync("CurrencyCode", snapshot.CurrencyCode, "Finance", "ISO currency code", ct);
        await _systemRepo.UpsertSettingAsync("UserDisplayName", snapshot.UserDisplayName, "Profile", "User display name", ct);
        await _systemRepo.UpsertSettingAsync("EnableNotifications", snapshot.EnableNotifications.ToString(), "Notifications", "Enable deadline and goal alerts", ct);
        await _systemRepo.UpsertSettingAsync("EnableAutomaticStudyTracking", snapshot.EnableAutomaticStudyTracking.ToString(), "StudyObserver", "Opt-in automatic activity tracking", ct);
        await _systemRepo.UpsertSettingAsync("IdleThresholdMinutes", Math.Clamp(snapshot.IdleThresholdMinutes, 1, 30).ToString(), "StudyObserver", "Idle detection threshold in minutes", ct);
        await _systemRepo.UpsertSettingAsync("PomodoroFocusMinutes", Math.Clamp(snapshot.PomodoroFocusMinutes, 5, 120).ToString(), "StudyObserver", "Pomodoro focus minutes", ct);
        await _systemRepo.UpsertSettingAsync("PomodoroShortBreakMinutes", Math.Clamp(snapshot.PomodoroShortBreakMinutes, 1, 30).ToString(), "StudyObserver", "Pomodoro short break minutes", ct);
        await _systemRepo.UpsertSettingAsync("PomodoroLongBreakMinutes", Math.Clamp(snapshot.PomodoroLongBreakMinutes, 5, 60).ToString(), "StudyObserver", "Pomodoro long break minutes", ct);
        await _systemRepo.UpsertSettingAsync("AutoBackupEnabled", snapshot.AutoBackupEnabled.ToString(), "Backup", "Enable automatic periodic backup", ct);
        await _systemRepo.UpsertSettingAsync("BackupDirectory", snapshot.BackupDirectory, "Backup", "Backup storage path", ct);

        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<NotificationLog>> GetNotificationsAsync(int limit = 50, CancellationToken ct = default) =>
        await _systemRepo.GetNotificationsAsync(limit, unreadOnly: false, ct);

    public async Task MarkNotificationReadAsync(Guid id, CancellationToken ct = default)
    {
        var notif = await _systemRepo.GetNotificationByIdAsync(id, ct);
        if (notif is not null)
        {
            notif.IsRead = true;
            notif.Touch();
            await _unitOfWork.SaveChangesAsync(ct);
        }
    }

    private static bool ParseBool(string? value, bool fallback) =>
        bool.TryParse(value, out var b) ? b : fallback;

    private static int ParseInt(string? value, int fallback) =>
        int.TryParse(value, out var n) ? n : fallback;
}
