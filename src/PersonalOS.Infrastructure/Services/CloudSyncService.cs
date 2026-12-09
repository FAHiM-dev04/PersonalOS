using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Academic;
using PersonalOS.Domain.Entities.Finance;
using PersonalOS.Domain.Entities.Planner;
using PersonalOS.Domain.Entities.Study;
using PersonalOS.Domain.Entities.System;
using PersonalOS.Domain.Enums;
using PersonalOS.Infrastructure.Persistence;

namespace PersonalOS.Infrastructure.Services;

public sealed class CloudSyncService : ISyncService, ILocalChangeNotifier, IAsyncDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CloudSyncService> _logger;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    private HubConnection? _hub;
    private CancellationTokenSource? _debounceCts;
    private volatile bool _suppressLocalNotification;

    private static readonly Guid UserProfileEntityId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private const string DefaultServerUrl = "https://personalos-syncserver-production.up.railway.app";

    public AccountSyncStatusDto CurrentStatus { get; private set; } =
        new(false, DefaultServerUrl, null, null, false, false, null, null);

    public event EventHandler<AccountSyncStatusDto>? StatusChanged;
    public event EventHandler? RemoteDataApplied;

    public CloudSyncService(IServiceScopeFactory scopeFactory, ILogger<CloudSyncService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var (serverUrl, email, displayName, token, _, _) = await ReadSyncCredentialsAsync(ct);
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(email))
        {
            UpdateStatus(new AccountSyncStatusDto(false, serverUrl, null, null, false, false, null, null));
            return;
        }

        UpdateStatus(new AccountSyncStatusDto(true, serverUrl, email, displayName, false, false, null, null));
        await ConnectRealtimeAsync(serverUrl, token, ct);
        await SyncNowAsync(ct);
    }

    public async Task<AccountSyncStatusDto> RegisterAsync(string serverUrl, string email, string password, string displayName, CancellationToken ct = default)
    {
        var baseUrl = NormalizeServerUrl(serverUrl);
        var resp = await _http.PostAsJsonAsync(
            $"{baseUrl}/api/auth/register",
            new RegisterAccountRequest(email.Trim(), password, displayName.Trim()),
            ct);

        if (!resp.IsSuccessStatusCode)
        {
            var errText = await resp.Content.ReadAsStringAsync(ct);
            throw new DomainException($"Registration failed ({(int)resp.StatusCode}): {ExtractErrorMessage(errText)}");
        }

        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken: ct)
            ?? throw new DomainException("Invalid response from sync server.");

        await SaveAuthCredentialsAsync(baseUrl, auth, ct);
        await ConnectRealtimeAsync(baseUrl, auth.Token, ct);
        await SyncNowAsync(ct);
        return CurrentStatus;
    }

    public async Task<AccountSyncStatusDto> LoginAsync(string serverUrl, string email, string password, CancellationToken ct = default)
    {
        var baseUrl = NormalizeServerUrl(serverUrl);
        var resp = await _http.PostAsJsonAsync(
            $"{baseUrl}/api/auth/login",
            new LoginAccountRequest(email.Trim(), password),
            ct);

        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("Invalid email or password (or server unreachable).");
        }

        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken: ct)
            ?? throw new DomainException("Invalid response from sync server.");

        await SaveAuthCredentialsAsync(baseUrl, auth, ct);
        await ConnectRealtimeAsync(baseUrl, auth.Token, ct);
        await SyncNowAsync(ct);
        return CurrentStatus;
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        if (_hub is not null)
        {
            await _hub.DisposeAsync();
            _hub = null;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await SetSettingAsync(db, "SyncToken", string.Empty, ct);
        await SetSettingAsync(db, "SyncEmail", string.Empty, ct);
        await SetSettingAsync(db, "SyncLastCursor", "0", ct);
        await SetSettingAsync(db, "SyncLastPushedMs", "0", ct);
        await db.SaveChangesAsync(ct);

        UpdateStatus(new AccountSyncStatusDto(false, CurrentStatus.ServerUrl, null, null, false, false, null, null));
    }

    public void NotifyLocalDataChanged()
    {
        if (_suppressLocalNotification || !CurrentStatus.IsSignedIn) return;
        ScheduleDebouncedSync();
    }

    private void ScheduleDebouncedSync()
    {
        _debounceCts?.Cancel();
        var cts = new CancellationTokenSource();
        _debounceCts = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(1200, cts.Token);
                await SyncNowAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                // newer edit superseded this debounce
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Debounced cloud sync failed.");
            }
        });
    }

    public async Task SyncNowAsync(CancellationToken ct = default)
    {
        if (!await _syncLock.WaitAsync(0, ct)) return;
        try
        {
            var (serverUrl, email, displayName, token, lastCursor, lastPushedMs) = await ReadSyncCredentialsAsync(ct);
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(email)) return;

            UpdateStatus(CurrentStatus with { IsSyncing = true, LastError = null });

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var outgoing = await CollectOutgoingChangesAsync(db, lastPushedMs, ct);
            var maxOutgoingMs = outgoing.Count > 0 ? outgoing.Max(x => x.UpdatedAtUtcMs) : lastPushedMs;

            using var reqMsg = new HttpRequestMessage(HttpMethod.Post, $"{serverUrl}/api/sync/exchange");
            reqMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            reqMsg.Content = JsonContent.Create(new SyncExchangeRequest(lastCursor, _hub?.ConnectionId, outgoing));

            var resp = await _http.SendAsync(reqMsg, ct);
            if (!resp.IsSuccessStatusCode)
            {
                var err = $"Sync HTTP {(int)resp.StatusCode}";
                UpdateStatus(CurrentStatus with { IsSyncing = false, LastError = err });
                return;
            }

            var exchange = await resp.Content.ReadFromJsonAsync<SyncExchangeResponse>(cancellationToken: ct);
            if (exchange is null)
            {
                UpdateStatus(CurrentStatus with { IsSyncing = false });
                return;
            }

            int appliedCount = 0;
            if (exchange.Changes.Count > 0)
            {
                _suppressLocalNotification = true;
                try
                {
                    appliedCount = await ApplyIncomingChangesAsync(db, exchange.Changes, ct);
                }
                finally
                {
                    _suppressLocalNotification = false;
                }
            }

            await SetSettingAsync(db, "SyncLastCursor", exchange.CurrentCursor.ToString(), ct);
            await SetSettingAsync(db, "SyncLastPushedMs", maxOutgoingMs.ToString(), ct);
            await db.SaveChangesAsync(ct);

            UpdateStatus(new AccountSyncStatusDto(
                true,
                serverUrl,
                email,
                displayName,
                _hub?.State == HubConnectionState.Connected,
                false,
                DateTime.Now,
                null));

            if (appliedCount > 0)
            {
                RemoteDataApplied?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cloud sync cycle failed.");
            UpdateStatus(CurrentStatus with { IsSyncing = false, LastError = ex.Message });
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task ConnectRealtimeAsync(string serverUrl, string token, CancellationToken ct)
    {
        if (_hub is not null)
        {
            await _hub.DisposeAsync();
            _hub = null;
        }

        try
        {
            var hubConnection = new HubConnectionBuilder()
                .WithUrl($"{serverUrl}/hubs/sync", opts =>
                {
                    opts.AccessTokenProvider = () => Task.FromResult<string?>(token);
                })
                .WithAutomaticReconnect()
                .Build();

            hubConnection.On<long>("SyncRequired", async _ =>
            {
                await SyncNowAsync(CancellationToken.None);
            });

            hubConnection.Reconnected += async _ =>
            {
                UpdateStatus(CurrentStatus with { IsRealtimeConnected = true });
                await SyncNowAsync(CancellationToken.None);
            };

            hubConnection.Closed += _ =>
            {
                UpdateStatus(CurrentStatus with { IsRealtimeConnected = false });
                return Task.CompletedTask;
            };

            await hubConnection.StartAsync(ct);
            _hub = hubConnection;
            UpdateStatus(CurrentStatus with { IsRealtimeConnected = true });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR realtime connection failed; will fall back to manual/periodic sync.");
            UpdateStatus(CurrentStatus with { IsRealtimeConnected = false, LastError = ex.Message });
        }
    }

    private static async Task<List<SyncRecordDto>> CollectOutgoingChangesAsync(ApplicationDbContext db, long sinceMs, CancellationToken ct)
    {
        var list = new List<SyncRecordDto>();
        static long ToMs(DateTime dt) => new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
        static long ToMinor(decimal val) => (long)Math.Round(val * 100m, MidpointRounding.AwayFromZero);

        void AddIfNewer(BaseEntity e, string type, object payload)
        {
            var ms = ToMs(e.UpdatedAtUtc);
            if (ms > sinceMs)
            {
                list.Add(new SyncRecordDto(type, e.Id.ToString(), ms, e.SyncVersion, e.IsDeleted, JsonSerializer.Serialize(payload)));
            }
        }

        foreach (var x in await db.Semesters.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "Semester", new { id = x.Id.ToString(), name = x.Name, code = x.Code, startDateIso = x.StartDate.ToString("yyyy-MM-dd"), endDateIso = x.EndDate.ToString("yyyy-MM-dd"), isCurrent = x.IsCurrent, isArchived = x.IsArchived });

        foreach (var x in await db.Courses.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "Course", new { id = x.Id.ToString(), semesterId = x.SemesterId.ToString(), code = x.Code, name = x.Name, credit = (double)x.Credit, instructor = x.Instructor ?? "", description = x.Description ?? "", colorHex = x.ColorHex, isArchived = x.IsArchived });

        foreach (var x in await db.Assignments.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "Assignment", new { id = x.Id.ToString(), courseId = x.CourseId?.ToString(), title = x.Title, description = x.Description ?? "", type = x.Type.ToString(), dueAtUtcMs = ToMs(x.DueDateUtc), priority = x.Priority.ToString(), status = x.Status.ToString(), completionPercent = x.CompletionPercentage, notes = x.Notes ?? "", isArchived = x.IsArchived });

        foreach (var x in await db.Examinations.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "Examination", new { id = x.Id.ToString(), courseId = x.CourseId.ToString(), title = x.Title, type = x.Type.ToString(), examAtUtcMs = ToMs(x.ExamDateUtc), durationMinutes = x.DurationMinutes, location = x.Location ?? "", isCompleted = x.IsCompleted });

        foreach (var x in await db.TransactionCategories.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "TransactionCategory", new { id = x.Id.ToString(), name = x.Name, type = x.Type.ToString(), colorHex = x.ColorHex, isSystemDefault = x.IsSystemDefault });

        foreach (var x in await db.SavingsGoals.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "SavingsGoal", new { id = x.Id.ToString(), title = x.Title, targetMinor = ToMinor(x.TargetAmount), currentMinor = ToMinor(x.CurrentAmount), targetDateIso = x.TargetDate?.ToString("yyyy-MM-dd"), colorHex = x.ColorHex, isCompleted = x.IsCompleted });

        foreach (var x in await db.FinancialTransactions.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "FinancialTransaction", new { id = x.Id.ToString(), type = x.Type.ToString(), amountMinor = ToMinor(x.Amount), currencyCode = x.CurrencyCode, categoryId = x.CategoryId.ToString(), categoryNameSnapshot = x.CategoryNameSnapshot, transactionAtUtcMs = ToMs(x.TransactionDateUtc), paymentMethod = x.PaymentMethod.ToString(), description = x.Description, notes = x.Notes ?? "", savingsGoalId = x.SavingsGoalId?.ToString() });

        foreach (var x in await db.Budgets.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "Budget", new { id = x.Id.ToString(), categoryId = x.CategoryId.ToString(), year = x.Year, month = x.Month, limitMinor = ToMinor(x.LimitAmount), alertThresholdPercent = x.AlertThresholdPercent });

        foreach (var x in await db.StudySessions.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "StudySession", new { id = x.Id.ToString(), courseId = x.CourseId?.ToString(), assignmentId = x.AssignmentId?.ToString(), mode = x.Mode.ToString(), status = x.Status.ToString(), startAtUtcMs = ToMs(x.StartTimeUtc), endAtUtcMs = x.EndTimeUtc.HasValue ? ToMs(x.EndTimeUtc.Value) : (long?)null, activeSeconds = x.ActiveSeconds, idleSeconds = x.IdleSeconds, pausedSeconds = x.PausedSeconds, pomodoroCycles = x.PomodoroCyclesCompleted, notes = x.Notes ?? "" });

        foreach (var x in await db.StudyGoals.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "StudyGoal", new { id = x.Id.ToString(), title = x.Title, dailyTargetMinutes = x.DailyTargetMinutes, weeklyTargetMinutes = x.WeeklyTargetMinutes });

        foreach (var x in await db.PlannerTasks.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "PlannerTask", new { id = x.Id.ToString(), title = x.Title, description = x.Description ?? "", categoryTag = x.CategoryTag, scheduledDateIso = x.ScheduledDate.ToString("yyyy-MM-dd"), startTimeText = x.StartTime?.ToString("HH:mm") ?? "09:00", priority = x.Priority.ToString(), isCompleted = x.IsCompleted, recurrence = x.Recurrence.ToString(), linkedAssignmentId = x.LinkedAssignmentId?.ToString(), colorHex = x.ColorHex });

        foreach (var x in await db.Notes.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "Note", new { id = x.Id.ToString(), title = x.Title, content = x.Content, courseId = x.CourseId?.ToString(), isPinned = x.IsPinned, tagsCsv = x.TagsCsv ?? "" });

        foreach (var x in await db.Habits.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "Habit", new { id = x.Id.ToString(), title = x.Title, colorHex = x.ColorHex });

        foreach (var x in await db.HabitRecords.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "HabitRecord", new { id = x.Id.ToString(), habitId = x.HabitId.ToString(), dateIso = x.Date.ToString("yyyy-MM-dd"), isCompleted = x.IsCompleted });

        foreach (var x in await db.Reminders.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct))
            AddIfNewer(x, "Reminder", new { id = x.Id.ToString(), title = x.Title, remindAtUtcMs = ToMs(x.RemindAtUtc), isDismissed = x.IsDismissed });

        var profileSetting = await db.ApplicationSettings.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "UserDisplayName", ct);
        if (profileSetting is not null &&
            !(string.Equals(profileSetting.Value, "Scholar", StringComparison.OrdinalIgnoreCase) && profileSetting.SyncVersion <= 1))
        {
            var ms = ToMs(profileSetting.UpdatedAtUtc);
            if (ms > sinceMs)
            {
                list.Add(new SyncRecordDto(
                    "UserProfile",
                    UserProfileEntityId.ToString(),
                    ms,
                    profileSetting.SyncVersion,
                    false,
                    JsonSerializer.Serialize(new { displayName = profileSetting.Value })));
            }
        }

        return list;
    }

    private static async Task<int> ApplyIncomingChangesAsync(ApplicationDbContext db, IReadOnlyList<SyncRecordDto> changes, CancellationToken ct)
    {
        int applied = 0;
        static DateTime FromMs(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
        static decimal FromMinor(long minor) => minor / 100m;
        static TEnum ParseEnum<TEnum>(string? s, TEnum fallback) where TEnum : struct =>
            Enum.TryParse<TEnum>(s, true, out var v) ? v : fallback;

        // Order parents before children so FK constraints are always satisfied
        int OrderRank(string type) => type switch
        {
            "Semester" => 1,
            "TransactionCategory" => 1,
            "SavingsGoal" => 1,
            "StudyGoal" => 1,
            "Habit" => 1,
            "Course" => 2,
            "Assignment" => 3,
            "Examination" => 3,
            "FinancialTransaction" => 3,
            "Budget" => 3,
            "StudySession" => 4,
            "PlannerTask" => 4,
            "Note" => 4,
            "HabitRecord" => 4,
            _ => 5
        };

        foreach (var rec in changes.OrderBy(c => OrderRank(c.EntityType)))
        {
            if (!Guid.TryParse(rec.EntityId, out var id)) continue;
            var obj = JsonNode.Parse(rec.PayloadJson)?.AsObject();
            if (obj is null) continue;

            var incomingUpdated = FromMs(rec.UpdatedAtUtcMs);
            bool ShouldApply(BaseEntity? existing) =>
                existing is null ||
                incomingUpdated > existing.UpdatedAtUtc ||
                (incomingUpdated == existing.UpdatedAtUtc && rec.SyncVersion > existing.SyncVersion);

            switch (rec.EntityType)
            {
                case "Semester":
                    var sem = await db.Semesters.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(sem)) break;
                    if (sem is null) { sem = new Semester { Id = id }; await db.Semesters.AddAsync(sem, ct); }
                    sem.Name = obj["name"]?.GetValue<string>() ?? "";
                    sem.Code = obj["code"]?.GetValue<string>() ?? "";
                    sem.StartDate = DateOnly.Parse(obj["startDateIso"]!.GetValue<string>());
                    sem.EndDate = DateOnly.Parse(obj["endDateIso"]!.GetValue<string>());
                    sem.IsCurrent = obj["isCurrent"]?.GetValue<bool>() ?? false;
                    sem.IsArchived = obj["isArchived"]?.GetValue<bool>() ?? false;
                    Stamp(sem, incomingUpdated, rec);
                    applied++;
                    break;

                case "Course":
                    var course = await db.Courses.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(course)) break;
                    if (course is null) { course = new Course { Id = id }; await db.Courses.AddAsync(course, ct); }
                    course.SemesterId = Guid.Parse(obj["semesterId"]!.GetValue<string>());
                    course.Code = obj["code"]?.GetValue<string>() ?? "";
                    course.Name = obj["name"]?.GetValue<string>() ?? "";
                    course.Credit = (decimal)(obj["credit"]?.GetValue<double>() ?? 3.0);
                    course.Instructor = obj["instructor"]?.GetValue<string>();
                    course.Description = obj["description"]?.GetValue<string>();
                    course.ColorHex = obj["colorHex"]?.GetValue<string>() ?? "#E6927E";
                    course.IsArchived = obj["isArchived"]?.GetValue<bool>() ?? false;
                    Stamp(course, incomingUpdated, rec);
                    applied++;
                    break;

                case "Assignment":
                    var asg = await db.Assignments.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(asg)) break;
                    if (asg is null) { asg = new Assignment { Id = id }; await db.Assignments.AddAsync(asg, ct); }
                    asg.CourseId = Guid.TryParse(obj["courseId"]?.GetValue<string>(), out var acId) ? acId : null;
                    asg.Title = obj["title"]?.GetValue<string>() ?? "";
                    asg.Description = obj["description"]?.GetValue<string>();
                    asg.Type = ParseEnum(obj["type"]?.GetValue<string>(), AssignmentType.Homework);
                    asg.DueDateUtc = FromMs(obj["dueAtUtcMs"]?.GetValue<long>() ?? rec.UpdatedAtUtcMs);
                    asg.Priority = ParseEnum(obj["priority"]?.GetValue<string>(), PriorityLevel.Medium);
                    asg.Status = ParseEnum(obj["status"]?.GetValue<string>(), AssignmentStatus.NotStarted);
                    asg.CompletionPercentage = obj["completionPercent"]?.GetValue<int>() ?? 0;
                    asg.Notes = obj["notes"]?.GetValue<string>();
                    asg.IsArchived = obj["isArchived"]?.GetValue<bool>() ?? false;
                    Stamp(asg, incomingUpdated, rec);
                    applied++;
                    break;

                case "Examination":
                    var exam = await db.Examinations.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(exam)) break;
                    if (exam is null) { exam = new Examination { Id = id }; await db.Examinations.AddAsync(exam, ct); }
                    exam.CourseId = Guid.Parse(obj["courseId"]!.GetValue<string>());
                    exam.Title = obj["title"]?.GetValue<string>() ?? "";
                    exam.Type = ParseEnum(obj["type"]?.GetValue<string>(), ExaminationType.Midterm);
                    exam.ExamDateUtc = FromMs(obj["examAtUtcMs"]?.GetValue<long>() ?? rec.UpdatedAtUtcMs);
                    exam.DurationMinutes = obj["durationMinutes"]?.GetValue<int>() ?? 90;
                    exam.Location = obj["location"]?.GetValue<string>();
                    exam.IsCompleted = obj["isCompleted"]?.GetValue<bool>() ?? false;
                    Stamp(exam, incomingUpdated, rec);
                    applied++;
                    break;

                case "TransactionCategory":
                    var cat = await db.TransactionCategories.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(cat)) break;
                    var catName = obj["name"]?.GetValue<string>() ?? "";
                    var catType = ParseEnum(obj["type"]?.GetValue<string>(), TransactionType.Expense);
                    // Reconcile seeded default categories by name+type across devices!
                    if (cat is null)
                    {
                        cat = await db.TransactionCategories.IgnoreQueryFilters()
                            .FirstOrDefaultAsync(c => c.Name == catName && c.Type == catType, ct);
                        if (cat is null)
                        {
                            cat = new TransactionCategory { Id = id };
                            await db.TransactionCategories.AddAsync(cat, ct);
                        }
                    }
                    cat.Name = catName;
                    cat.Type = catType;
                    cat.ColorHex = obj["colorHex"]?.GetValue<string>() ?? "#97D8C8";
                    cat.IsSystemDefault = obj["isSystemDefault"]?.GetValue<bool>() ?? false;
                    Stamp(cat, incomingUpdated, rec);
                    applied++;
                    break;

                case "SavingsGoal":
                    var goal = await db.SavingsGoals.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(goal)) break;
                    if (goal is null) { goal = new SavingsGoal { Id = id }; await db.SavingsGoals.AddAsync(goal, ct); }
                    goal.Title = obj["title"]?.GetValue<string>() ?? "";
                    goal.TargetAmount = FromMinor(obj["targetMinor"]?.GetValue<long>() ?? 0L);
                    goal.CurrentAmount = FromMinor(obj["currentMinor"]?.GetValue<long>() ?? 0L);
                    goal.TargetDate = DateOnly.TryParse(obj["targetDateIso"]?.GetValue<string>(), out var gd) ? gd : null;
                    goal.ColorHex = obj["colorHex"]?.GetValue<string>() ?? "#A8C7FA";
                    goal.IsCompleted = obj["isCompleted"]?.GetValue<bool>() ?? false;
                    Stamp(goal, incomingUpdated, rec);
                    applied++;
                    break;

                case "FinancialTransaction":
                    var tx = await db.FinancialTransactions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(tx)) break;
                    var txCatId = Guid.Parse(obj["categoryId"]!.GetValue<string>());
                    var txCatSnap = obj["categoryNameSnapshot"]?.GetValue<string>() ?? "Other";
                    var txType = ParseEnum(obj["type"]?.GetValue<string>(), TransactionType.Expense);
                    // Ensure category FK exists locally (map seeded categories by name if GUID came from Android)
                    var localCat = await db.TransactionCategories.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == txCatId, ct)
                                   ?? await db.TransactionCategories.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Name == txCatSnap && c.Type == txType, ct);
                    if (localCat is null)
                    {
                        localCat = new TransactionCategory { Id = txCatId, Name = txCatSnap, Type = txType };
                        await db.TransactionCategories.AddAsync(localCat, ct);
                    }
                    if (tx is null) { tx = new FinancialTransaction { Id = id }; await db.FinancialTransactions.AddAsync(tx, ct); }
                    tx.Type = txType;
                    tx.Amount = FromMinor(obj["amountMinor"]?.GetValue<long>() ?? 0L);
                    tx.CurrencyCode = obj["currencyCode"]?.GetValue<string>() ?? "BDT";
                    tx.CategoryId = localCat.Id;
                    tx.CategoryNameSnapshot = txCatSnap;
                    tx.TransactionDateUtc = FromMs(obj["transactionAtUtcMs"]?.GetValue<long>() ?? rec.UpdatedAtUtcMs);
                    tx.PaymentMethod = ParseEnum(obj["paymentMethod"]?.GetValue<string>(), PaymentMethod.Cash);
                    tx.Description = obj["description"]?.GetValue<string>() ?? "";
                    tx.Notes = obj["notes"]?.GetValue<string>();
                    tx.SavingsGoalId = Guid.TryParse(obj["savingsGoalId"]?.GetValue<string>(), out var sgId) ? sgId : null;
                    Stamp(tx, incomingUpdated, rec);
                    applied++;
                    break;

                case "Budget":
                    var bud = await db.Budgets.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(bud)) break;
                    if (bud is null) { bud = new Budget { Id = id }; await db.Budgets.AddAsync(bud, ct); }
                    bud.CategoryId = Guid.Parse(obj["categoryId"]!.GetValue<string>());
                    bud.Year = obj["year"]?.GetValue<int>() ?? DateTime.UtcNow.Year;
                    bud.Month = obj["month"]?.GetValue<int>() ?? DateTime.UtcNow.Month;
                    bud.LimitAmount = FromMinor(obj["limitMinor"]?.GetValue<long>() ?? 0L);
                    bud.AlertThresholdPercent = obj["alertThresholdPercent"]?.GetValue<int>() ?? 80;
                    Stamp(bud, incomingUpdated, rec);
                    applied++;
                    break;

                case "StudySession":
                    var ss = await db.StudySessions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(ss)) break;
                    if (ss is null) { ss = new StudySession { Id = id }; await db.StudySessions.AddAsync(ss, ct); }
                    ss.CourseId = Guid.TryParse(obj["courseId"]?.GetValue<string>(), out var scId) ? scId : null;
                    ss.AssignmentId = Guid.TryParse(obj["assignmentId"]?.GetValue<string>(), out var saId) ? saId : null;
                    ss.Mode = ParseEnum(obj["mode"]?.GetValue<string>(), StudySessionMode.Manual);
                    ss.Status = ParseEnum(obj["status"]?.GetValue<string>(), StudySessionStatus.Completed);
                    ss.StartTimeUtc = FromMs(obj["startAtUtcMs"]?.GetValue<long>() ?? rec.UpdatedAtUtcMs);
                    var endMs = obj["endAtUtcMs"]?.GetValue<long?>();
                    ss.EndTimeUtc = endMs.HasValue ? FromMs(endMs.Value) : null;
                    ss.ActiveSeconds = obj["activeSeconds"]?.GetValue<int>() ?? 0;
                    ss.IdleSeconds = obj["idleSeconds"]?.GetValue<int>() ?? 0;
                    ss.PausedSeconds = obj["pausedSeconds"]?.GetValue<int>() ?? 0;
                    ss.PomodoroCyclesCompleted = obj["pomodoroCycles"]?.GetValue<int>() ?? 0;
                    ss.Notes = obj["notes"]?.GetValue<string>();
                    Stamp(ss, incomingUpdated, rec);
                    applied++;
                    break;

                case "StudyGoal":
                    var sGoal = await db.StudyGoals.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(sGoal)) break;
                    if (sGoal is null) { sGoal = new StudyGoal { Id = id }; await db.StudyGoals.AddAsync(sGoal, ct); }
                    sGoal.Title = obj["title"]?.GetValue<string>() ?? "Study Target";
                    sGoal.DailyTargetMinutes = obj["dailyTargetMinutes"]?.GetValue<int>() ?? 120;
                    sGoal.WeeklyTargetMinutes = obj["weeklyTargetMinutes"]?.GetValue<int>() ?? 840;
                    Stamp(sGoal, incomingUpdated, rec);
                    applied++;
                    break;

                case "PlannerTask":
                    var task = await db.PlannerTasks.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(task)) break;
                    if (task is null) { task = new PlannerTask { Id = id }; await db.PlannerTasks.AddAsync(task, ct); }
                    task.Title = obj["title"]?.GetValue<string>() ?? "";
                    task.Description = obj["description"]?.GetValue<string>();
                    task.CategoryTag = obj["categoryTag"]?.GetValue<string>() ?? "Personal";
                    task.ScheduledDate = DateOnly.Parse(obj["scheduledDateIso"]!.GetValue<string>());
                    task.StartTime = TimeOnly.TryParse(obj["startTimeText"]?.GetValue<string>(), out var st) ? st : null;
                    task.Priority = ParseEnum(obj["priority"]?.GetValue<string>(), PriorityLevel.Medium);
                    task.IsCompleted = obj["isCompleted"]?.GetValue<bool>() ?? false;
                    task.Recurrence = ParseEnum(obj["recurrence"]?.GetValue<string>(), TaskRecurrence.None);
                    task.LinkedAssignmentId = Guid.TryParse(obj["linkedAssignmentId"]?.GetValue<string>(), out var laId) ? laId : null;
                    task.ColorHex = obj["colorHex"]?.GetValue<string>() ?? "#E6927E";
                    Stamp(task, incomingUpdated, rec);
                    applied++;
                    break;

                case "Note":
                    var note = await db.Notes.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(note)) break;
                    if (note is null) { note = new Note { Id = id }; await db.Notes.AddAsync(note, ct); }
                    note.Title = obj["title"]?.GetValue<string>() ?? "";
                    note.Content = obj["content"]?.GetValue<string>() ?? "";
                    note.CourseId = Guid.TryParse(obj["courseId"]?.GetValue<string>(), out var ncId) ? ncId : null;
                    note.IsPinned = obj["isPinned"]?.GetValue<bool>() ?? false;
                    note.TagsCsv = obj["tagsCsv"]?.GetValue<string>();
                    Stamp(note, incomingUpdated, rec);
                    applied++;
                    break;

                case "Habit":
                    var habit = await db.Habits.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(habit)) break;
                    if (habit is null) { habit = new Habit { Id = id }; await db.Habits.AddAsync(habit, ct); }
                    habit.Title = obj["title"]?.GetValue<string>() ?? "";
                    habit.ColorHex = obj["colorHex"]?.GetValue<string>() ?? "#97D8C8";
                    Stamp(habit, incomingUpdated, rec);
                    applied++;
                    break;

                case "HabitRecord":
                    var hRec = await db.HabitRecords.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(hRec)) break;
                    var hid = Guid.Parse(obj["habitId"]!.GetValue<string>());
                    var hDate = DateOnly.Parse(obj["dateIso"]!.GetValue<string>());
                    if (hRec is null)
                    {
                        hRec = await db.HabitRecords.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.HabitId == hid && r.Date == hDate, ct);
                        if (hRec is null) { hRec = new HabitRecord { Id = id, HabitId = hid, Date = hDate }; await db.HabitRecords.AddAsync(hRec, ct); }
                    }
                    hRec.IsCompleted = obj["isCompleted"]?.GetValue<bool>() ?? false;
                    Stamp(hRec, incomingUpdated, rec);
                    applied++;
                    break;

                case "Reminder":
                    var rem = await db.Reminders.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
                    if (!ShouldApply(rem)) break;
                    if (rem is null) { rem = new Reminder { Id = id }; await db.Reminders.AddAsync(rem, ct); }
                    rem.Title = obj["title"]?.GetValue<string>() ?? "";
                    rem.RemindAtUtc = FromMs(obj["remindAtUtcMs"]?.GetValue<long>() ?? rec.UpdatedAtUtcMs);
                    rem.IsDismissed = obj["isDismissed"]?.GetValue<bool>() ?? false;
                    Stamp(rem, incomingUpdated, rec);
                    applied++;
                    break;

                case "UserProfile":
                    var incomingName = obj["displayName"]?.GetValue<string>()?.Trim();
                    if (string.IsNullOrWhiteSpace(incomingName)) break;
                    var existingProfile = await db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == "UserDisplayName", ct);
                    var canApplyProfile = existingProfile is null ||
                        (string.Equals(existingProfile.Value, "Scholar", StringComparison.OrdinalIgnoreCase) && existingProfile.SyncVersion <= 1) ||
                        incomingUpdated > existingProfile.UpdatedAtUtc ||
                        (incomingUpdated == existingProfile.UpdatedAtUtc && rec.SyncVersion > existingProfile.SyncVersion);
                    if (!canApplyProfile) break;
                    if (existingProfile is null)
                    {
                        existingProfile = new ApplicationSetting
                        {
                            Key = "UserDisplayName",
                            Value = incomingName,
                            Category = "Profile",
                            Description = "User display name"
                        };
                        await db.ApplicationSettings.AddAsync(existingProfile, ct);
                    }
                    else
                    {
                        existingProfile.Value = incomingName;
                    }
                    Stamp(existingProfile, incomingUpdated, rec);
                    await SetSettingAsync(db, "SyncDisplayName", incomingName, ct);
                    applied++;
                    break;
            }
        }

        if (applied > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        return applied;
    }

    private static void Stamp(BaseEntity entity, DateTime updatedUtc, SyncRecordDto rec)
    {
        entity.UpdatedAtUtc = updatedUtc;
        entity.SyncVersion = rec.SyncVersion;
        entity.IsDeleted = rec.IsDeleted;
    }

    private async Task<(string ServerUrl, string? Email, string? DisplayName, string? Token, long LastCursor, long LastPushedMs)> ReadSyncCredentialsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var settings = await db.ApplicationSettings.ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        return (
            settings.GetValueOrDefault("SyncServerUrl", DefaultServerUrl),
            settings.GetValueOrDefault("SyncEmail"),
            settings.GetValueOrDefault("UserDisplayName") ?? settings.GetValueOrDefault("SyncDisplayName"),
            settings.GetValueOrDefault("SyncToken"),
            long.TryParse(settings.GetValueOrDefault("SyncLastCursor"), out var c) ? c : 0L,
            long.TryParse(settings.GetValueOrDefault("SyncLastPushedMs"), out var p) ? p : 0L
        );
    }

    private async Task SaveAuthCredentialsAsync(string serverUrl, AuthResponse auth, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await SetSettingAsync(db, "SyncServerUrl", serverUrl, ct);
        await SetSettingAsync(db, "SyncUserId", auth.UserId.ToString(), ct);
        await SetSettingAsync(db, "SyncEmail", auth.Email, ct);
        await SetSettingAsync(db, "SyncDisplayName", auth.DisplayName, ct);
        await SetSettingAsync(db, "SyncToken", auth.Token, ct);
        await SetSettingAsync(db, "SyncLastCursor", "0", ct);
        await SetSettingAsync(db, "SyncLastPushedMs", "0", ct);
        var profile = await db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == "UserDisplayName", ct);
        var effectiveName = profile?.Value;
        if (profile is null ||
            (string.Equals(profile.Value, "Scholar", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(auth.DisplayName)))
        {
            await SetSettingAsync(db, "UserDisplayName", auth.DisplayName, ct);
            effectiveName = auth.DisplayName;
        }
        await db.SaveChangesAsync(ct);

        UpdateStatus(new AccountSyncStatusDto(true, serverUrl, auth.Email, effectiveName ?? auth.DisplayName, false, false, null, null));
    }

    private static async Task SetSettingAsync(ApplicationDbContext db, string key, string value, CancellationToken ct)
    {
        var existing = await db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null)
        {
            await db.ApplicationSettings.AddAsync(new ApplicationSetting { Key = key, Value = value, Category = "Sync" }, ct);
        }
        else
        {
            existing.Value = value;
            existing.Touch();
        }
    }

    private static string NormalizeServerUrl(string url) =>
        (string.IsNullOrWhiteSpace(url) ? DefaultServerUrl : url.Trim()).TrimEnd('/');

    private static string ExtractErrorMessage(string raw)
    {
        try
        {
            var node = JsonNode.Parse(raw);
            return node?["error"]?.GetValue<string>() ?? raw;
        }
        catch { return raw; }
    }

    private void UpdateStatus(AccountSyncStatusDto next)
    {
        CurrentStatus = next;
        StatusChanged?.Invoke(this, next);
    }

    public async ValueTask DisposeAsync()
    {
        _debounceCts?.Cancel();
        if (_hub is not null) await _hub.DisposeAsync();
        _http.Dispose();
        _syncLock.Dispose();
    }
}
