using Microsoft.EntityFrameworkCore;
using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Domain.Entities.Planner;
using PersonalOS.Domain.Entities.Study;
using PersonalOS.Domain.Entities.System;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Infrastructure.Persistence.Repositories;

public sealed class StudyRepository : IStudyRepository
{
    private readonly ApplicationDbContext _db;

    public StudyRepository(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<StudySession>> GetSessionsAsync(DateTime? fromUtc = null, DateTime? toUtc = null, Guid? courseId = null, CancellationToken ct = default)
    {
        var query = _db.StudySessions.AsQueryable();
        if (fromUtc.HasValue) query = query.Where(s => s.StartTimeUtc >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(s => s.StartTimeUtc < toUtc.Value);
        if (courseId.HasValue) query = query.Where(s => s.CourseId == courseId.Value);
        return await query.OrderByDescending(s => s.StartTimeUtc).ToListAsync(ct);
    }

    public async Task<StudySession?> GetSessionByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.StudySessions.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task AddSessionAsync(StudySession session, CancellationToken ct = default) =>
        await _db.StudySessions.AddAsync(session, ct);

    public async Task<IReadOnlyList<StudyGoal>> GetGoalsAsync(bool activeOnly = true, CancellationToken ct = default)
    {
        var query = _db.StudyGoals.AsQueryable();
        if (activeOnly) query = query.Where(g => g.IsActive);
        return await query.OrderBy(g => g.CourseId.HasValue).ThenBy(g => g.Title).ToListAsync(ct);
    }

    public async Task<StudyGoal?> GetGoalByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.StudyGoals.FirstOrDefaultAsync(g => g.Id == id, ct);

    public async Task AddGoalAsync(StudyGoal goal, CancellationToken ct = default) =>
        await _db.StudyGoals.AddAsync(goal, ct);
}

public sealed class PlannerRepository : IPlannerRepository
{
    private readonly ApplicationDbContext _db;

    public PlannerRepository(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<PlannerTask>> GetTasksAsync(DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default)
    {
        var query = _db.PlannerTasks.AsQueryable();
        if (fromDate.HasValue) query = query.Where(t => t.ScheduledDate >= fromDate.Value);
        if (toDate.HasValue) query = query.Where(t => t.ScheduledDate <= toDate.Value);
        return await query.OrderBy(t => t.ScheduledDate).ThenBy(t => t.StartTime).ToListAsync(ct);
    }

    public async Task<PlannerTask?> GetTaskByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.PlannerTasks.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task AddTaskAsync(PlannerTask task, CancellationToken ct = default) =>
        await _db.PlannerTasks.AddAsync(task, ct);

    public async Task<IReadOnlyList<Note>> GetNotesAsync(Guid? courseId = null, string? search = null, CancellationToken ct = default)
    {
        var query = _db.Notes.AsQueryable();
        if (courseId.HasValue) query = query.Where(n => n.CourseId == courseId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(n => n.Title.ToLower().Contains(term) || n.Content.ToLower().Contains(term));
        }

        return await query.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.UpdatedAtUtc).ToListAsync(ct);
    }

    public async Task<Note?> GetNoteByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.Notes.FirstOrDefaultAsync(n => n.Id == id, ct);

    public async Task AddNoteAsync(Note note, CancellationToken ct = default) =>
        await _db.Notes.AddAsync(note, ct);

    public async Task<IReadOnlyList<Habit>> GetHabitsAsync(bool includeArchived = false, CancellationToken ct = default)
    {
        var query = _db.Habits.AsQueryable();
        if (!includeArchived) query = query.Where(h => !h.IsArchived);
        return await query.OrderBy(h => h.Title).ToListAsync(ct);
    }

    public async Task<Habit?> GetHabitByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.Habits.FirstOrDefaultAsync(h => h.Id == id, ct);

    public async Task AddHabitAsync(Habit habit, CancellationToken ct = default) =>
        await _db.Habits.AddAsync(habit, ct);

    public async Task<IReadOnlyList<HabitRecord>> GetHabitRecordsAsync(DateOnly fromDate, DateOnly toDate, CancellationToken ct = default) =>
        await _db.HabitRecords
            .Where(r => r.Date >= fromDate && r.Date <= toDate)
            .ToListAsync(ct);

    public async Task<HabitRecord?> GetHabitRecordAsync(Guid habitId, DateOnly date, CancellationToken ct = default) =>
        await _db.HabitRecords.FirstOrDefaultAsync(r => r.HabitId == habitId && r.Date == date, ct);

    public async Task AddHabitRecordAsync(HabitRecord record, CancellationToken ct = default) =>
        await _db.HabitRecords.AddAsync(record, ct);

    public async Task<IReadOnlyList<Reminder>> GetRemindersAsync(bool includeDismissed = false, CancellationToken ct = default)
    {
        var query = _db.Reminders.AsQueryable();
        if (!includeDismissed) query = query.Where(r => !r.IsDismissed);
        return await query.OrderBy(r => r.RemindAtUtc).ToListAsync(ct);
    }

    public async Task<Reminder?> GetReminderByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.Reminders.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddReminderAsync(Reminder reminder, CancellationToken ct = default) =>
        await _db.Reminders.AddAsync(reminder, ct);
}

public sealed class SystemRepository : ISystemRepository
{
    private readonly ApplicationDbContext _db;

    public SystemRepository(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<ApplicationSetting>> GetAllSettingsAsync(CancellationToken ct = default) =>
        await _db.ApplicationSettings.OrderBy(s => s.Category).ThenBy(s => s.Key).ToListAsync(ct);

    public async Task<ApplicationSetting?> GetSettingAsync(string key, CancellationToken ct = default) =>
        await _db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == key, ct);

    public async Task UpsertSettingAsync(string key, string value, string category, string? description = null, CancellationToken ct = default)
    {
        var existing = await _db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null)
        {
            await _db.ApplicationSettings.AddAsync(new ApplicationSetting
            {
                Key = key,
                Value = value,
                Category = category,
                Description = description
            }, ct);
        }
        else
        {
            existing.Value = value;
            existing.Category = category;
            if (description is not null) existing.Description = description;
            existing.Touch();
        }
    }

    public async Task<IReadOnlyList<NotificationLog>> GetNotificationsAsync(int limit = 50, bool unreadOnly = false, CancellationToken ct = default)
    {
        var query = _db.NotificationLogs.AsQueryable();
        if (unreadOnly) query = query.Where(n => !n.IsRead);
        return await query.OrderByDescending(n => n.CreatedAtUtc).Take(limit).ToListAsync(ct);
    }

    public async Task<NotificationLog?> GetNotificationByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.NotificationLogs.FirstOrDefaultAsync(n => n.Id == id, ct);

    public async Task AddNotificationAsync(NotificationLog notification, CancellationToken ct = default) =>
        await _db.NotificationLogs.AddAsync(notification, ct);

    public async Task<bool> ExistsNotificationForEntityRecentlyAsync(NotificationType type, Guid relatedEntityId, DateTime sinceUtc, CancellationToken ct = default) =>
        await _db.NotificationLogs.AnyAsync(
            n => n.Type == type && n.RelatedEntityId == relatedEntityId && n.CreatedAtUtc >= sinceUtc,
            ct);
}
