using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PersonalOS.Application.DTOs;
using PersonalOS.Application.Services;
using PersonalOS.Domain.Entities.Planner;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Desktop.ViewModels;

public partial class PlannerViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;

    [ObservableProperty] private int _selectedTabIndex; // 0=Calendar, 1=Tasks, 2=Notes, 3=Habits & Reminders
    [ObservableProperty] private DateTime _selectedCalendarDate = DateTime.Today;
    [ObservableProperty] private string _noteSearchQuery = string.Empty;

    // Task modal
    [ObservableProperty] private bool _isTaskModalOpen;
    [ObservableProperty] private Guid? _editTaskId;
    [ObservableProperty] private string _taskTitle = string.Empty;
    [ObservableProperty] private string _taskDescription = string.Empty;
    [ObservableProperty] private string _taskCategory = "Personal";
    [ObservableProperty] private DateTime _taskDate = DateTime.Today;
    [ObservableProperty] private string _taskStartTime = "09:00";
    [ObservableProperty] private PriorityLevel _taskPriority = PriorityLevel.Medium;
    [ObservableProperty] private TaskRecurrence _taskRecurrence = TaskRecurrence.None;
    [ObservableProperty] private Guid? _taskLinkedAssignmentId;

    // Note modal
    [ObservableProperty] private bool _isNoteModalOpen;
    [ObservableProperty] private Guid? _editNoteId;
    [ObservableProperty] private string _noteTitle = string.Empty;
    [ObservableProperty] private string _noteContent = string.Empty;
    [ObservableProperty] private Guid? _noteCourseId;
    [ObservableProperty] private bool _noteIsPinned;
    [ObservableProperty] private string _noteTags = string.Empty;

    // Habit & Reminder inputs
    [ObservableProperty] private string _newHabitTitle = string.Empty;
    [ObservableProperty] private string _newReminderTitle = string.Empty;
    [ObservableProperty] private DateTime _newReminderTime = DateTime.Now.AddHours(2);

    public ObservableCollection<PlannerTaskDto> Tasks { get; } = [];
    public ObservableCollection<PlannerTaskDto> SelectedDateTasks { get; } = [];
    public ObservableCollection<Note> Notes { get; } = [];
    public ObservableCollection<HabitSummaryDto> Habits { get; } = [];
    public ObservableCollection<Reminder> Reminders { get; } = [];
    public ObservableCollection<CourseSummaryDto> Courses { get; } = [];
    public ObservableCollection<AssignmentDto> Assignments { get; } = [];

    public IReadOnlyList<string> TaskCategories { get; } = ["Academic", "Work", "Health", "Personal", "Finance"];
    public IReadOnlyList<PriorityLevel> Priorities { get; } = Enum.GetValues<PriorityLevel>();
    public IReadOnlyList<TaskRecurrence> Recurrences { get; } = Enum.GetValues<TaskRecurrence>();

    public PlannerViewModel(IServiceScopeFactory scopeFactory, ILogger<PlannerViewModel> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
    }

    public void SetSection(AppRoute route)
    {
        SelectedTabIndex = route switch
        {
            AppRoute.PlannerCalendar => 0,
            AppRoute.PlannerTasks => 1,
            AppRoute.PlannerNotes => 2,
            AppRoute.PlannerHabits => 3,
            _ => 1
        };
    }

    partial void OnSelectedCalendarDateChanged(DateTime value) => FilterCalendarTasks();

    public override Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            var academic = scope.ServiceProvider.GetRequiredService<AcademicService>();

            var tasks = await planner.GetTasksAsync();
            Tasks.Clear();
            foreach (var t in tasks) Tasks.Add(t);
            FilterCalendarTasks();

            var notes = await planner.GetNotesAsync(search: NoteSearchQuery);
            Notes.Clear();
            foreach (var n in notes) Notes.Add(n);

            var habits = await planner.GetHabitsSummaryAsync();
            Habits.Clear();
            foreach (var h in habits) Habits.Add(h);

            var reminders = await planner.GetRemindersAsync();
            Reminders.Clear();
            foreach (var r in reminders) Reminders.Add(r);

            var courses = await academic.GetCoursesAsync(includeArchived: false);
            Courses.Clear();
            foreach (var c in courses) Courses.Add(c);

            var assignments = await academic.GetAssignmentsAsync(includeArchived: false);
            Assignments.Clear();
            foreach (var a in assignments.Where(x => x.EffectiveStatus is not (AssignmentStatus.Completed or AssignmentStatus.Submitted)))
                Assignments.Add(a);
        });
    }

    private void FilterCalendarTasks()
    {
        var day = DateOnly.FromDateTime(SelectedCalendarDate);
        SelectedDateTasks.Clear();
        foreach (var t in Tasks.Where(x => x.ScheduledDate == day))
        {
            SelectedDateTasks.Add(t);
        }
    }

    [RelayCommand]
    private void OpenNewTask()
    {
        EditTaskId = null;
        TaskTitle = string.Empty;
        TaskDescription = string.Empty;
        TaskCategory = "Personal";
        TaskDate = SelectedCalendarDate;
        TaskStartTime = "09:00";
        TaskPriority = PriorityLevel.Medium;
        TaskRecurrence = TaskRecurrence.None;
        TaskLinkedAssignmentId = null;
        IsTaskModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveTaskAsync()
    {
        await RunSafeAsync(async () =>
        {
            TimeOnly? parsedTime = TimeOnly.TryParse(TaskStartTime, out var t) ? t : null;
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.SaveTaskAsync(new SavePlannerTaskRequest(
                EditTaskId,
                TaskTitle,
                TaskDescription,
                TaskCategory,
                DateOnly.FromDateTime(TaskDate),
                parsedTime,
                null,
                TaskPriority,
                TaskRecurrence,
                TaskLinkedAssignmentId,
                null,
                TaskCategory switch
                {
                    "Academic" => "#A8C7FA",
                    "Health" => "#97D8C8",
                    _ => "#E6927E"
                }));
            IsTaskModalOpen = false;
        }, "Task saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ToggleTaskAsync(PlannerTaskDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.ToggleTaskCompletionAsync(dto.Id);
        });
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteTaskAsync(PlannerTaskDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.DeleteTaskAsync(dto.Id);
        }, "Task deleted.");
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenNewNote()
    {
        EditNoteId = null;
        NoteTitle = string.Empty;
        NoteContent = string.Empty;
        NoteCourseId = null;
        NoteIsPinned = false;
        NoteTags = string.Empty;
        IsNoteModalOpen = true;
    }

    [RelayCommand]
    private void OpenEditNote(Note note)
    {
        EditNoteId = note.Id;
        NoteTitle = note.Title;
        NoteContent = note.Content;
        NoteCourseId = note.CourseId;
        NoteIsPinned = note.IsPinned;
        NoteTags = note.TagsCsv ?? string.Empty;
        IsNoteModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveNoteAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.SaveNoteAsync(EditNoteId, NoteTitle, NoteContent, NoteCourseId, NoteIsPinned, NoteTags, "#97D8C8");
            IsNoteModalOpen = false;
        }, "Note saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteNoteAsync(Note note)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.DeleteNoteAsync(note.Id);
        }, "Note deleted.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task AddHabitAsync()
    {
        if (string.IsNullOrWhiteSpace(NewHabitTitle)) return;
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.SaveHabitAsync(null, NewHabitTitle, null, HabitFrequency.Daily, "#97D8C8");
            NewHabitTitle = string.Empty;
        }, "Habit added.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ToggleHabitTodayAsync(HabitSummaryDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.ToggleHabitForDateAsync(dto.Id, DateOnly.FromDateTime(DateTime.Now));
        });
        await LoadAsync();
    }

    [RelayCommand]
    private async Task AddReminderAsync()
    {
        if (string.IsNullOrWhiteSpace(NewReminderTitle)) return;
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.SaveReminderAsync(null, NewReminderTitle, null, NewReminderTime);
            NewReminderTitle = string.Empty;
        }, "Reminder scheduled.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DismissReminderAsync(Reminder r)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.DismissReminderAsync(r.Id);
        });
        await LoadAsync();
    }

    [RelayCommand]
    private void CloseModals()
    {
        IsTaskModalOpen = false;
        IsNoteModalOpen = false;
    }
}
