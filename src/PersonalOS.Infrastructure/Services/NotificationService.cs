using Microsoft.Extensions.Logging;
using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.Services;
using PersonalOS.Domain.Entities.System;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Infrastructure.Services;

public sealed class NotificationService : INotificationService
{
    private readonly IAcademicRepository _academicRepo;
    private readonly IPlannerRepository _plannerRepo;
    private readonly ISystemRepository _systemRepo;
    private readonly FinanceService _financeService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IAcademicRepository academicRepo,
        IPlannerRepository plannerRepo,
        ISystemRepository systemRepo,
        FinanceService financeService,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ILogger<NotificationService> logger)
    {
        _academicRepo = academicRepo;
        _plannerRepo = plannerRepo;
        _systemRepo = systemRepo;
        _financeService = financeService;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger;
    }

    public event EventHandler<string>? NotificationRaised;

    public async Task EvaluateAndDispatchAsync(CancellationToken ct = default)
    {
        var enabledSetting = await _systemRepo.GetSettingAsync("EnableNotifications", ct);
        if (enabledSetting is not null && bool.TryParse(enabledSetting.Value, out var enabled) && !enabled)
        {
            return;
        }

        var utcNow = _clock.UtcNow;
        var since24h = utcNow.AddHours(-24);
        var raisedMessages = new List<string>();

        // 1. Assignments approaching deadline (within 24h) or newly overdue
        var assignments = await _academicRepo.GetAssignmentsAsync(includeArchived: false, ct: ct);
        foreach (var a in assignments)
        {
            var effective = a.EvaluateEffectiveStatus(utcNow);
            if (effective == AssignmentStatus.Overdue)
            {
                if (!await _systemRepo.ExistsNotificationForEntityRecentlyAsync(NotificationType.AssignmentOverdue, a.Id, since24h, ct))
                {
                    var msg = $"Assignment '{a.Title}' is overdue (due {_clock.ToLocal(a.DueDateUtc):MMM dd, h:mm tt}).";
                    await AddNotificationAsync("Assignment Overdue", msg, NotificationType.AssignmentOverdue, a.Id, ct);
                    raisedMessages.Add(msg);
                }
            }
            else if (effective is AssignmentStatus.NotStarted or AssignmentStatus.InProgress &&
                     a.DueDateUtc > utcNow && a.DueDateUtc <= utcNow.AddHours(24))
            {
                if (!await _systemRepo.ExistsNotificationForEntityRecentlyAsync(NotificationType.AssignmentDeadline, a.Id, since24h, ct))
                {
                    var msg = $"Deadline approaching: '{a.Title}' is due {_clock.ToLocal(a.DueDateUtc):MMM dd, h:mm tt}.";
                    await AddNotificationAsync("Upcoming Deadline", msg, NotificationType.AssignmentDeadline, a.Id, ct);
                    raisedMessages.Add(msg);
                }
            }
        }

        // 2. Upcoming examinations within 48h
        var exams = await _academicRepo.GetExaminationsAsync(ct: ct);
        foreach (var ex in exams.Where(e => !e.IsCompleted && e.ExamDateUtc > utcNow && e.ExamDateUtc <= utcNow.AddHours(48)))
        {
            if (!await _systemRepo.ExistsNotificationForEntityRecentlyAsync(NotificationType.Examination, ex.Id, since24h, ct))
            {
                var msg = $"Upcoming exam '{ex.Title}' on {_clock.ToLocal(ex.ExamDateUtc):MMM dd, h:mm tt}.";
                await AddNotificationAsync("Upcoming Examination", msg, NotificationType.Examination, ex.Id, ct);
                raisedMessages.Add(msg);
            }
        }

        // 3. Budget thresholds
        var today = _clock.LocalToday;
        var budgets = await _financeService.GetBudgetStatusesAsync(today.Year, today.Month, ct);
        var currency = await _financeService.GetCurrencySymbolAsync(ct);
        foreach (var b in budgets.Where(x => x.IsThresholdReached))
        {
            if (!await _systemRepo.ExistsNotificationForEntityRecentlyAsync(NotificationType.BudgetThreshold, b.Id, since24h, ct))
            {
                var msg = $"{b.CategoryName} budget reached {b.UsagePercent:N0}% ({currency}{b.SpentAmount:N0} / {currency}{b.LimitAmount:N0}).";
                await AddNotificationAsync("Budget Alert", msg, NotificationType.BudgetThreshold, b.Id, ct);
                raisedMessages.Add(msg);
            }
        }

        // 4. Due personal reminders
        var reminders = await _plannerRepo.GetRemindersAsync(includeDismissed: false, ct);
        foreach (var rem in reminders.Where(r => !r.IsTriggered && r.RemindAtUtc <= utcNow))
        {
            rem.IsTriggered = true;
            rem.Touch(utcNow);
            var msg = string.IsNullOrWhiteSpace(rem.Message) ? rem.Title : $"{rem.Title}: {rem.Message}";
            await AddNotificationAsync("Reminder", msg, NotificationType.Reminder, rem.Id, ct);
            raisedMessages.Add(msg);
        }

        if (raisedMessages.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            foreach (var msg in raisedMessages)
            {
                NotificationRaised?.Invoke(this, msg);
            }

            _logger.LogInformation("Evaluated and dispatched {Count} notifications", raisedMessages.Count);
        }
    }

    private async Task AddNotificationAsync(string title, string message, NotificationType type, Guid relatedId, CancellationToken ct)
    {
        await _systemRepo.AddNotificationAsync(new NotificationLog
        {
            Title = title,
            Message = message,
            Type = type,
            RelatedEntityId = relatedId,
            IsRead = false
        }, ct);
    }
}
