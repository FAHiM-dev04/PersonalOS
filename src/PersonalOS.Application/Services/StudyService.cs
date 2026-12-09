using System.Globalization;
using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Study;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.Services;

public sealed class StudyService
{
    private readonly IStudyRepository _studyRepo;
    private readonly IAcademicRepository _academicRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public StudyService(
        IStudyRepository studyRepo,
        IAcademicRepository academicRepo,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _studyRepo = studyRepo;
        _academicRepo = academicRepo;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<StudySession> StartSessionAsync(
        Guid? courseId,
        Guid? assignmentId,
        StudySessionMode mode,
        int? pomodoroFocusMinutes = null,
        int? pomodoroBreakMinutes = null,
        string? notes = null,
        string? observedApp = null,
        CancellationToken ct = default)
    {
        var session = new StudySession
        {
            CourseId = courseId,
            AssignmentId = assignmentId,
            Mode = mode,
            Status = StudySessionStatus.Active,
            StartTimeUtc = _clock.UtcNow,
            PomodoroFocusMinutes = pomodoroFocusMinutes,
            PomodoroBreakMinutes = pomodoroBreakMinutes,
            Notes = notes?.Trim(),
            ObservedApplicationName = observedApp?.Trim(),
            IsReviewed = mode != StudySessionMode.Automatic
        };

        await _studyRepo.AddSessionAsync(session, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return session;
    }

    public async Task UpdateSessionProgressAsync(
        Guid sessionId,
        int activeSeconds,
        int idleSeconds,
        int pausedSeconds,
        int pomodoroCyclesCompleted,
        string? observedApplicationName,
        StudySessionStatus status,
        CancellationToken ct = default)
    {
        var session = await _studyRepo.GetSessionByIdAsync(sessionId, ct)
            ?? throw new DomainException("Study session not found.");

        session.ActiveSeconds = Math.Max(0, activeSeconds);
        session.IdleSeconds = Math.Max(0, idleSeconds);
        session.PausedSeconds = Math.Max(0, pausedSeconds);
        session.PomodoroCyclesCompleted = Math.Max(0, pomodoroCyclesCompleted);
        if (!string.IsNullOrWhiteSpace(observedApplicationName))
        {
            session.ObservedApplicationName = observedApplicationName.Trim();
        }

        session.Status = status;
        session.Touch(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<StudySession> CompleteSessionAsync(
        Guid sessionId,
        int activeSeconds,
        int idleSeconds,
        int pausedSeconds,
        int pomodoroCyclesCompleted,
        string? notes,
        bool flagForReview = false,
        CancellationToken ct = default)
    {
        var session = await _studyRepo.GetSessionByIdAsync(sessionId, ct)
            ?? throw new DomainException("Study session not found.");

        session.ActiveSeconds = Math.Max(0, activeSeconds);
        session.IdleSeconds = Math.Max(0, idleSeconds);
        session.PausedSeconds = Math.Max(0, pausedSeconds);
        session.PomodoroCyclesCompleted = Math.Max(0, pomodoroCyclesCompleted);
        if (notes is not null)
        {
            session.Notes = notes.Trim();
        }

        session.Complete(_clock.UtcNow, flagForReview);
        await _unitOfWork.SaveChangesAsync(ct);
        return session;
    }

    public async Task ReviewAndAdjustSessionAsync(
        Guid sessionId,
        int adjustedActiveMinutes,
        Guid? courseId,
        string? notes,
        bool discard = false,
        CancellationToken ct = default)
    {
        var session = await _studyRepo.GetSessionByIdAsync(sessionId, ct)
            ?? throw new DomainException("Study session not found.");

        if (discard)
        {
            session.Status = StudySessionStatus.Discarded;
            session.IsReviewed = true;
            session.Touch(_clock.UtcNow);
        }
        else
        {
            session.CourseId = courseId;
            session.AdjustDuration(Math.Max(0, adjustedActiveMinutes) * 60, notes, _clock.UtcNow);
        }

        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task DeleteSessionAsync(Guid sessionId, CancellationToken ct = default)
    {
        var session = await _studyRepo.GetSessionByIdAsync(sessionId, ct)
            ?? throw new DomainException("Study session not found.");
        session.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<StudySessionDto>> GetSessionsAsync(DateOnly? fromLocal = null, DateOnly? toLocal = null, Guid? courseId = null, CancellationToken ct = default)
    {
        DateTime? fromUtc = fromLocal.HasValue ? _clock.GetLocalDayRangeUtc(fromLocal.Value).StartUtc : null;
        DateTime? toUtc = toLocal.HasValue ? _clock.GetLocalDayRangeUtc(toLocal.Value).EndUtc : null;

        var sessions = await _studyRepo.GetSessionsAsync(fromUtc, toUtc, courseId, ct);
        var courses = await _academicRepo.GetCoursesAsync(includeArchived: true, ct: ct);
        var assignments = await _academicRepo.GetAssignmentsAsync(includeArchived: true, ct: ct);
        var courseMap = courses.ToDictionary(c => c.Id);
        var assignmentMap = assignments.ToDictionary(a => a.Id);

        return sessions
            .OrderByDescending(s => s.StartTimeUtc)
            .Select(s =>
            {
                var course = s.CourseId.HasValue ? courseMap.GetValueOrDefault(s.CourseId.Value) : null;
                var assignment = s.AssignmentId.HasValue ? assignmentMap.GetValueOrDefault(s.AssignmentId.Value) : null;
                return new StudySessionDto(
                    s.Id,
                    s.CourseId,
                    course?.Code ?? "GEN",
                    course?.Name ?? "General Study",
                    course?.ColorHex ?? "#92D5C6",
                    s.AssignmentId,
                    assignment?.Title,
                    s.Mode,
                    s.Status,
                    _clock.ToLocal(s.StartTimeUtc),
                    s.EndTimeUtc.HasValue ? _clock.ToLocal(s.EndTimeUtc.Value) : null,
                    s.ActiveSeconds,
                    s.IdleSeconds,
                    s.PausedSeconds,
                    s.PomodoroCyclesCompleted,
                    s.ObservedApplicationName,
                    s.Notes,
                    s.IsReviewed);
            }).ToList();
    }

    public async Task<IReadOnlyList<StudyGoal>> GetGoalsAsync(CancellationToken ct = default) =>
        await _studyRepo.GetGoalsAsync(activeOnly: true, ct);

    public async Task<StudyGoal> SaveGoalAsync(Guid? id, string title, Guid? courseId, int dailyMinutes, int weeklyMinutes, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Study goal title is required.");

        StudyGoal entity;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            entity = await _studyRepo.GetGoalByIdAsync(id.Value, ct)
                ?? throw new DomainException("Study goal not found.");
        }
        else
        {
            entity = new StudyGoal();
            await _studyRepo.AddGoalAsync(entity, ct);
        }

        entity.Title = title.Trim();
        entity.CourseId = courseId;
        entity.DailyTargetMinutes = dailyMinutes;
        entity.WeeklyTargetMinutes = weeklyMinutes;
        entity.IsActive = true;
        entity.Validate();
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<StudyAnalyticsDto> GetAnalyticsAsync(CancellationToken ct = default)
    {
        var today = _clock.LocalToday;
        var (todayStartUtc, todayEndUtc) = _clock.GetLocalDayRangeUtc(today);
        var weekStart = today.AddDays(-6);
        var (weekStartUtc, _) = _clock.GetLocalDayRangeUtc(weekStart);
        var (monthStartUtc, monthEndUtc) = _clock.GetLocalMonthRangeUtc(today.Year, today.Month);

        var allSessions = await _studyRepo.GetSessionsAsync(ct: ct);
        var validSessions = allSessions.Where(s => s.Status != StudySessionStatus.Discarded).ToList();

        var todayMinutes = validSessions
            .Where(s => s.StartTimeUtc >= todayStartUtc && s.StartTimeUtc < todayEndUtc)
            .Sum(s => s.ActiveSeconds) / 60;

        var weeklyMinutes = validSessions
            .Where(s => s.StartTimeUtc >= weekStartUtc && s.StartTimeUtc < todayEndUtc)
            .Sum(s => s.ActiveSeconds) / 60;

        var monthlyMinutes = validSessions
            .Where(s => s.StartTimeUtc >= monthStartUtc && s.StartTimeUtc < monthEndUtc)
            .Sum(s => s.ActiveSeconds) / 60;

        var completedFocus = validSessions.Count(s => s.Status is StudySessionStatus.Completed or StudySessionStatus.FlaggedForReview && s.ActiveSeconds >= 60);
        var avgMinutes = completedFocus == 0
            ? 0.0
            : Math.Round(validSessions.Where(s => s.ActiveSeconds >= 60).Average(s => s.ActiveSeconds / 60.0), 1);

        var goals = await _studyRepo.GetGoalsAsync(activeOnly: true, ct);
        var primaryGoal = goals.FirstOrDefault(g => g.CourseId == null) ?? goals.FirstOrDefault();
        var dailyGoalMin = primaryGoal?.DailyTargetMinutes ?? 120;
        var weeklyGoalMin = primaryGoal?.WeeklyTargetMinutes ?? 840;

        var dailyGoalPct = dailyGoalMin <= 0 ? 0m : Math.Min(100m, Math.Round((todayMinutes / (decimal)dailyGoalMin) * 100m, 1));
        var weeklyGoalPct = weeklyGoalMin <= 0 ? 0m : Math.Min(100m, Math.Round((weeklyMinutes / (decimal)weeklyGoalMin) * 100m, 1));

        // 7-day bars
        var dailyBars = new List<DailyBarItemDto>(7);
        for (int i = 6; i >= 0; i--)
        {
            var d = today.AddDays(-i);
            var (ds, de) = _clock.GetLocalDayRangeUtc(d);
            var mins = validSessions.Where(s => s.StartTimeUtc >= ds && s.StartTimeUtc < de).Sum(s => s.ActiveSeconds) / 60;
            var pct = dailyGoalMin <= 0 ? 0 : Math.Min(100, (int)Math.Round((mins / (double)dailyGoalMin) * 100.0));
            dailyBars.Add(new DailyBarItemDto(
                d,
                $"{d.Day}{d.ToString("ddd", CultureInfo.InvariantCulture)[0]}",
                mins,
                pct,
                d == today));
        }

        // Streak calculation (consecutive days with >= 15 active minutes)
        var activeDays = validSessions
            .GroupBy(s => DateOnly.FromDateTime(_clock.ToLocal(s.StartTimeUtc)))
            .Where(g => g.Sum(x => x.ActiveSeconds) >= 900)
            .Select(g => g.Key)
            .ToHashSet();

        int streak = 0;
        var cursor = activeDays.Contains(today) ? today : today.AddDays(-1);
        while (activeDays.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        // Course breakdown
        var courses = await _academicRepo.GetCoursesAsync(includeArchived: true, ct: ct);
        var courseMap = courses.ToDictionary(c => c.Id);
        var totalValidSeconds = Math.Max(1, validSessions.Sum(s => s.ActiveSeconds));

        var breakdown = validSessions
            .GroupBy(s => s.CourseId)
            .Select(g =>
            {
                var c = g.Key.HasValue ? courseMap.GetValueOrDefault(g.Key.Value) : null;
                var secs = g.Sum(x => x.ActiveSeconds);
                return new CourseStudyBreakdownDto(
                    g.Key,
                    c is null ? "General Study" : $"{c.Code} · {c.Name}",
                    c?.ColorHex ?? "#92D5C6",
                    secs / 60,
                    Math.Round((secs / (double)totalValidSeconds) * 100.0, 1));
            })
            .OrderByDescending(x => x.TotalMinutes)
            .ToList();

        return new StudyAnalyticsDto(
            todayMinutes,
            weeklyMinutes,
            monthlyMinutes,
            completedFocus,
            avgMinutes,
            streak,
            dailyGoalMin,
            weeklyGoalMin,
            dailyGoalPct,
            weeklyGoalPct,
            dailyBars,
            breakdown);
    }
}
