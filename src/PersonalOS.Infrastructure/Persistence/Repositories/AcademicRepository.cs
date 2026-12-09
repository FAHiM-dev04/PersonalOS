using Microsoft.EntityFrameworkCore;
using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Domain.Entities.Academic;

namespace PersonalOS.Infrastructure.Persistence.Repositories;

public sealed class AcademicRepository : IAcademicRepository
{
    private readonly ApplicationDbContext _db;

    public AcademicRepository(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<Semester>> GetSemestersAsync(bool includeArchived = false, CancellationToken ct = default)
    {
        var query = _db.Semesters.AsQueryable();
        if (!includeArchived) query = query.Where(s => !s.IsArchived);
        return await query.OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync(ct);
    }

    public async Task<Semester?> GetSemesterByIdAsync(Guid id, bool includeCourses = false, CancellationToken ct = default)
    {
        var query = _db.Semesters.AsQueryable();
        if (includeCourses) query = query.Include(s => s.Courses);
        return await query.FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task AddSemesterAsync(Semester semester, CancellationToken ct = default) =>
        await _db.Semesters.AddAsync(semester, ct);

    public async Task<IReadOnlyList<Course>> GetCoursesAsync(Guid? semesterId = null, bool includeArchived = false, CancellationToken ct = default)
    {
        var query = _db.Courses.AsQueryable();
        if (semesterId.HasValue) query = query.Where(c => c.SemesterId == semesterId.Value);
        if (!includeArchived) query = query.Where(c => !c.IsArchived);
        return await query.OrderBy(c => c.Code).ToListAsync(ct);
    }

    public async Task<Course?> GetCourseByIdAsync(Guid id, bool includeDetails = false, CancellationToken ct = default)
    {
        var query = _db.Courses.AsQueryable();
        if (includeDetails)
        {
            query = query
                .Include(c => c.Assignments)
                .Include(c => c.Examinations)
                .Include(c => c.Resources)
                .Include(c => c.StudySessions);
        }

        return await query.FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task AddCourseAsync(Course course, CancellationToken ct = default) =>
        await _db.Courses.AddAsync(course, ct);

    public async Task AddCourseResourceAsync(CourseResource resource, CancellationToken ct = default) =>
        await _db.CourseResources.AddAsync(resource, ct);

    public async Task<CourseResource?> GetCourseResourceByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.CourseResources.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<Assignment>> GetAssignmentsAsync(Guid? courseId = null, bool includeArchived = false, CancellationToken ct = default)
    {
        var query = _db.Assignments.AsQueryable();
        if (courseId.HasValue) query = query.Where(a => a.CourseId == courseId.Value);
        if (!includeArchived) query = query.Where(a => !a.IsArchived);
        return await query.OrderBy(a => a.DueDateUtc).ToListAsync(ct);
    }

    public async Task<Assignment?> GetAssignmentByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.Assignments.FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task AddAssignmentAsync(Assignment assignment, CancellationToken ct = default) =>
        await _db.Assignments.AddAsync(assignment, ct);

    public async Task<IReadOnlyList<Examination>> GetExaminationsAsync(Guid? courseId = null, CancellationToken ct = default)
    {
        var query = _db.Examinations.AsQueryable();
        if (courseId.HasValue) query = query.Where(e => e.CourseId == courseId.Value);
        return await query.OrderBy(e => e.ExamDateUtc).ToListAsync(ct);
    }

    public async Task<Examination?> GetExaminationByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.Examinations.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task AddExaminationAsync(Examination examination, CancellationToken ct = default) =>
        await _db.Examinations.AddAsync(examination, ct);
}
