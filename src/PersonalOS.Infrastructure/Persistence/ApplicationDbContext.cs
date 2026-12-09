using Microsoft.EntityFrameworkCore;
using PersonalOS.Domain.Entities.Academic;
using PersonalOS.Domain.Entities.Finance;
using PersonalOS.Domain.Entities.Planner;
using PersonalOS.Domain.Entities.Study;
using PersonalOS.Domain.Entities.System;

namespace PersonalOS.Infrastructure.Persistence;

public sealed class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseResource> CourseResources => Set<CourseResource>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Examination> Examinations => Set<Examination>();

    public DbSet<TransactionCategory> TransactionCategories => Set<TransactionCategory>();
    public DbSet<FinancialTransaction> FinancialTransactions => Set<FinancialTransaction>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<SavingsGoal> SavingsGoals => Set<SavingsGoal>();

    public DbSet<StudySession> StudySessions => Set<StudySession>();
    public DbSet<StudyGoal> StudyGoals => Set<StudyGoal>();

    public DbSet<PlannerTask> PlannerTasks => Set<PlannerTask>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<Habit> Habits => Set<Habit>();
    public DbSet<HabitRecord> HabitRecords => Set<HabitRecord>();
    public DbSet<Reminder> Reminders => Set<Reminder>();

    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureAcademic(modelBuilder);
        ConfigureFinance(modelBuilder);
        ConfigureStudy(modelBuilder);
        ConfigurePlanner(modelBuilder);
        ConfigureSystem(modelBuilder);
    }

    private static void ConfigureAcademic(ModelBuilder b)
    {
        b.Entity<Semester>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Code).HasMaxLength(40);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.IsCurrent);
        });

        b.Entity<Course>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(180).IsRequired();
            e.Property(x => x.Credit).HasPrecision(5, 2);
            e.Property(x => x.Instructor).HasMaxLength(120);
            e.Property(x => x.ColorHex).HasMaxLength(16);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => new { x.SemesterId, x.Code });
            e.HasOne(x => x.Semester)
                .WithMany(s => s.Courses)
                .HasForeignKey(x => x.SemesterId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CourseResource>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(180).IsRequired();
            e.Property(x => x.ResourceType).HasMaxLength(32);
            e.Property(x => x.FilePathOrUrl).HasMaxLength(1024).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Course)
                .WithMany(c => c.Resources)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Assignment>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(220).IsRequired();
            e.Property(x => x.EstimatedHours).HasPrecision(6, 2);
            e.Property(x => x.ActualHours).HasPrecision(6, 2);
            e.Property(x => x.AttachmentPath).HasMaxLength(1024);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.DueDateUtc);
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Course)
                .WithMany(c => c.Assignments)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Examination>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Location).HasMaxLength(160);
            e.Property(x => x.TotalMarks).HasPrecision(7, 2);
            e.Property(x => x.ObtainedMarks).HasPrecision(7, 2);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.ExamDateUtc);
            e.HasOne(x => x.Course)
                .WithMany(c => c.Examinations)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureFinance(ModelBuilder b)
    {
        b.Entity<TransactionCategory>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.ColorHex).HasMaxLength(16);
            e.Property(x => x.IconKey).HasMaxLength(64);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => new { x.Type, x.Name });
        });

        b.Entity<FinancialTransaction>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(8).IsRequired();
            e.Property(x => x.CategoryNameSnapshot).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(260).IsRequired();
            e.Property(x => x.ReceiptPath).HasMaxLength(1024);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.TransactionDateUtc);
            e.HasIndex(x => new { x.Type, x.TransactionDateUtc });
            e.HasOne(x => x.Category)
                .WithMany(c => c.Transactions)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SavingsGoal)
                .WithMany(g => g.Transactions)
                .HasForeignKey(x => x.SavingsGoalId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Budget>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.LimitAmount).HasPrecision(18, 2);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => new { x.Year, x.Month, x.CategoryId });
            e.HasOne(x => x.Category)
                .WithMany(c => c.Budgets)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SavingsGoal>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.TargetAmount).HasPrecision(18, 2);
            e.Property(x => x.CurrentAmount).HasPrecision(18, 2);
            e.Property(x => x.ColorHex).HasMaxLength(16);
            e.HasQueryFilter(x => !x.IsDeleted);
        });
    }

    private static void ConfigureStudy(ModelBuilder b)
    {
        b.Entity<StudySession>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ObservedApplicationName).HasMaxLength(160);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.StartTimeUtc);
            e.HasIndex(x => x.CourseId);
            e.HasOne(x => x.Course)
                .WithMany(c => c.StudySessions)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Assignment)
                .WithMany()
                .HasForeignKey(x => x.AssignmentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<StudyGoal>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Course)
                .WithMany()
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigurePlanner(ModelBuilder b)
    {
        b.Entity<PlannerTask>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(220).IsRequired();
            e.Property(x => x.CategoryTag).HasMaxLength(48);
            e.Property(x => x.ColorHex).HasMaxLength(16);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.ScheduledDate);
            e.HasOne(x => x.LinkedAssignment)
                .WithMany()
                .HasForeignKey(x => x.LinkedAssignmentId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.LinkedCourse)
                .WithMany()
                .HasForeignKey(x => x.LinkedCourseId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Note>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.TagsCsv).HasMaxLength(300);
            e.Property(x => x.ColorHex).HasMaxLength(16);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Course)
                .WithMany()
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Habit>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.ColorHex).HasMaxLength(16);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        b.Entity<HabitRecord>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => new { x.HabitId, x.Date }).IsUnique();
            e.HasOne(x => x.Habit)
                .WithMany(h => h.Records)
                .HasForeignKey(x => x.HabitId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Reminder>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.RemindAtUtc);
        });
    }

    private static void ConfigureSystem(ModelBuilder b)
    {
        b.Entity<ApplicationSetting>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Key).HasMaxLength(100).IsRequired();
            e.Property(x => x.Value).HasMaxLength(1024).IsRequired();
            e.Property(x => x.Category).HasMaxLength(64).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.Key).IsUnique();
        });

        b.Entity<NotificationLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Message).HasMaxLength(600).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.CreatedAtUtc);
        });
    }
}
