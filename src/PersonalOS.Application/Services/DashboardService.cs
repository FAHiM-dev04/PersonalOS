using System.Globalization;
using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.Services;

public sealed class DashboardService
{
    private readonly AcademicService _academicService;
    private readonly FinanceService _financeService;
    private readonly StudyService _studyService;
    private readonly PlannerService _plannerService;
    private readonly IPlannerRepository _plannerRepo;
    private readonly ISystemRepository _systemRepo;
    private readonly IDateTimeProvider _clock;

    public DashboardService(
        AcademicService academicService,
        FinanceService financeService,
        StudyService studyService,
        PlannerService plannerService,
        IPlannerRepository plannerRepo,
        ISystemRepository systemRepo,
        IDateTimeProvider clock)
    {
        _academicService = academicService;
        _financeService = financeService;
        _studyService = studyService;
        _plannerService = plannerService;
        _plannerRepo = plannerRepo;
        _systemRepo = systemRepo;
        _clock = clock;
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(DateOnly? selectedDate = null, string? categoryFilter = null, CancellationToken ct = default)
    {
        var nowLocal = _clock.LocalNow;
        var today = _clock.LocalToday;
        var activeDate = selectedDate ?? today;
        var tomorrow = today.AddDays(1);

        var greeting = nowLocal.Hour switch
        {
            < 12 => "Good morning",
            < 17 => "Good afternoon",
            _ => "Good evening"
        };

        var currency = await _financeService.GetCurrencySymbolAsync(ct);
        var financeOverview = await _financeService.GetOverviewAsync(today.Year, today.Month, ct);
        var studyAnalytics = await _studyService.GetAnalyticsAsync(ct);
        var courses = await _academicService.GetCoursesAsync(includeArchived: false, ct: ct);
        var assignments = await _academicService.GetAssignmentsAsync(includeArchived: false, ct: ct);
        var exams = await _academicService.GetExaminationsAsync(ct: ct);

        var tasks = await _plannerService.GetTasksAsync(today, today.AddDays(7), ct);
        var notes = await _plannerService.GetNotesAsync(ct: ct);
        var habits = await _plannerRepo.GetHabitsAsync(includeArchived: false, ct);
        var habitRecords = await _plannerRepo.GetHabitRecordsAsync(today.AddDays(-6), today, ct);
        var unreadNotifications = await _systemRepo.GetNotificationsAsync(limit: 50, unreadOnly: true, ct);

        // Today & Tomorrow tasks
        var todayTasksAll = tasks.Where(t => t.ScheduledDate == today).ToList();
        var tomorrowTasksAll = tasks.Where(t => t.ScheduledDate == tomorrow).ToList();

        bool MatchesFilter(string tag) =>
            string.IsNullOrWhiteSpace(categoryFilter) ||
            categoryFilter.Equals("All", StringComparison.OrdinalIgnoreCase) ||
            tag.Equals(categoryFilter, StringComparison.OrdinalIgnoreCase);

        var todayTasksFiltered = todayTasksAll
            .Where(t => MatchesFilter(t.CategoryTag))
            .Select(t => new DashboardTaskItemDto(
                t.Id, t.Title, t.CategoryTag, t.Priority, t.IsCompleted, t.StartTime, t.ColorHex, t.LinkedAssignmentId.HasValue))
            .ToList();

        var tomorrowTasksFiltered = tomorrowTasksAll
            .Where(t => MatchesFilter(t.CategoryTag))
            .Select(t => new DashboardTaskItemDto(
                t.Id, t.Title, t.CategoryTag, t.Priority, t.IsCompleted, t.StartTime, t.ColorHex, t.LinkedAssignmentId.HasValue))
            .ToList();

        // Habit 7-day success rate bars (matching the signature 80% + 7 bar chart)
        var habitBars = new List<DailyBarItemDto>(7);
        int totalHabitPossible = habits.Count * 7;
        int totalHabitDone = 0;

        for (int i = 6; i >= 0; i--)
        {
            var d = today.AddDays(-i);
            var doneOnDay = habits.Count == 0
                ? 0
                : habits.Count(h => habitRecords.Any(r => r.HabitId == h.Id && r.Date == d && r.IsCompleted));
            totalHabitDone += doneOnDay;
            var pct = habits.Count == 0
                ? 0
                : (int)Math.Round((doneOnDay / (double)habits.Count) * 100.0, MidpointRounding.AwayFromZero);

            habitBars.Add(new DailyBarItemDto(
                d,
                $"{d.Day}{d.ToString("ddd", CultureInfo.InvariantCulture)[0]}",
                doneOnDay,
                pct,
                d == today));
        }

        // If no habits exist yet, fall back gracefully to 7-day task completion consistency or 0%
        int overallHabitRate = totalHabitPossible > 0
            ? (int)Math.Round((totalHabitDone / (double)totalHabitPossible) * 100.0, MidpointRounding.AwayFromZero)
            : 0;

        // Upcoming deadlines & overdue count
        var overdueCount = assignments.Count(a => a.EffectiveStatus == AssignmentStatus.Overdue);
        var upcomingDeadlines = assignments
            .Where(a => a.EffectiveStatus is not (AssignmentStatus.Completed or AssignmentStatus.Submitted))
            .OrderBy(a => a.DueDateLocal)
            .Take(6)
            .Select(a => new DashboardDeadlineItemDto(
                a.Id, a.Title, a.CourseCode, a.CourseColorHex, a.DueDateLocal, a.EffectiveStatus, a.Priority, a.CompletionPercentage))
            .ToList();

        var courseProgress = courses
            .OrderByDescending(c => c.PendingAssignmentsCountOrDefault())
            .Take(6)
            .Select(c => new DashboardCourseProgressDto(
                c.Id, c.Code, c.Name, c.ColorHex, c.ProgressPercent, c.TotalStudyHours, c.TotalAssignments - c.CompletedAssignments))
            .ToList();

        var upcomingExams = exams
            .Where(e => !e.IsCompleted && e.ExamDateLocal >= nowLocal.AddHours(-2))
            .OrderBy(e => e.ExamDateLocal)
            .Take(5)
            .Select(e => new DashboardExamItemDto(
                e.Id, e.Title, e.CourseCode, e.CourseColorHex, e.ExamDateLocal, e.Location, e.Type))
            .ToList();

        // 7-day Calendar strip centered around today (Sun..Sat or today-1..today+5)
        var weekStart = today.AddDays(-((int)today.DayOfWeek));
        var weekDays = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var d = weekStart.AddDays(offset);
                return new CalendarDayChipDto(
                    d,
                    d.ToString("ddd", CultureInfo.InvariantCulture),
                    d.Day,
                    d == activeDate,
                    d == today);
            })
            .ToList();

