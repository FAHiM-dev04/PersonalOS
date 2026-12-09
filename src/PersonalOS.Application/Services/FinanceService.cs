using System.Globalization;
using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Finance;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.Services;

public sealed class FinanceService
{
    private readonly IFinanceRepository _financeRepo;
    private readonly ISystemRepository _systemRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public FinanceService(
        IFinanceRepository financeRepo,
        ISystemRepository systemRepo,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _financeRepo = financeRepo;
        _systemRepo = systemRepo;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<string> GetCurrencySymbolAsync(CancellationToken ct = default)
    {
        var setting = await _systemRepo.GetSettingAsync("CurrencySymbol", ct);
        return string.IsNullOrWhiteSpace(setting?.Value) ? "৳" : setting.Value;
    }

    public async Task<FinanceOverviewDto> GetOverviewAsync(int year, int month, CancellationToken ct = default)
    {
        var currency = await GetCurrencySymbolAsync(ct);
        var (monthStartUtc, monthEndUtc) = _clock.GetLocalMonthRangeUtc(year, month);

        // Rule: Calculate lifetime balance from ALL non-deleted historical data, never from filtered subsets.
        var totalLifetimeIncome = await _financeRepo.GetTotalAmountAsync(TransactionType.Income, ct: ct);
        var totalLifetimeExpense = await _financeRepo.GetTotalAmountAsync(TransactionType.Expense, ct: ct);
        var totalLifetimeBalance = totalLifetimeIncome - totalLifetimeExpense;

        var monthIncome = await _financeRepo.GetTotalAmountAsync(TransactionType.Income, monthStartUtc, monthEndUtc, ct);
        var monthExpense = await _financeRepo.GetTotalAmountAsync(TransactionType.Expense, monthStartUtc, monthEndUtc, ct);

        var monthTransactions = await _financeRepo.GetTransactionsAsync(monthStartUtc, monthEndUtc, ct: ct);
        var categories = await _financeRepo.GetCategoriesAsync(includeArchived: true, ct: ct);
        var catLookup = categories.ToDictionary(c => c.Id);

        var expenseByCategory = monthTransactions
            .Where(t => t.Type == TransactionType.Expense)
            .GroupBy(t => t.CategoryId)
            .Select(g =>
            {
                var cat = catLookup.GetValueOrDefault(g.Key);
                var amount = g.Sum(x => x.Amount);
                var pct = monthExpense > 0m
                    ? Math.Round((amount / monthExpense) * 100m, 1, MidpointRounding.AwayFromZero)
                    : 0m;
                return new CategoryBreakdownDto(
                    g.Key,
                    cat?.Name ?? g.First().CategoryNameSnapshot,
                    cat?.ColorHex ?? "#E6927E",
                    amount,
                    pct);
            })
            .OrderByDescending(x => x.Amount)
            .ToList();

        // Last 6 months trend
        var trend = new List<MonthlyComparisonDto>();
        var anchorDate = new DateOnly(year, month, 1);
        for (int i = 5; i >= 0; i--)
        {
            var mDate = anchorDate.AddMonths(-i);
            var (sUtc, eUtc) = _clock.GetLocalMonthRangeUtc(mDate.Year, mDate.Month);
            var inc = await _financeRepo.GetTotalAmountAsync(TransactionType.Income, sUtc, eUtc, ct);
            var exp = await _financeRepo.GetTotalAmountAsync(TransactionType.Expense, sUtc, eUtc, ct);
            trend.Add(new MonthlyComparisonDto(
                mDate.Year,
                mDate.Month,
                mDate.ToString("MMM yy", CultureInfo.InvariantCulture),
                inc,
                exp,
                inc - exp));
        }

        var budgets = await GetBudgetStatusesAsync(year, month, ct);
        var goals = await GetSavingsGoalsAsync(ct);
        var totalGoalAccumulated = goals.Sum(g => g.CurrentAmount);

        return new FinanceOverviewDto(
            currency,
            totalLifetimeBalance,
            monthIncome,
            monthExpense,
            monthIncome - monthExpense,
            totalGoalAccumulated,
            expenseByCategory,
            trend,
            budgets,
            goals);
    }

    public async Task<IReadOnlyList<TransactionCategory>> GetCategoriesAsync(TransactionType? type = null, bool includeArchived = false, CancellationToken ct = default) =>
        await _financeRepo.GetCategoriesAsync(type, includeArchived, ct);

    public async Task<TransactionCategory> SaveCategoryAsync(Guid? id, string name, TransactionType type, string colorHex, string iconKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Category name is required.");

        TransactionCategory entity;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            entity = await _financeRepo.GetCategoryByIdAsync(id.Value, ct)
                ?? throw new DomainException("Category not found.");
            // Historical transactions remain linked safely by CategoryId & CategoryNameSnapshot
        }
        else
        {
            entity = new TransactionCategory();
            await _financeRepo.AddCategoryAsync(entity, ct);
        }

        entity.Name = name.Trim();
        entity.Type = type;
        entity.ColorHex = string.IsNullOrWhiteSpace(colorHex) ? "#92D5C6" : colorHex.Trim();
        entity.IconKey = string.IsNullOrWhiteSpace(iconKey) ? "TagOutline" : iconKey.Trim();
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task ArchiveCategoryAsync(Guid id, CancellationToken ct = default)
    {
        var category = await _financeRepo.GetCategoryByIdAsync(id, ct)
            ?? throw new DomainException("Category not found.");
        category.IsArchived = true;
        category.Touch(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<(IReadOnlyList<TransactionDto> Items, int TotalCount)> GetTransactionsPagedAsync(
        int page,
        int pageSize,
        DateOnly? fromLocal = null,
        DateOnly? toLocal = null,
        TransactionType? type = null,
        Guid? categoryId = null,
        string? search = null,
        CancellationToken ct = default)
    {
        DateTime? fromUtc = fromLocal.HasValue ? _clock.GetLocalDayRangeUtc(fromLocal.Value).StartUtc : null;
        DateTime? toUtc = toLocal.HasValue ? _clock.GetLocalDayRangeUtc(toLocal.Value).EndUtc : null;

        var (items, total) = await _financeRepo.GetTransactionsPagedAsync(
            Math.Max(1, page),
            Math.Clamp(pageSize, 1, 200),
            fromUtc,
            toUtc,
            type,
            categoryId,
            search,
            ct);

        var cats = await _financeRepo.GetCategoriesAsync(includeArchived: true, ct: ct);
        var catLookup = cats.ToDictionary(c => c.Id);

        var dtos = items.Select(t =>
        {
            var cat = catLookup.GetValueOrDefault(t.CategoryId);
            return new TransactionDto(
                t.Id,
                t.Type,
                t.Amount,
                t.CurrencyCode,
                t.CategoryId,
                cat?.Name ?? t.CategoryNameSnapshot,
                cat?.ColorHex ?? "#A8C7FA",
                _clock.ToLocal(t.TransactionDateUtc),
                t.PaymentMethod,
                t.Description,
                t.Notes,
                t.ReceiptPath,
                t.SavingsGoalId);
        }).ToList();

        return (dtos, total);
    }

    public async Task<FinancialTransaction> SaveTransactionAsync(SaveTransactionRequest request, CancellationToken ct = default)
    {
        if (request.Amount <= 0m)
            throw new DomainException("Transaction amount must be greater than zero.");

        var category = await _financeRepo.GetCategoryByIdAsync(request.CategoryId, ct)
            ?? throw new DomainException("Selected category does not exist.");

        if (category.Type != request.Type)
            throw new DomainException($"Category '{category.Name}' belongs to {category.Type}, not {request.Type}.");

        var currencyCode = (await _systemRepo.GetSettingAsync("CurrencyCode", ct))?.Value ?? "BDT";

        return await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            FinancialTransaction entity;
            decimal previousAmount = 0m;
            Guid? previousSavingsGoalId = null;
            bool isNew = !request.Id.HasValue || request.Id.Value == Guid.Empty;

            if (!isNew)
            {
                entity = await _financeRepo.GetTransactionByIdAsync(request.Id!.Value, token)
                    ?? throw new DomainException("Transaction not found.");
                previousAmount = entity.Amount;
                previousSavingsGoalId = entity.SavingsGoalId;
            }
            else
            {
                entity = new FinancialTransaction();
                await _financeRepo.AddTransactionAsync(entity, token);
            }

            // Reverse previous savings goal contribution if editing
            if (previousSavingsGoalId.HasValue && previousAmount > 0m)
            {
                var prevGoal = await _financeRepo.GetSavingsGoalByIdAsync(previousSavingsGoalId.Value, token);
                if (prevGoal is not null)
                {
                    prevGoal.Withdraw(Math.Min(prevGoal.CurrentAmount, previousAmount), _clock.UtcNow);
                }
            }

            entity.Type = request.Type;
            entity.Amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
            entity.CurrencyCode = currencyCode;
            entity.CategoryId = category.Id;
            entity.CategoryNameSnapshot = category.Name;
            entity.TransactionDateUtc = _clock.ToUtc(request.TransactionDateLocal);
            entity.PaymentMethod = request.PaymentMethod;
            entity.Description = request.Description.Trim();
            entity.Notes = request.Notes?.Trim();
            entity.ReceiptPath = request.ReceiptPath?.Trim();
            entity.SavingsGoalId = request.SavingsGoalId;
            entity.Validate();
            entity.Touch(_clock.UtcNow);

            if (request.SavingsGoalId.HasValue)
            {
                var goal = await _financeRepo.GetSavingsGoalByIdAsync(request.SavingsGoalId.Value, token)
                    ?? throw new DomainException("Linked savings goal not found.");
                goal.Deposit(entity.Amount, _clock.UtcNow);
            }

            await _unitOfWork.SaveChangesAsync(token);
            return entity;
        }, ct);
    }

    public async Task DeleteTransactionAsync(Guid id, CancellationToken ct = default)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var tx = await _financeRepo.GetTransactionByIdAsync(id, token)
                ?? throw new DomainException("Transaction not found.");

            if (tx.SavingsGoalId.HasValue && tx.Amount > 0m)
            {
                var goal = await _financeRepo.GetSavingsGoalByIdAsync(tx.SavingsGoalId.Value, token);
                if (goal is not null)
                {
                    goal.Withdraw(Math.Min(goal.CurrentAmount, tx.Amount), _clock.UtcNow);
                }
            }

            tx.MarkDeleted(_clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<IReadOnlyList<BudgetStatusDto>> GetBudgetStatusesAsync(int year, int month, CancellationToken ct = default)
    {
        var budgets = await _financeRepo.GetBudgetsAsync(year, month, ct);
        var categories = await _financeRepo.GetCategoriesAsync(TransactionType.Expense, includeArchived: true, ct);
        var catLookup = categories.ToDictionary(c => c.Id);
        var (startUtc, endUtc) = _clock.GetLocalMonthRangeUtc(year, month);

        var result = new List<BudgetStatusDto>(budgets.Count);
        foreach (var budget in budgets)
        {
            var spent = await _financeRepo.GetCategorySpentAsync(budget.CategoryId, startUtc, endUtc, ct);
            var cat = catLookup.GetValueOrDefault(budget.CategoryId);
            var usage = budget.CalculateUsagePercent(spent);
            result.Add(new BudgetStatusDto(
                budget.Id,
                budget.CategoryId,
                cat?.Name ?? "Category",
                cat?.ColorHex ?? "#E6927E",
                budget.Year,
                budget.Month,
                budget.LimitAmount,
                spent,
                budget.LimitAmount - spent,
                usage,
                budget.AlertThresholdPercent,
                budget.IsThresholdReached(spent),
                spent > budget.LimitAmount));
        }

        return result.OrderByDescending(b => b.UsagePercent).ToList();
    }

    public async Task<Budget> SaveBudgetAsync(SaveBudgetRequest request, CancellationToken ct = default)
    {
        var existingForMonth = await _financeRepo.GetBudgetByCategoryMonthAsync(request.CategoryId, request.Year, request.Month, ct);

        Budget entity;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await _financeRepo.GetBudgetByIdAsync(request.Id.Value, ct)
                ?? throw new DomainException("Budget not found.");
        }
        else if (existingForMonth is not null)
        {
            entity = existingForMonth;
        }
        else
        {
            entity = new Budget();
            await _financeRepo.AddBudgetAsync(entity, ct);
        }

        entity.CategoryId = request.CategoryId;
        entity.Year = request.Year;
        entity.Month = request.Month;
        entity.LimitAmount = decimal.Round(request.LimitAmount, 2, MidpointRounding.AwayFromZero);
        entity.AlertThresholdPercent = request.AlertThresholdPercent;
        entity.Validate();
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task DeleteBudgetAsync(Guid id, CancellationToken ct = default)
    {
        var budget = await _financeRepo.GetBudgetByIdAsync(id, ct)
            ?? throw new DomainException("Budget not found.");
        budget.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SavingsGoalDto>> GetSavingsGoalsAsync(CancellationToken ct = default)
    {
        var goals = await _financeRepo.GetSavingsGoalsAsync(ct);
        return goals.Select(g => new SavingsGoalDto(
            g.Id,
            g.Title,
            g.TargetAmount,
            g.CurrentAmount,
            g.ProgressPercent,
            g.TargetDate,
            g.ColorHex,
            g.Notes,
            g.IsCompleted)).ToList();
    }

    public async Task<SavingsGoal> SaveSavingsGoalAsync(SaveSavingsGoalRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new DomainException("Savings goal title is required.");
        if (request.TargetAmount <= 0m)
            throw new DomainException("Target amount must be greater than zero.");

        SavingsGoal entity;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await _financeRepo.GetSavingsGoalByIdAsync(request.Id.Value, ct)
                ?? throw new DomainException("Savings goal not found.");
        }
        else
        {
            entity = new SavingsGoal();
            await _financeRepo.AddSavingsGoalAsync(entity, ct);
        }

        entity.Title = request.Title.Trim();
        entity.TargetAmount = decimal.Round(request.TargetAmount, 2, MidpointRounding.AwayFromZero);
        entity.TargetDate = request.TargetDate;
        entity.ColorHex = string.IsNullOrWhiteSpace(request.ColorHex) ? "#A8C7FA" : request.ColorHex.Trim();
        entity.Notes = request.Notes?.Trim();
        entity.IsCompleted = entity.CurrentAmount >= entity.TargetAmount;
        entity.Touch(_clock.UtcNow);

        await _unitOfWork.SaveChangesAsync(ct);
        return entity;
    }

    public async Task ContributeToSavingsGoalAsync(Guid goalId, decimal amount, bool isWithdraw, string? note, CancellationToken ct = default)
    {
        if (amount <= 0m)
            throw new DomainException("Amount must be greater than zero.");

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var goal = await _financeRepo.GetSavingsGoalByIdAsync(goalId, token)
                ?? throw new DomainException("Savings goal not found.");

            if (isWithdraw)
                goal.Withdraw(amount, _clock.UtcNow);
            else
                goal.Deposit(amount, _clock.UtcNow);

            if (!string.IsNullOrWhiteSpace(note))
                goal.Notes = note.Trim();

            await _unitOfWork.SaveChangesAsync(token);
        }, ct);
    }

    public async Task DeleteSavingsGoalAsync(Guid id, CancellationToken ct = default)
    {
        var goal = await _financeRepo.GetSavingsGoalByIdAsync(id, ct)
            ?? throw new DomainException("Savings goal not found.");
        goal.MarkDeleted(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
