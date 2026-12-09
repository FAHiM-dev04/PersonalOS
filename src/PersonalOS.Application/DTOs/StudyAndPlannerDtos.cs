using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.DTOs;

public sealed record StudySessionDto(
    Guid Id,
    Guid? CourseId,
    string CourseCode,
    string CourseName,
    string CourseColorHex,
    Guid? AssignmentId,
    string? AssignmentTitle,
    StudySessionMode Mode,
    StudySessionStatus Status,
    DateTime StartTimeLocal,
    DateTime? EndTimeLocal,
    int ActiveSeconds,
    int IdleSeconds,
    int PausedSeconds,
    int PomodoroCyclesCompleted,
    string? ObservedApplicationName,
    string? Notes,
    bool IsReviewed);

public sealed record StudyAnalyticsDto(
    int TodayMinutes,
    int WeeklyMinutes,
    int MonthlyMinutes,
    int CompletedFocusSessions,
    double AverageSessionMinutes,
    int CurrentStreakDays,
    int DailyGoalMinutes,
    int WeeklyGoalMinutes,
    decimal DailyGoalPercent,
    decimal WeeklyGoalPercent,
    IReadOnlyList<DailyBarItemDto> DailyBars,
    IReadOnlyList<CourseStudyBreakdownDto> CourseBreakdown);

public sealed record CourseStudyBreakdownDto(
    Guid? CourseId,
    string CourseLabel,
    string ColorHex,
    int TotalMinutes,
    double Percentage);

public sealed record PlannerTaskDto(
    Guid Id,
    string Title,
    string? Description,
    string CategoryTag,
    DateOnly ScheduledDate,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    PriorityLevel Priority,
    bool IsCompleted,
    TaskRecurrence Recurrence,
    Guid? LinkedAssignmentId,
    Guid? LinkedCourseId,
    string ColorHex);

public sealed record SavePlannerTaskRequest(
    Guid? Id,
    string Title,
    string? Description,
    string CategoryTag,
    DateOnly ScheduledDate,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    PriorityLevel Priority,
    TaskRecurrence Recurrence,
    Guid? LinkedAssignmentId,
    Guid? LinkedCourseId,
    string ColorHex);

public sealed record HabitSummaryDto(
    Guid Id,
    string Title,
    string? Description,
    HabitFrequency Frequency,
    int TargetPerPeriod,
    string ColorHex,
    bool CompletedToday,
    int CurrentStreakDays,
    int WeeklyCompletionPercent);
