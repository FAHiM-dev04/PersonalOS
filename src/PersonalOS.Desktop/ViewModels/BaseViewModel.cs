using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using PersonalOS.Domain.Common;

namespace PersonalOS.Desktop.ViewModels;

public enum AppRoute
{
    Dashboard,
    AcademicSemesters,
    AcademicCourses,
    AcademicAssignments,
    AcademicExaminations,
    FinanceOverview,
    FinanceTransactions,
    FinanceBudgets,
    FinanceSavings,
    StudyFocusTimer,
    StudySessions,
    StudyAnalytics,
    PlannerCalendar,
    PlannerTasks,
    PlannerNotes,
    PlannerHabits,
    Reports,
    Settings
}

public abstract partial class BaseViewModel : ObservableObject
{
    private readonly ILogger _logger;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;

    protected BaseViewModel(ILogger logger)
    {
        _logger = logger;
    }

    public virtual Task InitializeAsync() => Task.CompletedTask;

    protected async Task RunSafeAsync(Func<Task> action, string? successStatus = null)
    {
        if (IsBusy) return;
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            await action();
            if (!string.IsNullOrWhiteSpace(successStatus))
            {
                StatusMessage = successStatus;
            }
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
            _logger.LogWarning(ex, "Domain validation failed: {Message}", ex.Message);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Unexpected error: {ex.Message}";
            _logger.LogError(ex, "Unhandled view-model operation failure.");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
