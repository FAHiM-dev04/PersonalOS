using PersonalOS.Domain.Entities.Academic;
using PersonalOS.Domain.Entities.Finance;
using PersonalOS.Domain.Entities.Planner;
using PersonalOS.Domain.Entities.Study;
using PersonalOS.Domain.Entities.System;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.Abstractions.Persistence;

public interface IAcademicRepository
{
    Task<IReadOnlyList<Semester>> GetSemestersAsync(bool includeArchived = false, CancellationToken ct = default);
    Task<Semester?> GetSemesterByIdAsync(Guid id, bool includeCourses = false, CancellationToken ct = default);
    Task AddSemesterAsync(Semester semester, CancellationToken ct = default);

    Task<IReadOnlyList<Course>> GetCoursesAsync(Guid? semesterId = null, bool includeArchived = false, CancellationToken ct = default);
    Task<Course?> GetCourseByIdAsync(Guid id, bool includeDetails = false, CancellationToken ct = default);
    Task AddCourseAsync(Course course, CancellationToken ct = default);
    Task AddCourseResourceAsync(CourseResource resource, CancellationToken ct = default);
    Task<CourseResource?> GetCourseResourceByIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<Assignment>> GetAssignmentsAsync(Guid? courseId = null, bool includeArchived = false, CancellationToken ct = default);
    Task<Assignment?> GetAssignmentByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAssignmentAsync(Assignment assignment, CancellationToken ct = default);

    Task<IReadOnlyList<Examination>> GetExaminationsAsync(Guid? courseId = null, CancellationToken ct = default);
    Task<Examination?> GetExaminationByIdAsync(Guid id, CancellationToken ct = default);
    Task AddExaminationAsync(Examination examination, CancellationToken ct = default);
}

public interface IFinanceRepository
{
    Task<IReadOnlyList<TransactionCategory>> GetCategoriesAsync(TransactionType? type = null, bool includeArchived = false, CancellationToken ct = default);
    Task<TransactionCategory?> GetCategoryByIdAsync(Guid id, CancellationToken ct = default);
    Task AddCategoryAsync(TransactionCategory category, CancellationToken ct = default);

    Task<IReadOnlyList<FinancialTransaction>> GetTransactionsAsync(
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        TransactionType? type = null,
        Guid? categoryId = null,
        CancellationToken ct = default);
    Task<(IReadOnlyList<FinancialTransaction> Items, int TotalCount)> GetTransactionsPagedAsync(
        int page,
        int pageSize,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        TransactionType? type = null,
        Guid? categoryId = null,
        string? search = null,
        CancellationToken ct = default);
    Task<FinancialTransaction?> GetTransactionByIdAsync(Guid id, CancellationToken ct = default);
    Task AddTransactionAsync(FinancialTransaction transaction, CancellationToken ct = default);
    Task<decimal> GetTotalAmountAsync(TransactionType type, DateTime? fromUtc = null, DateTime? toUtc = null, CancellationToken ct = default);
    Task<decimal> GetCategorySpentAsync(Guid categoryId, DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);

    Task<IReadOnlyList<Budget>> GetBudgetsAsync(int year, int month, CancellationToken ct = default);
    Task<Budget?> GetBudgetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Budget?> GetBudgetByCategoryMonthAsync(Guid categoryId, int year, int month, CancellationToken ct = default);
    Task AddBudgetAsync(Budget budget, CancellationToken ct = default);

    Task<IReadOnlyList<SavingsGoal>> GetSavingsGoalsAsync(CancellationToken ct = default);
    Task<SavingsGoal?> GetSavingsGoalByIdAsync(Guid id, CancellationToken ct = default);
    Task AddSavingsGoalAsync(SavingsGoal goal, CancellationToken ct = default);
}

public interface IStudyRepository
{
    Task<IReadOnlyList<StudySession>> GetSessionsAsync(
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        Guid? courseId = null,
        CancellationToken ct = default);
    Task<StudySession?> GetSessionByIdAsync(Guid id, CancellationToken ct = default);
    Task AddSessionAsync(StudySession session, CancellationToken ct = default);

    Task<IReadOnlyList<StudyGoal>> GetGoalsAsync(bool activeOnly = true, CancellationToken ct = default);
    Task<StudyGoal?> GetGoalByIdAsync(Guid id, CancellationToken ct = default);
    Task AddGoalAsync(StudyGoal goal, CancellationToken ct = default);
}

public interface IPlannerRepository
{
    Task<IReadOnlyList<PlannerTask>> GetTasksAsync(DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default);
    Task<PlannerTask?> GetTaskByIdAsync(Guid id, CancellationToken ct = default);
    Task AddTaskAsync(PlannerTask task, CancellationToken ct = default);

    Task<IReadOnlyList<Note>> GetNotesAsync(Guid? courseId = null, string? search = null, CancellationToken ct = default);
    Task<Note?> GetNoteByIdAsync(Guid id, CancellationToken ct = default);
    Task AddNoteAsync(Note note, CancellationToken ct = default);

    Task<IReadOnlyList<Habit>> GetHabitsAsync(bool includeArchived = false, CancellationToken ct = default);
    Task<Habit?> GetHabitByIdAsync(Guid id, CancellationToken ct = default);
    Task AddHabitAsync(Habit habit, CancellationToken ct = default);
    Task<IReadOnlyList<HabitRecord>> GetHabitRecordsAsync(DateOnly fromDate, DateOnly toDate, CancellationToken ct = default);
    Task<HabitRecord?> GetHabitRecordAsync(Guid habitId, DateOnly date, CancellationToken ct = default);
    Task AddHabitRecordAsync(HabitRecord record, CancellationToken ct = default);

    Task<IReadOnlyList<Reminder>> GetRemindersAsync(bool includeDismissed = false, CancellationToken ct = default);
    Task<Reminder?> GetReminderByIdAsync(Guid id, CancellationToken ct = default);
    Task AddReminderAsync(Reminder reminder, CancellationToken ct = default);
}

public interface ISystemRepository
{
    Task<IReadOnlyList<ApplicationSetting>> GetAllSettingsAsync(CancellationToken ct = default);
    Task<ApplicationSetting?> GetSettingAsync(string key, CancellationToken ct = default);
    Task UpsertSettingAsync(string key, string value, string category, string? description = null, CancellationToken ct = default);

    Task<IReadOnlyList<NotificationLog>> GetNotificationsAsync(int limit = 50, bool unreadOnly = false, CancellationToken ct = default);
    Task<NotificationLog?> GetNotificationByIdAsync(Guid id, CancellationToken ct = default);
    Task AddNotificationAsync(NotificationLog notification, CancellationToken ct = default);
    Task<bool> ExistsNotificationForEntityRecentlyAsync(NotificationType type, Guid relatedEntityId, DateTime sinceUtc, CancellationToken ct = default);
}