        // Selected day timeline (tasks + assignment deadlines + exams)
        var timeline = new List<TimelineBlockDto>();
        var dayTasks = await _plannerService.GetTasksAsync(activeDate, activeDate, ct);
        foreach (var t in dayTasks)
        {
            var time = t.StartTime ?? new TimeOnly(9, 0);
            timeline.Add(new TimelineBlockDto(
                t.Id,
                t.Title,
                t.Description,
                time.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant(),
                GetPeriodOfDay(time),
                t.CategoryTag,
                t.ColorHex,
                t.IsCompleted,
                !t.IsCompleted && (t.Priority >= PriorityLevel.High || timeline.Count == 0),
                "Task"));
        }

        foreach (var a in assignments.Where(x => DateOnly.FromDateTime(x.DueDateLocal) == activeDate))
        {
            var time = TimeOnly.FromDateTime(a.DueDateLocal);
            timeline.Add(new TimelineBlockDto(
                a.Id,
                a.Title,
                $"Due · {a.CourseName}",
                time.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant(),
                GetPeriodOfDay(time),
                a.CourseCode,
                a.CourseColorHex,
                a.EffectiveStatus is AssignmentStatus.Completed or AssignmentStatus.Submitted,
                a.EffectiveStatus == AssignmentStatus.Overdue || a.Priority >= PriorityLevel.High,
                "Assignment"));
        }

        foreach (var e in exams.Where(x => DateOnly.FromDateTime(x.ExamDateLocal) == activeDate))
        {
            var time = TimeOnly.FromDateTime(e.ExamDateLocal);
            timeline.Add(new TimelineBlockDto(
                e.Id,
                $"{e.CourseCode}: {e.Title}",
                e.Location,
                time.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant(),
                GetPeriodOfDay(time),
                e.Type.ToString(),
                e.CourseColorHex,
                e.IsCompleted,
                !e.IsCompleted,
                "Exam"));
        }

        var orderedTimeline = timeline
            .OrderBy(x => x.PeriodOfDay switch { "Morning" => 0, "Noon" => 1, _ => 2 })
            .ThenBy(x => x.TimeLabel)
            .ToList();

        var studySessions = await _studyService.GetSessionsAsync(ct: ct);
        var unreviewedAutoSessions = studySessions.Count(s => s.Status == StudySessionStatus.FlaggedForReview);
        var pendingAlerts = unreadNotifications.Count + overdueCount + unreviewedAutoSessions;

        return new DashboardSummaryDto(
            nowLocal,
            greeting,
            currency,
            notes.Count,
            pendingAlerts,
            overallHabitRate,
            habitBars,
            todayTasksAll.Count(t => t.IsCompleted),
            todayTasksAll.Count,
            tomorrowTasksAll.Count(t => t.IsCompleted),
            tomorrowTasksAll.Count,
            todayTasksFiltered,
            tomorrowTasksFiltered,
            studyAnalytics.TodayMinutes,
            studyAnalytics.WeeklyMinutes,
            studyAnalytics.WeeklyGoalMinutes,
            studyAnalytics.DailyBars,
            financeOverview.MonthIncome,
            financeOverview.MonthExpenses,
            financeOverview.TotalLifetimeBalance,
            overdueCount,
            upcomingDeadlines,
            courseProgress,
            upcomingExams,
            weekDays,
            orderedTimeline);
    }

    private static string GetPeriodOfDay(TimeOnly time) => time.Hour switch
    {
        < 12 => "Morning",
        < 17 => "Noon",
        _ => "Evening"
    };
}

internal static class CourseSummaryDtoExtensions
{
    public static int PendingAssignmentsCountOrDefault(this CourseSummaryDto c) =>
        Math.Max(0, c.TotalAssignments - c.CompletedAssignments);
}
