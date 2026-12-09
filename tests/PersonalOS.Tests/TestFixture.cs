using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.Services;
using PersonalOS.Infrastructure.Persistence;
using PersonalOS.Infrastructure.Persistence.Repositories;

namespace PersonalOS.Tests;

public sealed class FakeDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow { get; set; } = new(2026, 12, 9, 8, 0, 0, DateTimeKind.Utc);
    public DateTime LocalNow => ToLocal(UtcNow);
    public DateOnly LocalToday => DateOnly.FromDateTime(LocalNow);

    public DateTime ToLocal(DateTime utcDateTime) =>
        DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc).ToLocalTime();

    public DateTime ToUtc(DateTime localDateTime) =>
        localDateTime.Kind == DateTimeKind.Utc
            ? localDateTime
            : DateTime.SpecifyKind(localDateTime, DateTimeKind.Local).ToUniversalTime();

    public (DateTime StartUtc, DateTime EndUtc) GetLocalDayRangeUtc(DateOnly localDate)
    {
        var s = localDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);
        var e = localDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);
        return (s.ToUniversalTime(), e.ToUniversalTime());
    }

    public (DateTime StartUtc, DateTime EndUtc) GetLocalMonthRangeUtc(int year, int month)
    {
        var s = new DateOnly(year, month, 1);
        var e = s.AddMonths(1);
        return (s.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime(),
                e.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime());
    }
}

public sealed class SqliteTestHarness : IAsyncLifetime
{
    public string TempDirectory { get; } = Path.Combine(Path.GetTempPath(), "PersonalOS_Tests", Guid.NewGuid().ToString("N"));
    public string DatabasePath => Path.Combine(TempDirectory, "test.db");
    public ApplicationDbContext Db { get; private set; } = null!;
    public FakeDateTimeProvider Clock { get; } = new();

    public UnitOfWork UnitOfWork { get; private set; } = null!;
    public AcademicRepository AcademicRepo { get; private set; } = null!;
    public FinanceRepository FinanceRepo { get; private set; } = null!;
    public StudyRepository StudyRepo { get; private set; } = null!;
    public PlannerRepository PlannerRepo { get; private set; } = null!;
    public SystemRepository SystemRepo { get; private set; } = null!;

    public AcademicService AcademicService { get; private set; } = null!;
    public FinanceService FinanceService { get; private set; } = null!;
    public StudyService StudyService { get; private set; } = null!;
    public PlannerService PlannerService { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(TempDirectory);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"Data Source={DatabasePath}")
            .Options;

        Db = new ApplicationDbContext(options);
        await DatabaseInitializer.InitializeAsync(Db);

        UnitOfWork = new UnitOfWork(Db);
        AcademicRepo = new AcademicRepository(Db);
        FinanceRepo = new FinanceRepository(Db);
        StudyRepo = new StudyRepository(Db);
        PlannerRepo = new PlannerRepository(Db);
        SystemRepo = new SystemRepository(Db);

        AcademicService = new AcademicService(AcademicRepo, StudyRepo, UnitOfWork, Clock);
        FinanceService = new FinanceService(FinanceRepo, SystemRepo, UnitOfWork, Clock);
        StudyService = new StudyService(StudyRepo, AcademicRepo, UnitOfWork, Clock);
        PlannerService = new PlannerService(PlannerRepo, UnitOfWork, Clock);
    }

    public async Task DisposeAsync()
    {
        await Db.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(TempDirectory))
        {
            try { Directory.Delete(TempDirectory, recursive: true); } catch { /* ignore */ }
        }
    }
}
