using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.DTOs;

public sealed record DashboardSummaryDto(
    DateTime CurrentLocalTime,
    string Greeting,
    string CurrencySymbol,
    int NotesCount,
    int PendingAlertsCount,
    int HabitSuccessRatePercent,
    IReadOnlyList<DailyBarItemDto> WeeklyHabitBars,
    int TodayCompletedTasks,
    int TodayTotalTasks,
    int TomorrowCompletedTasks,
    int TomorrowTotalTasks,
    IReadOnlyList<DashboardTaskItemDto> TodayTasks,
    IReadOnlyList<DashboardTaskItemDto> TomorrowTasks,
    int TodayStudyMinutes,
    int WeeklyStudyMinutes,
    int WeeklyStudyGoalMinutes,
    IReadOnlyList<DailyBarItemDto> WeeklyStudyBars,
    decimal MonthlyIncome,
    decimal MonthlyExpenses,
    decimal CurrentBalance,
    int OverdueAssignmentsCount,
    IReadOnlyList<DashboardDeadlineItemDto> UpcomingDeadlines,
    IReadOnlyList<DashboardCourseProgressDto> CourseProgress,
    IReadOnlyList<DashboardExamItemDto> UpcomingExaminations,
    IReadOnlyList<CalendarDayChipDto> CalendarWeekDays,
    IReadOnlyList<TimelineBlockDto> SelectedDayTimeline);

public sealed record DailyBarItemDto(
    DateOnly Date,
    string ShortLabel,
    int Value,
    int Percent,
    bool IsToday);

public sealed record DashboardTaskItemDto(
    Guid Id,
    string Title,
    string CategoryTag,
    PriorityLevel Priority,
    bool IsCompleted,
    TimeOnly? StartTime,
    string ColorHex,
    bool IsAssignmentLinked);

public sealed record DashboardDeadlineItemDto(
    Guid Id,
    string Title,
    string CourseCode,
    string CourseColorHex,
    DateTime DueDateLocal,
    AssignmentStatus EffectiveStatus,
    PriorityLevel Priority,
    int CompletionPercentage);

public sealed record DashboardCourseProgressDto(
    Guid CourseId,
    string Code,
    string Name,
    string ColorHex,
    int ProgressPercent,
    double StudyHoursTotal,
    int PendingAssignments);

public sealed record DashboardExamItemDto(
    Guid Id,
    string Title,
    string CourseCode,
    string CourseColorHex,
    DateTime ExamDateLocal,
    string? Location,
    ExaminationType Type);

public sealed record CalendarDayChipDto(
    DateOnly Date,
    string DayName,
    int DayNumber,
    bool IsSelected,
    bool IsToday);

public sealed record TimelineBlockDto(
    Guid Id,
    string Title,
    string? Subtitle,
    string TimeLabel,
    string PeriodOfDay, // Morning, Noon, Evening
    string TagLabel,
    string ColorHex,
    bool IsCompleted,
    bool IsHighlighted,
    string SourceType); // Task, Assignment, Exam
