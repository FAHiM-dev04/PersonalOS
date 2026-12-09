using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Academic;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.Services;

public sealed class AcademicService
{
    private readonly IAcademicRepository _academicRepo;
    private readonly IStudyRepository _studyRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public AcademicService(
        IAcademicRepository academicRepo,
        IStudyRepository studyRepo,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _academicRepo = academicRepo;
        _studyRepo = studyRepo;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<IReadOnlyList<SemesterDto>> GetSemestersAsync(bool includeArchived = false, CancellationToken ct = default)
    {
        var semesters = await _academicRepo.GetSemestersAsync(includeArchived, ct);
        var courses = await _academicRepo.GetCoursesAsync(includeArchived: true, ct: ct);

        return semesters.Select(s => new SemesterDto(
            s.Id,
            s.Name,
            s.Code,
            s.StartDate,
            s.EndDate,
            s.IsCurrent,
            s.IsArchived,
            s.Notes,
            courses.Count(c => c.SemesterId == s.Id)))
            .ToList();
    }

    public async Task<Semester> SaveSemesterAsync(SaveSemesterRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new DomainException("Semester name is required.");

        return await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            if (request.IsCurrent)
            {
                var existing = await _academicRepo.GetSemestersAsync(includeArchived: true, token);
                foreach (var other in existing.Where(x => x.IsCurrent && x.Id != request.Id))
                {
                    other.IsCurrent = false;
                    other.Touch(_clock.UtcNow);
                }
            }

            Semester entity;
            if (request.Id.HasValue && request.Id.Value != Guid.Empty)
            {
                entity = await _academicRepo.GetSemesterByIdAsync(request.Id.Value, ct: token)
                    ?? throw new DomainException("Semester not found.");
            }
            else
            {
                entity = new Semester();
                await _academicRepo.AddSemesterAsync(entity, token);
            }

            entity.Name = request.Name.Trim();
            entity.Code = request.Code.Trim();
            entity.StartDate = request.StartDate;
            entity.EndDate = request.EndDate;
            entity.IsCurrent = request.IsCurrent;
            entity.IsArchived = request.IsArchived;
            entity.Notes = request.Notes?.Trim();
            entity.ValidateDates();
            entity.Touch(_clock.UtcNow);

            await _unitOfWork.SaveChangesAsync(token);
            return entity;
        }, ct);
    }

    public async Task DeleteSemesterAsync(Guid id, CancellationToken ct = default)
    {
        var semester = await _academicRepo.GetSemesterByIdAsync(id, includeCourses: true, ct)
            ?? throw new DomainException("Semester not found.");

        if (semester.HasActiveDependencies())
        {
            var remaining = semester.Courses.Where(c => !c.IsDeleted).ToList();
            if (remaining.All(c => c.IsArchived))
            {
                throw new DomainException("This semester still contains archived course(s). Enable 'Show Archived' in the Courses tab to delete or restore them first.");
            }
            throw new DomainException("Cannot permanently delete a semester that contains courses. Delete its courses first or archive the semester.");
        }

        semester.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CourseSummaryDto>> GetCoursesAsync(Guid? semesterId = null, bool includeArchived = false, CancellationToken ct = default)
    {
        var courses = await _academicRepo.GetCoursesAsync(semesterId, includeArchived, ct);
        var semesters = await _academicRepo.GetSemestersAsync(includeArchived: true, ct);
        var assignments = await _academicRepo.GetAssignmentsAsync(includeArchived: false, ct: ct);
        var exams = await _academicRepo.GetExaminationsAsync(ct: ct);
        var sessions = await _studyRepo.GetSessionsAsync(ct: ct);

        var semesterLookup = semesters.ToDictionary(s => s.Id, s => s.Name);

        return courses.Select(c =>
        {
            var courseAssignments = assignments.Where(a => a.CourseId == c.Id).ToList();
            var completedCount = courseAssignments.Count(a => a.Status is AssignmentStatus.Completed or AssignmentStatus.Submitted);
            var progress = courseAssignments.Count == 0
                ? 0
                : (int)Math.Round(courseAssignments.Average(a =>
                    a.Status is AssignmentStatus.Completed or AssignmentStatus.Submitted
                        ? 100
                        : Math.Clamp(a.CompletionPercentage, 0, 100)), MidpointRounding.AwayFromZero);

            var studyHours = Math.Round(
                sessions.Where(s => s.CourseId == c.Id && s.Status != StudySessionStatus.Discarded)
                    .Sum(s => s.ActiveSeconds) / 3600.0, 1);

            var upcomingExams = exams.Count(e => e.CourseId == c.Id && !e.IsCompleted && e.ExamDateUtc >= _clock.UtcNow);

            return new CourseSummaryDto(
                c.Id,
                c.SemesterId,
                semesterLookup.GetValueOrDefault(c.SemesterId, "General"),
                c.Code,
                c.Name,
                c.Credit,
                c.Instructor,
                c.Description,
                c.StartDate,
                c.EndDate,
                c.ColorHex,
                c.IsArchived,
                progress,
                studyHours,
                courseAssignments.Count,
                completedCount,
                upcomingExams);
        }).ToList();
    }

    public async Task<Course> SaveCourseAsync(SaveCourseRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
            throw new DomainException("Course code and name are required.");

        if (request.Credit < 0m)
            throw new DomainException("Course credit cannot be negative.");

        Course entity;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await _academicRepo.GetCourseByIdAsync(request.Id.Value, ct: ct)
                ?? throw new DomainException("Course not found.");
        }
        else
        {
            entity = new Course();
            await _academicRepo.AddCourseAsync(entity, ct);
        }

        entity.SemesterId = request.SemesterId;
        entity.Code = request.Code.Trim().ToUpperInvariant();
        entity.Name = request.Name.Trim();
        entity.Credit = request.Credit;
        entity.Instructor = request.Instructor?.Trim();
        entity.Description = request.Description?.Trim();
        entity.StartDate = request.StartDate;
        entity.EndDate = request.EndDate;
        entity.ColorHex = string.IsNullOrWhiteSpace(request.ColorHex) ? "#E6927E" : request.ColorHex.Trim();
        entity.IsArchived = request.IsArchived;
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task ArchiveCourseAsync(Guid id, bool archive = true, CancellationToken ct = default)
    {
        var course = await _academicRepo.GetCourseByIdAsync(id, ct: ct)
            ?? throw new DomainException("Course not found.");
        course.IsArchived = archive;
        course.Touch(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task DeleteCourseSafelyAsync(Guid id, CancellationToken ct = default)
    {
        var course = await _academicRepo.GetCourseByIdAsync(id, includeDetails: true, ct)
            ?? throw new DomainException("Course not found.");

        if (course.HasDependentHistory())
        {
            throw new DomainException("Cannot delete a course that has assignments, examinations, or study sessions. Archive it instead to preserve academic history.");
        }

        course.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CourseResource>> GetCourseResourcesAsync(Guid courseId, CancellationToken ct = default)
    {
        var course = await _academicRepo.GetCourseByIdAsync(courseId, includeDetails: true, ct);
        return course?.Resources.Where(r => !r.IsDeleted).ToList() ?? [];
    }

    public async Task<CourseResource> AddCourseResourceAsync(Guid courseId, string title, string resourceType, string pathOrUrl, string? notes, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(pathOrUrl))
            throw new DomainException("Resource title and path/URL are required.");

        var resource = new CourseResource
        {
            CourseId = courseId,
            Title = title.Trim(),
            ResourceType = resourceType.Trim(),
            FilePathOrUrl = pathOrUrl.Trim(),
            Notes = notes?.Trim()
        };

        await _academicRepo.AddCourseResourceAsync(resource, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return resource;
    }

    public async Task DeleteCourseResourceAsync(Guid resourceId, CancellationToken ct = default)
    {
        var res = await _academicRepo.GetCourseResourceByIdAsync(resourceId, ct)
            ?? throw new DomainException("Resource not found.");
        res.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AssignmentDto>> GetAssignmentsAsync(Guid? courseId = null, bool includeArchived = false, CancellationToken ct = default)
    {
        var assignments = await _academicRepo.GetAssignmentsAsync(courseId, includeArchived, ct);
        var courses = await _academicRepo.GetCoursesAsync(includeArchived: true, ct: ct);
        var courseLookup = courses.ToDictionary(c => c.Id);
        var utcNow = _clock.UtcNow;

        return assignments
            .Select(a =>
            {
                var course = a.CourseId.HasValue ? courseLookup.GetValueOrDefault(a.CourseId.Value) : null;
                var effectiveStatus = a.EvaluateEffectiveStatus(utcNow);
                return new AssignmentDto(
                    a.Id,
                    a.CourseId,
                    course?.Code ?? "GEN",
                    course?.Name ?? "General",
                    course?.ColorHex ?? "#A8C7FA",
                    a.Title,
                    a.Description,
                    a.Type,
                    _clock.ToLocal(a.AssignedDateUtc),
                    _clock.ToLocal(a.DueDateUtc),
                    a.Priority,
                    effectiveStatus,
                    a.EstimatedHours,
                    a.ActualHours,
                    a.CompletionPercentage,
                    a.SubmittedAtUtc.HasValue ? _clock.ToLocal(a.SubmittedAtUtc.Value) : null,
                    a.AttachmentPath,
                    a.Notes,
                    a.IsArchived);
            })
            .OrderBy(a => a.EffectiveStatus is AssignmentStatus.Completed or AssignmentStatus.Submitted)
            .ThenBy(a => a.DueDateLocal)
            .ThenByDescending(a => a.Priority)
            .ToList();
    }

    public async Task<Assignment> SaveAssignmentAsync(SaveAssignmentRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new DomainException("Assignment title is required.");
        if (request.EstimatedHours < 0m || request.ActualHours < 0m)
            throw new DomainException("Hours cannot be negative.");

        Assignment entity;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await _academicRepo.GetAssignmentByIdAsync(request.Id.Value, ct)
                ?? throw new DomainException("Assignment not found.");
        }
        else
        {
            entity = new Assignment
            {
                AssignedDateUtc = _clock.UtcNow
            };
            await _academicRepo.AddAssignmentAsync(entity, ct);
        }

        entity.CourseId = request.CourseId;
        entity.Title = request.Title.Trim();
        entity.Description = request.Description?.Trim();
        entity.Type = request.Type;
        entity.DueDateUtc = _clock.ToUtc(request.DueDateLocal);
        entity.Priority = request.Priority;
        entity.EstimatedHours = request.EstimatedHours;
        entity.ActualHours = request.ActualHours;
        entity.AttachmentPath = request.AttachmentPath?.Trim();
        entity.Notes = request.Notes?.Trim();

        if (request.Status == AssignmentStatus.Submitted)
        {
            entity.MarkSubmitted(_clock.UtcNow);
        }
        else if (request.Status == AssignmentStatus.Completed)
        {
            entity.MarkCompleted(_clock.UtcNow);
        }
        else
        {
            entity.Status = request.Status;
            entity.UpdateProgress(Math.Clamp(request.CompletionPercentage, 0, 100), _clock.UtcNow);
            entity.RefreshOverdueStatus(_clock.UtcNow);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task UpdateAssignmentStatusAsync(Guid id, AssignmentStatus status, CancellationToken ct = default)
    {
        var entity = await _academicRepo.GetAssignmentByIdAsync(id, ct)
            ?? throw new DomainException("Assignment not found.");

        if (status == AssignmentStatus.Submitted)
        {
            entity.MarkSubmitted(_clock.UtcNow);
        }
        else if (status == AssignmentStatus.Completed)
        {
            entity.MarkCompleted(_clock.UtcNow);
        }
        else
        {
            entity.Status = status;
            entity.CompletedAtUtc = null;
            entity.SubmittedAtUtc = null;
            if (entity.CompletionPercentage == 100) entity.CompletionPercentage = 50;
            entity.RefreshOverdueStatus(_clock.UtcNow);
        }

        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task DeleteOrArchiveAssignmentAsync(Guid id, bool archiveOnly = true, CancellationToken ct = default)
    {
        var entity = await _academicRepo.GetAssignmentByIdAsync(id, ct)
            ?? throw new DomainException("Assignment not found.");

        if (archiveOnly)
        {
            entity.IsArchived = true;
            entity.Touch(_clock.UtcNow);
        }
        else
        {
            entity.MarkDeleted(_clock.UtcNow);
        }

        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ExaminationDto>> GetExaminationsAsync(Guid? courseId = null, CancellationToken ct = default)
    {
        var exams = await _academicRepo.GetExaminationsAsync(courseId, ct);
        var courses = await _academicRepo.GetCoursesAsync(includeArchived: true, ct: ct);
        var lookup = courses.ToDictionary(c => c.Id);

        return exams
            .Select(e =>
            {
                var course = lookup.GetValueOrDefault(e.CourseId);
                return new ExaminationDto(
                    e.Id,
                    e.CourseId,
                    course?.Code ?? "COURSE",
                    course?.Name ?? "Course",
                    course?.ColorHex ?? "#E6927E",
                    e.Title,
                    e.Type,
                    _clock.ToLocal(e.ExamDateUtc),
                    e.DurationMinutes,
                    e.Location,
                    e.SyllabusNotes,
                    e.TotalMarks,
                    e.ObtainedMarks,
                    e.IsCompleted);
            })
            .OrderBy(e => e.IsCompleted)
            .ThenBy(e => e.ExamDateLocal)
            .ToList();
    }

    public async Task<Examination> SaveExaminationAsync(SaveExaminationRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new DomainException("Examination title is required.");

        Examination entity;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await _academicRepo.GetExaminationByIdAsync(request.Id.Value, ct)
                ?? throw new DomainException("Examination not found.");
        }
        else
        {
            entity = new Examination();
            await _academicRepo.AddExaminationAsync(entity, ct);
        }

        entity.CourseId = request.CourseId;
        entity.Title = request.Title.Trim();
        entity.Type = request.Type;
        entity.ExamDateUtc = _clock.ToUtc(request.ExamDateLocal);
        entity.DurationMinutes = request.DurationMinutes;
        entity.Location = request.Location?.Trim();
        entity.SyllabusNotes = request.SyllabusNotes?.Trim();
        entity.TotalMarks = request.TotalMarks;
        entity.ObtainedMarks = request.ObtainedMarks;
        entity.IsCompleted = request.IsCompleted;
        entity.Validate();
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task DeleteExaminationAsync(Guid id, CancellationToken ct = default)
    {
        var exam = await _academicRepo.GetExaminationByIdAsync(id, ct)
            ?? throw new DomainException("Examination not found.");
        exam.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
