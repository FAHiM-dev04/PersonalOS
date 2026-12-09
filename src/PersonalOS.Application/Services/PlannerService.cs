using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Planner;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.Services;

public sealed class PlannerService
{
    private readonly IPlannerRepository _plannerRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public PlannerService(
        IPlannerRepository plannerRepo,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _plannerRepo = plannerRepo;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<IReadOnlyList<PlannerTaskDto>> GetTasksAsync(DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default)
    {
        var tasks = await _plannerRepo.GetTasksAsync(fromDate, toDate, ct);
        return tasks
            .OrderBy(t => t.IsCompleted)
            .ThenBy(t => t.ScheduledDate)
            .ThenBy(t => t.StartTime ?? TimeOnly.MaxValue)
            .ThenByDescending(t => t.Priority)
            .Select(t => new PlannerTaskDto(
                t.Id,
                t.Title,
                t.Description,
                t.CategoryTag,
                t.ScheduledDate,
                t.StartTime,
                t.EndTime,
                t.Priority,
                t.IsCompleted,
                t.Recurrence,
                t.LinkedAssignmentId,
                t.LinkedCourseId,
                t.ColorHex))
            .ToList();
    }

    public async Task<PlannerTask> SaveTaskAsync(SavePlannerTaskRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new DomainException("Task title is required.");

        PlannerTask entity;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await _plannerRepo.GetTaskByIdAsync(request.Id.Value, ct)
                ?? throw new DomainException("Task not found.");
        }
        else
        {
            entity = new PlannerTask();
            await _plannerRepo.AddTaskAsync(entity, ct);
        }

        entity.Title = request.Title.Trim();
        entity.Description = request.Description?.Trim();
        entity.CategoryTag = string.IsNullOrWhiteSpace(request.CategoryTag) ? "Personal" : request.CategoryTag.Trim();
        entity.ScheduledDate = request.ScheduledDate;
        entity.StartTime = request.StartTime;
        entity.EndTime = request.EndTime;
        entity.Priority = request.Priority;
        entity.Recurrence = request.Recurrence;
        entity.LinkedAssignmentId = request.LinkedAssignmentId;
        entity.LinkedCourseId = request.LinkedCourseId;
        entity.ColorHex = string.IsNullOrWhiteSpace(request.ColorHex) ? "#E6927E" : request.ColorHex.Trim();
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task ToggleTaskCompletionAsync(Guid id, CancellationToken ct = default)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var task = await _plannerRepo.GetTaskByIdAsync(id, token)
                ?? throw new DomainException("Task not found.");

            var wasCompleted = task.IsCompleted;
            task.ToggleComplete(_clock.UtcNow);

            // Spawn next recurring task cleanly when completed for the first time
            if (!wasCompleted && task.IsCompleted && task.Recurrence != TaskRecurrence.None)
            {
                var nextDate = task.Recurrence switch
                {
                    TaskRecurrence.Daily => task.ScheduledDate.AddDays(1),
                    TaskRecurrence.Weekly => task.ScheduledDate.AddDays(7),
                    TaskRecurrence.Monthly => task.ScheduledDate.AddMonths(1),
                    _ => task.ScheduledDate
                };

                var nextTask = new PlannerTask
                {
                    Title = task.Title,
                    Description = task.Description,
                    CategoryTag = task.CategoryTag,
                    ScheduledDate = nextDate,
                    StartTime = task.StartTime,
                    EndTime = task.EndTime,
                    Priority = task.Priority,
                    Recurrence = task.Recurrence,
                    LinkedAssignmentId = task.LinkedAssignmentId,
                    LinkedCourseId = task.LinkedCourseId,
                    ColorHex = task.ColorHex
                };

                await _plannerRepo.AddTaskAsync(nextTask, token);
            }

            await _unitOfWork.SaveChangesAsync(token);
        }, ct);
    }

    public async Task DeleteTaskAsync(Guid id, CancellationToken ct = default)
    {
        var task = await _plannerRepo.GetTaskByIdAsync(id, ct)
            ?? throw new DomainException("Task not found.");
        task.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Note>> GetNotesAsync(Guid? courseId = null, string? search = null, CancellationToken ct = default) =>
        await _plannerRepo.GetNotesAsync(courseId, search, ct);

    public async Task<Note> SaveNoteAsync(Guid? id, string title, string content, Guid? courseId, bool isPinned, string? tagsCsv, string colorHex, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Note title is required.");

        Note entity;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            entity = await _plannerRepo.GetNoteByIdAsync(id.Value, ct)
                ?? throw new DomainException("Note not found.");
        }
        else
        {
            entity = new Note();
            await _plannerRepo.AddNoteAsync(entity, ct);
        }

        entity.Title = title.Trim();
        entity.Content = content ?? string.Empty;
        entity.CourseId = courseId;
        entity.IsPinned = isPinned;
        entity.TagsCsv = tagsCsv?.Trim();
        entity.ColorHex = string.IsNullOrWhiteSpace(colorHex) ? "#92D5C6" : colorHex.Trim();
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task DeleteNoteAsync(Guid id, CancellationToken ct = default)
    {
        var note = await _plannerRepo.GetNoteByIdAsync(id, ct)
            ?? throw new DomainException("Note not found.");
        note.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<HabitSummaryDto>> GetHabitsSummaryAsync(CancellationToken ct = default)
    {
        var habits = await _plannerRepo.GetHabitsAsync(includeArchived: false, ct);
        var today = _clock.LocalToday;
        var records = await _plannerRepo.GetHabitRecordsAsync(today.AddDays(-30), today, ct);

        return habits.Select(h =>
        {
            var hRecords = records.Where(r => r.HabitId == h.Id && r.IsCompleted).Select(r => r.Date).ToHashSet();
            var completedToday = hRecords.Contains(today);

            int streak = 0;
            var cursor = completedToday ? today : today.AddDays(-1);
            while (hRecords.Contains(cursor))
            {
                streak++;
                cursor = cursor.AddDays(-1);
            }

            int last7Completed = 0;
            for (int i = 0; i < 7; i++)
            {
                if (hRecords.Contains(today.AddDays(-i))) last7Completed++;
            }

            var pct = (int)Math.Round((last7Completed / 7.0) * 100.0, MidpointRounding.AwayFromZero);

            return new HabitSummaryDto(
                h.Id,
                h.Title,
                h.Description,
                h.Frequency,
                h.TargetPerPeriod,
                h.ColorHex,
                completedToday,
                streak,
                pct);
        }).ToList();
    }

    public async Task<Habit> SaveHabitAsync(Guid? id, string title, string? description, HabitFrequency frequency, string colorHex, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Habit title is required.");

        Habit entity;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            entity = await _plannerRepo.GetHabitByIdAsync(id.Value, ct)
                ?? throw new DomainException("Habit not found.");
        }
        else
        {
            entity = new Habit();
            await _plannerRepo.AddHabitAsync(entity, ct);
        }

        entity.Title = title.Trim();
        entity.Description = description?.Trim();
        entity.Frequency = frequency;
        entity.ColorHex = string.IsNullOrWhiteSpace(colorHex) ? "#92D5C6" : colorHex.Trim();
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task ToggleHabitForDateAsync(Guid habitId, DateOnly date, CancellationToken ct = default)
    {
        var existing = await _plannerRepo.GetHabitRecordAsync(habitId, date, ct);
        if (existing is null)
        {
            await _plannerRepo.AddHabitRecordAsync(new HabitRecord
            {
                HabitId = habitId,
                Date = date,
                IsCompleted = true
            }, ct);
        }
        else
        {
            existing.IsCompleted = !existing.IsCompleted;
            existing.Touch(_clock.UtcNow);
        }

        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task DeleteHabitAsync(Guid id, CancellationToken ct = default)
    {
        var habit = await _plannerRepo.GetHabitByIdAsync(id, ct)
            ?? throw new DomainException("Habit not found.");
        habit.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Reminder>> GetRemindersAsync(bool includeDismissed = false, CancellationToken ct = default) =>
        await _plannerRepo.GetRemindersAsync(includeDismissed, ct);

    public async Task<Reminder> SaveReminderAsync(Guid? id, string title, string? message, DateTime remindAtLocal, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Reminder title is required.");

        Reminder entity;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            entity = await _plannerRepo.GetReminderByIdAsync(id.Value, ct)
                ?? throw new DomainException("Reminder not found.");
        }
        else
        {
            entity = new Reminder();
            await _plannerRepo.AddReminderAsync(entity, ct);
        }

        entity.Title = title.Trim();
        entity.Message = message?.Trim();
        entity.RemindAtUtc = _clock.ToUtc(remindAtLocal);
        entity.IsTriggered = false;
        entity.IsDismissed = false;
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task DismissReminderAsync(Guid id, CancellationToken ct = default)
    {
        var reminder = await _plannerRepo.GetReminderByIdAsync(id, ct)
            ?? throw new DomainException("Reminder not found.");
        reminder.IsDismissed = true;
        reminder.Touch(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
