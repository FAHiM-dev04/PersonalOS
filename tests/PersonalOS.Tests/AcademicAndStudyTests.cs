using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Academic;
using PersonalOS.Domain.Entities.Study;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Tests;

public sealed class AcademicAndStudyTests
{
    [Fact]
    public void AssignmentStatus_NeverMarksCompletedOrSubmittedAsOverdue()
    {
        var pastDue = new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);
        var now = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

        var inProgress = new Assignment { Title = "Lab 1", DueDateUtc = pastDue, Status = AssignmentStatus.InProgress };
        var completed = new Assignment { Title = "Lab 2", DueDateUtc = pastDue, Status = AssignmentStatus.Completed };
        var submitted = new Assignment { Title = "Lab 3", DueDateUtc = pastDue, Status = AssignmentStatus.Submitted };

        Assert.Equal(AssignmentStatus.Overdue, inProgress.EvaluateEffectiveStatus(now));
        Assert.Equal(AssignmentStatus.Completed, completed.EvaluateEffectiveStatus(now));
        Assert.Equal(AssignmentStatus.Submitted, submitted.EvaluateEffectiveStatus(now));
    }

    [Fact]
    public void StudySession_ExcludesIdleAndPausedTimeFromNetStudyDuration()
    {
        var session = new StudySession
        {
            Mode = StudySessionMode.Automatic,
            ActiveSeconds = 0,
            IdleSeconds = 0,
            PausedSeconds = 0
        };

        session.RecordActiveInterval(1800); // 30 min active
        session.RecordIdleInterval(600);    // 10 min idle
        session.RecordPausedInterval(300);  // 5 min paused

        Assert.Equal(TimeSpan.FromMinutes(30), session.NetStudyDuration);
        Assert.Equal(600, session.IdleSeconds);
        Assert.Equal(300, session.PausedSeconds);
    }

    [Fact]
    public async Task StudyAnalytics_CalculatesGoalsAndExcludesIdleSeconds()
    {
        await using var holder = new AsyncDisposableHarness();
        var h = holder.Harness;
        await h.InitializeAsync();

        var session = await h.StudyService.StartSessionAsync(null, null, StudySessionMode.Pomodoro, 25, 5, "Algorithms");
        await h.StudyService.CompleteSessionAsync(session.Id, activeSeconds: 3600, idleSeconds: 900, pausedSeconds: 120, pomodoroCyclesCompleted: 2, "Algorithms", false);

        var analytics = await h.StudyService.GetAnalyticsAsync();
        Assert.Equal(60, analytics.TodayMinutes);
        Assert.Equal(60, analytics.WeeklyMinutes);
        Assert.Equal(50.0m, analytics.DailyGoalPercent); // 60 / 120 min default goal
        Assert.Equal(1, analytics.CurrentStreakDays);
    }

    [Fact]
    public async Task SemesterAndCourse_PreventDeletionWhenDependentRecordsExist()
    {
        await using var holder = new AsyncDisposableHarness();
        var h = holder.Harness;
        await h.InitializeAsync();

        var sem = await h.AcademicService.SaveSemesterAsync(new SaveSemesterRequest(
            null, "Fall 2026", "F26", new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 31), true, false, null));

        var course = await h.AcademicService.SaveCourseAsync(new SaveCourseRequest(
            null, sem.Id, "CSE310", "Operating Systems", 3.0m, "Dr. Rahman", null, null, null, "#E6927E", false));

        await h.AcademicService.SaveAssignmentAsync(new SaveAssignmentRequest(
            null, course.Id, "Scheduler Project", null, AssignmentType.Project,
            DateTime.Now.AddDays(5), PriorityLevel.High, AssignmentStatus.InProgress, 10m, 2m, 20, null, null));

        await Assert.ThrowsAsync<DomainException>(() => h.AcademicService.DeleteSemesterAsync(sem.Id));
        await Assert.ThrowsAsync<DomainException>(() => h.AcademicService.DeleteCourseSafelyAsync(course.Id));
    }

    [Fact]
    public async Task SemesterDeletion_SucceedsAfterDeletingArchivedCourseWithNoHistory()
    {
        await using var holder = new AsyncDisposableHarness();
        var h = holder.Harness;
        await h.InitializeAsync();

        var sem = await h.AcademicService.SaveSemesterAsync(new SaveSemesterRequest(
            null, "Test Semester", "TS1", new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 31), false, false, null));

        var course = await h.AcademicService.SaveCourseAsync(new SaveCourseRequest(
            null, sem.Id, "TST101", "Temp Course", 3.0m, null, null, null, null, "#E6927E", false));

        await h.AcademicService.ArchiveCourseAsync(course.Id, archive: true);
        var ex = await Assert.ThrowsAsync<DomainException>(() => h.AcademicService.DeleteSemesterAsync(sem.Id));
        Assert.Contains("archived", ex.Message, StringComparison.OrdinalIgnoreCase);

        await h.AcademicService.DeleteCourseSafelyAsync(course.Id);
        await h.AcademicService.DeleteSemesterAsync(sem.Id);

        Assert.DoesNotContain(await h.AcademicService.GetSemestersAsync(includeArchived: true), s => s.Id == sem.Id);
    }
}
