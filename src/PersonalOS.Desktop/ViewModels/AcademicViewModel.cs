using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.DTOs;
using PersonalOS.Application.Services;
using PersonalOS.Domain.Entities.Academic;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Desktop.ViewModels;

public partial class AcademicViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;

    [ObservableProperty] private int _selectedTabIndex; // 0=Semesters, 1=Courses, 2=Assignments, 3=Exams
    [ObservableProperty] private string _assignmentFilterMode = "Upcoming"; // Upcoming, Overdue, Completed, All
    [ObservableProperty] private Guid? _filterCourseId;
    [ObservableProperty] private bool _showArchivedCourses;

    partial void OnShowArchivedCoursesChanged(bool value) => _ = LoadAsync();

    // Semester editor
    [ObservableProperty] private Guid? _editSemesterId;
    [ObservableProperty] private string _semesterName = string.Empty;
    [ObservableProperty] private string _semesterCode = string.Empty;
    [ObservableProperty] private DateTime _semesterStart = DateTime.Today;
    [ObservableProperty] private DateTime _semesterEnd = DateTime.Today.AddMonths(4);
    [ObservableProperty] private bool _semesterIsCurrent = true;
    [ObservableProperty] private string _semesterNotes = string.Empty;
    [ObservableProperty] private bool _isSemesterModalOpen;

    // Course editor & resources
    [ObservableProperty] private Guid? _editCourseId;
    [ObservableProperty] private Guid? _courseSemesterId;
    [ObservableProperty] private string _courseCode = string.Empty;
    [ObservableProperty] private string _courseName = string.Empty;
    [ObservableProperty] private decimal _courseCredit = 3.0m;
    [ObservableProperty] private string _courseInstructor = string.Empty;
    [ObservableProperty] private string _courseDescription = string.Empty;
    [ObservableProperty] private string _courseColorHex = "#E6927E";
    [ObservableProperty] private bool _isCourseModalOpen;
    [ObservableProperty] private CourseSummaryDto? _selectedCourseForResources;
    [ObservableProperty] private string _resourceTitle = string.Empty;
    [ObservableProperty] private string _resourceType = "Link";
    [ObservableProperty] private string _resourcePathOrUrl = string.Empty;

    // Assignment editor
    [ObservableProperty] private Guid? _editAssignmentId;
    [ObservableProperty] private Guid? _assignmentCourseId;
    [ObservableProperty] private string _assignmentTitle = string.Empty;
    [ObservableProperty] private string _assignmentDescription = string.Empty;
    [ObservableProperty] private AssignmentType _assignmentType = AssignmentType.Homework;
    [ObservableProperty] private DateTime _assignmentDueDate = DateTime.Today.AddDays(3).AddHours(23);
    [ObservableProperty] private PriorityLevel _assignmentPriority = PriorityLevel.Medium;
    [ObservableProperty] private AssignmentStatus _assignmentStatus = AssignmentStatus.NotStarted;
    [ObservableProperty] private decimal _assignmentEstimatedHours = 4m;
    [ObservableProperty] private decimal _assignmentActualHours;
    [ObservableProperty] private int _assignmentCompletionPct;
    [ObservableProperty] private string _assignmentAttachmentPath = string.Empty;
    [ObservableProperty] private string _assignmentNotes = string.Empty;
    [ObservableProperty] private bool _isAssignmentModalOpen;

    // Exam editor
    [ObservableProperty] private Guid? _editExamId;
    [ObservableProperty] private Guid? _examCourseId;
    [ObservableProperty] private string _examTitle = string.Empty;
    [ObservableProperty] private ExaminationType _examType = ExaminationType.Midterm;
    [ObservableProperty] private DateTime _examDate = DateTime.Today.AddDays(14).AddHours(10);
    [ObservableProperty] private int _examDurationMinutes = 90;
    [ObservableProperty] private string _examLocation = string.Empty;
    [ObservableProperty] private string _examSyllabus = string.Empty;
    [ObservableProperty] private decimal? _examTotalMarks = 100m;
    [ObservableProperty] private decimal? _examObtainedMarks;
    [ObservableProperty] private bool _examIsCompleted;
    [ObservableProperty] private bool _isExamModalOpen;

    public ObservableCollection<SemesterDto> Semesters { get; } = [];
    public ObservableCollection<CourseSummaryDto> Courses { get; } = [];
    public ObservableCollection<CourseResource> SelectedCourseResources { get; } = [];
    public ObservableCollection<AssignmentDto> Assignments { get; } = [];
    public ObservableCollection<ExaminationDto> Examinations { get; } = [];

    public IReadOnlyList<string> CoursePalette { get; } = ["#E6927E", "#97D8C8", "#A8C7FA", "#F59E0B", "#C084FC", "#60A5FA"];
    public IReadOnlyList<AssignmentType> AssignmentTypes { get; } = Enum.GetValues<AssignmentType>();
    public IReadOnlyList<PriorityLevel> PriorityLevels { get; } = Enum.GetValues<PriorityLevel>();
    public IReadOnlyList<AssignmentStatus> AssignmentStatuses { get; } = Enum.GetValues<AssignmentStatus>();
    public IReadOnlyList<ExaminationType> ExaminationTypes { get; } = Enum.GetValues<ExaminationType>();

    public AcademicViewModel(IServiceScopeFactory scopeFactory, ILogger<AcademicViewModel> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
    }

    public void SetSection(AppRoute route)
    {
        SelectedTabIndex = route switch
        {
            AppRoute.AcademicSemesters => 0,
            AppRoute.AcademicCourses => 1,
            AppRoute.AcademicAssignments => 2,
            AppRoute.AcademicExaminations => 3,
            _ => 1
        };
    }

    public override Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();

            var semesters = await svc.GetSemestersAsync(includeArchived: true);
            Semesters.Clear();
            foreach (var s in semesters) Semesters.Add(s);

            var courses = await svc.GetCoursesAsync(includeArchived: ShowArchivedCourses);
            Courses.Clear();
            foreach (var c in courses) Courses.Add(c);

            var allAssignments = await svc.GetAssignmentsAsync(FilterCourseId, includeArchived: false);
            var filteredAssignments = AssignmentFilterMode switch
            {
                "Upcoming" => allAssignments.Where(a => a.EffectiveStatus is AssignmentStatus.NotStarted or AssignmentStatus.InProgress),
                "Overdue" => allAssignments.Where(a => a.EffectiveStatus == AssignmentStatus.Overdue),
                "Completed" => allAssignments.Where(a => a.EffectiveStatus is AssignmentStatus.Completed or AssignmentStatus.Submitted),
                _ => allAssignments
            };
            Assignments.Clear();
            foreach (var a in filteredAssignments) Assignments.Add(a);

            var exams = await svc.GetExaminationsAsync();
            Examinations.Clear();
            foreach (var e in exams) Examinations.Add(e);

            if (SelectedCourseForResources is not null)
            {
                await LoadResourcesForCourseAsync(SelectedCourseForResources.Id);
            }
        });
    }

    [RelayCommand]
    private async Task SelectAssignmentFilterAsync(string mode)
    {
        AssignmentFilterMode = mode;
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenNewSemester()
    {
        EditSemesterId = null;
        SemesterName = string.Empty;
        SemesterCode = string.Empty;
        SemesterStart = DateTime.Today;
        SemesterEnd = DateTime.Today.AddMonths(4);
        SemesterIsCurrent = Semesters.Count == 0;
        SemesterNotes = string.Empty;
        IsSemesterModalOpen = true;
    }

    [RelayCommand]
    private void OpenEditSemester(SemesterDto dto)
    {
        EditSemesterId = dto.Id;
        SemesterName = dto.Name;
        SemesterCode = dto.Code;
        SemesterStart = dto.StartDate.ToDateTime(TimeOnly.MinValue);
        SemesterEnd = dto.EndDate.ToDateTime(TimeOnly.MinValue);
        SemesterIsCurrent = dto.IsCurrent;
        SemesterNotes = dto.Notes ?? string.Empty;
        IsSemesterModalOpen = true;
    }

    [RelayCommand]
    private void CloseModals()
    {
        IsSemesterModalOpen = false;
        IsCourseModalOpen = false;
        IsAssignmentModalOpen = false;
        IsExamModalOpen = false;
    }

    [RelayCommand]
    private async Task SaveSemesterAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.SaveSemesterAsync(new SaveSemesterRequest(
                EditSemesterId,
                SemesterName,
                SemesterCode,
                DateOnly.FromDateTime(SemesterStart),
                DateOnly.FromDateTime(SemesterEnd),
                SemesterIsCurrent,
                false,
                SemesterNotes));
            IsSemesterModalOpen = false;
        }, "Semester saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteSemesterAsync(SemesterDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.DeleteSemesterAsync(dto.Id);
        }, "Semester removed.");
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenNewCourse()
    {
        if (Semesters.Count == 0)
        {
            ErrorMessage = "Create a semester first before adding a course.";
            return;
        }

        EditCourseId = null;
        CourseSemesterId = Semesters.FirstOrDefault(s => s.IsCurrent)?.Id ?? Semesters.First().Id;
        CourseCode = string.Empty;
        CourseName = string.Empty;
        CourseCredit = 3.0m;
        CourseInstructor = string.Empty;
        CourseDescription = string.Empty;
        CourseColorHex = "#E6927E";
        IsCourseModalOpen = true;
    }

    [RelayCommand]
    private void OpenEditCourse(CourseSummaryDto dto)
    {
        EditCourseId = dto.Id;
        CourseSemesterId = dto.SemesterId;
        CourseCode = dto.Code;
        CourseName = dto.Name;
        CourseCredit = dto.Credit;
        CourseInstructor = dto.Instructor ?? string.Empty;
        CourseDescription = dto.Description ?? string.Empty;
        CourseColorHex = dto.ColorHex;
        IsCourseModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveCourseAsync()
    {
        if (!CourseSemesterId.HasValue)
        {
            ErrorMessage = "Please select a semester.";
            return;
        }

        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.SaveCourseAsync(new SaveCourseRequest(
                EditCourseId,
                CourseSemesterId.Value,
                CourseCode,
                CourseName,
                CourseCredit,
                CourseInstructor,
                CourseDescription,
                null,
                null,
                CourseColorHex,
                false));
            IsCourseModalOpen = false;
        }, "Course saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ArchiveCourseAsync(CourseSummaryDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.ArchiveCourseAsync(dto.Id, !dto.IsArchived);
        }, dto.IsArchived ? "Course restored." : "Course archived.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteCourseAsync(CourseSummaryDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.DeleteCourseSafelyAsync(dto.Id);
            if (SelectedCourseForResources?.Id == dto.Id)
            {
                SelectedCourseForResources = null;
                SelectedCourseResources.Clear();
            }
        }, "Course deleted.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SelectCourseForResourcesAsync(CourseSummaryDto dto)
    {
        SelectedCourseForResources = dto;
        await LoadResourcesForCourseAsync(dto.Id);
    }

    private async Task LoadResourcesForCourseAsync(Guid courseId)
    {
        using var scope = _scopeFactory.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
        var items = await svc.GetCourseResourcesAsync(courseId);
        SelectedCourseResources.Clear();
        foreach (var r in items) SelectedCourseResources.Add(r);
    }

    [RelayCommand]
    private async Task AddCourseResourceAsync()
    {
        if (SelectedCourseForResources is null) return;
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.AddCourseResourceAsync(SelectedCourseForResources.Id, ResourceTitle, ResourceType, ResourcePathOrUrl, null);
            ResourceTitle = string.Empty;
            ResourcePathOrUrl = string.Empty;
            await LoadResourcesForCourseAsync(SelectedCourseForResources.Id);
        }, "Resource attached.");
    }

    [RelayCommand]
    private void OpenNewAssignment()
    {
        EditAssignmentId = null;
        AssignmentCourseId = Courses.FirstOrDefault()?.Id;
        AssignmentTitle = string.Empty;
        AssignmentDescription = string.Empty;
        AssignmentType = AssignmentType.Homework;
        AssignmentDueDate = DateTime.Today.AddDays(3).AddHours(23).AddMinutes(59);
        AssignmentPriority = PriorityLevel.Medium;
        AssignmentStatus = AssignmentStatus.NotStarted;
        AssignmentEstimatedHours = 4m;
        AssignmentActualHours = 0m;
        AssignmentCompletionPct = 0;
        AssignmentAttachmentPath = string.Empty;
        AssignmentNotes = string.Empty;
        IsAssignmentModalOpen = true;
    }

    [RelayCommand]
    private void OpenEditAssignment(AssignmentDto dto)
    {
        EditAssignmentId = dto.Id;
        AssignmentCourseId = dto.CourseId;
        AssignmentTitle = dto.Title;
        AssignmentDescription = dto.Description ?? string.Empty;
        AssignmentType = dto.Type;
        AssignmentDueDate = dto.DueDateLocal;
        AssignmentPriority = dto.Priority;
        AssignmentStatus = dto.EffectiveStatus;
        AssignmentEstimatedHours = dto.EstimatedHours;
        AssignmentActualHours = dto.ActualHours;
        AssignmentCompletionPct = dto.CompletionPercentage;
        AssignmentAttachmentPath = dto.AttachmentPath ?? string.Empty;
        AssignmentNotes = dto.Notes ?? string.Empty;
        IsAssignmentModalOpen = true;
    }

    [RelayCommand]
    private async Task BrowseAssignmentAttachmentAsync()
    {
        var dlg = new OpenFileDialog { Title = "Select Assignment Attachment" };
        if (dlg.ShowDialog() == true)
        {
            using var scope = _scopeFactory.CreateScope();
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
            AssignmentAttachmentPath = await storage.CopyAttachmentAsync(dlg.FileName, "Assignments");
        }
    }

    [RelayCommand]
    private async Task SaveAssignmentAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.SaveAssignmentAsync(new SaveAssignmentRequest(
                EditAssignmentId,
                AssignmentCourseId,
                AssignmentTitle,
                AssignmentDescription,
                AssignmentType,
                AssignmentDueDate,
                AssignmentPriority,
                AssignmentStatus,
                AssignmentEstimatedHours,
                AssignmentActualHours,
                AssignmentCompletionPct,
                AssignmentAttachmentPath,
                AssignmentNotes));
            IsAssignmentModalOpen = false;
        }, "Assignment saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task MarkAssignmentSubmittedAsync(AssignmentDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.UpdateAssignmentStatusAsync(dto.Id, AssignmentStatus.Submitted);
        }, "Marked as submitted.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ArchiveAssignmentAsync(AssignmentDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.DeleteOrArchiveAssignmentAsync(dto.Id, archiveOnly: true);
        }, "Assignment archived.");
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenNewExam()
    {
        if (Courses.Count == 0)
        {
            ErrorMessage = "Create a course first before scheduling an examination.";
            return;
        }

        EditExamId = null;
        ExamCourseId = Courses.First().Id;
        ExamTitle = string.Empty;
        ExamType = ExaminationType.Midterm;
        ExamDate = DateTime.Today.AddDays(14).AddHours(10);
        ExamDurationMinutes = 90;
        ExamLocation = string.Empty;
        ExamSyllabus = string.Empty;
        ExamTotalMarks = 100m;
        ExamObtainedMarks = null;
        ExamIsCompleted = false;
        IsExamModalOpen = true;
    }

    [RelayCommand]
    private void OpenEditExam(ExaminationDto dto)
    {
        EditExamId = dto.Id;
        ExamCourseId = dto.CourseId;
        ExamTitle = dto.Title;
        ExamType = dto.Type;
        ExamDate = dto.ExamDateLocal;
        ExamDurationMinutes = dto.DurationMinutes;
        ExamLocation = dto.Location ?? string.Empty;
        ExamSyllabus = dto.SyllabusNotes ?? string.Empty;
        ExamTotalMarks = dto.TotalMarks;
        ExamObtainedMarks = dto.ObtainedMarks;
        ExamIsCompleted = dto.IsCompleted;
        IsExamModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveExamAsync()
    {
        if (!ExamCourseId.HasValue)
        {
            ErrorMessage = "Please select a course.";
            return;
        }

        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.SaveExaminationAsync(new SaveExaminationRequest(
                EditExamId,
                ExamCourseId.Value,
                ExamTitle,
                ExamType,
                ExamDate,
                ExamDurationMinutes,
                ExamLocation,
                ExamSyllabus,
                ExamTotalMarks,
                ExamObtainedMarks,
                ExamIsCompleted));
            IsExamModalOpen = false;
        }, "Examination saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteExamAsync(ExaminationDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AcademicService>();
            await svc.DeleteExaminationAsync(dto.Id);
        }, "Examination deleted.");
        await LoadAsync();
    }
}
