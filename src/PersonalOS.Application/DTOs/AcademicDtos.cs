using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.DTOs;

public sealed record SemesterDto(
    Guid Id,
    string Name,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent,
    bool IsArchived,
    string? Notes,
    int CourseCount);

public sealed record SaveSemesterRequest(
    Guid? Id,
    string Name,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent,
    bool IsArchived,
    string? Notes);

public sealed record CourseSummaryDto(
    Guid Id,
    Guid SemesterId,
    string SemesterName,
    string Code,
    string Name,
    decimal Credit,
    string? Instructor,
    string? Description,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string ColorHex,
    bool IsArchived,
    int ProgressPercent,
    double TotalStudyHours,
    int TotalAssignments,
    int CompletedAssignments,
    int UpcomingExamsCount);

public sealed record SaveCourseRequest(
    Guid? Id,
    Guid SemesterId,
    string Code,
    string Name,
    decimal Credit,
    string? Instructor,
    string? Description,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string ColorHex,
    bool IsArchived);

public sealed record AssignmentDto(
    Guid Id,
    Guid? CourseId,
    string CourseCode,
    string CourseName,
    string CourseColorHex,
    string Title,
    string? Description,
    AssignmentType Type,
    DateTime AssignedDateLocal,
    DateTime DueDateLocal,
    PriorityLevel Priority,
    AssignmentStatus EffectiveStatus,
    decimal EstimatedHours,
    decimal ActualHours,
    int CompletionPercentage,
    DateTime? SubmittedAtLocal,
    string? AttachmentPath,
    string? Notes,
    bool IsArchived);

public sealed record SaveAssignmentRequest(
    Guid? Id,
    Guid? CourseId,
    string Title,
    string? Description,
    AssignmentType Type,
    DateTime DueDateLocal,
    PriorityLevel Priority,
    AssignmentStatus Status,
    decimal EstimatedHours,
    decimal ActualHours,
    int CompletionPercentage,
    string? AttachmentPath,
    string? Notes);

public sealed record ExaminationDto(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    string CourseName,
    string CourseColorHex,
    string Title,
    ExaminationType Type,
    DateTime ExamDateLocal,
    int DurationMinutes,
    string? Location,
    string? SyllabusNotes,
    decimal? TotalMarks,
    decimal? ObtainedMarks,
    bool IsCompleted);

public sealed record SaveExaminationRequest(
    Guid? Id,
    Guid CourseId,
    string Title,
    ExaminationType Type,
    DateTime ExamDateLocal,
    int DurationMinutes,
    string? Location,
    string? SyllabusNotes,
    decimal? TotalMarks,
    decimal? ObtainedMarks,
    bool IsCompleted);
