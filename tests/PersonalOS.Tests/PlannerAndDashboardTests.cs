using PersonalOS.Application.DTOs;
using PersonalOS.Application.Services;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Tests;

public sealed class PlannerAndDashboardTests
{
    [Fact]
    public async Task CompletingRecurringTask_SchedulesNextOccurrence()
    {
        await using var holder = new AsyncDisposableHarness();
        var h = holder.Harness;
        await h.InitializeAsync();

        var today = h.Clock.LocalToday;
        var task = await h.PlannerService.SaveTaskAsync(new SavePlannerTaskRequest(
            null, "Daily Standup", "Review goals", "Work", today,
            new TimeOnly(9, 0), null, PriorityLevel.High, TaskRecurrence.Daily, null, null, "#E6927E"));

        await h.PlannerService.ToggleTaskCompletionAsync(task.Id);

        var tasks = await h.PlannerService.GetTasksAsync(today, today.AddDays(2));
        Assert.Equal(2, tasks.Count);
        Assert.Contains(tasks, t => t.ScheduledDate == today && t.IsCompleted);
        Assert.Contains(tasks, t => t.ScheduledDate == today.AddDays(1) && !t.IsCompleted);
    }

    [Fact]
    public async Task DashboardService_AggregatesRealDatabaseMetrics()
    {
        await using var holder = new AsyncDisposableHarness();
        var h = holder.Harness;
        await h.InitializeAsync();

        var today = h.Clock.LocalToday;
        var habit = await h.PlannerService.SaveHabitAsync(null, "Read 20 pages", null, HabitFrequency.Daily, "#97D8C8");
        await h.PlannerService.ToggleHabitForDateAsync(habit.Id, today);

        await h.PlannerService.SaveNoteAsync(null, "Lecture 1 Summary", "Clean Architecture notes", null, true, "arch", "#97D8C8");

        var incomeCat = (await h.FinanceService.GetCategoriesAsync(TransactionType.Income)).First();
        await h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
            null, TransactionType.Income, 12000m, incomeCat.Id, h.Clock.LocalNow, PaymentMethod.Cash, "Scholarship", null, null, null));

        var dashboardSvc = new DashboardService(
            h.AcademicService,
            h.FinanceService,
            h.StudyService,
            h.PlannerService,
            h.PlannerRepo,
            h.SystemRepo,
            h.Clock);

        var summary = await dashboardSvc.GetDashboardSummaryAsync(today, "All");

        Assert.Equal(1, summary.NotesCount);
        Assert.Equal(12000m, summary.MonthlyIncome);
        Assert.Equal(12000m, summary.CurrentBalance);
        Assert.True(summary.HabitSuccessRatePercent > 0);
        Assert.Equal(7, summary.WeeklyHabitBars.Count);
        Assert.Equal(7, summary.CalendarWeekDays.Count);
    }
}
