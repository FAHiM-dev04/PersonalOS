using Microsoft.EntityFrameworkCore;
using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Domain.Entities.Finance;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Infrastructure.Persistence.Repositories;

public sealed class FinanceRepository : IFinanceRepository
{
    private readonly ApplicationDbContext _db;

    public FinanceRepository(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<TransactionCategory>> GetCategoriesAsync(TransactionType? type = null, bool includeArchived = false, CancellationToken ct = default)
    {
        var query = _db.TransactionCategories.AsQueryable();
        if (type.HasValue) query = query.Where(c => c.Type == type.Value);
        if (!includeArchived) query = query.Where(c => !c.IsArchived);
        return await query.OrderBy(c => c.Type).ThenBy(c => c.Name).ToListAsync(ct);
    }

    public async Task<TransactionCategory?> GetCategoryByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.TransactionCategories.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddCategoryAsync(TransactionCategory category, CancellationToken ct = default) =>
        await _db.TransactionCategories.AddAsync(category, ct);

    public async Task<IReadOnlyList<FinancialTransaction>> GetTransactionsAsync(
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        TransactionType? type = null,
        Guid? categoryId = null,
        CancellationToken ct = default)
    {
        var query = BuildTransactionFilter(fromUtc, toUtc, type, categoryId, null);
        return await query.OrderByDescending(t => t.TransactionDateUtc).ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<FinancialTransaction> Items, int TotalCount)> GetTransactionsPagedAsync(
        int page,
        int pageSize,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        TransactionType? type = null,
        Guid? categoryId = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var query = BuildTransactionFilter(fromUtc, toUtc, type, categoryId, search);
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.TransactionDateUtc)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, totalCount);
    }

    public async Task<FinancialTransaction?> GetTransactionByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.FinancialTransactions.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task AddTransactionAsync(FinancialTransaction transaction, CancellationToken ct = default) =>
        await _db.FinancialTransactions.AddAsync(transaction, ct);

    public async Task<decimal> GetTotalAmountAsync(TransactionType type, DateTime? fromUtc = null, DateTime? toUtc = null, CancellationToken ct = default)
    {
        var query = BuildTransactionFilter(fromUtc, toUtc, type, null, null);
        var amounts = await query.Select(t => t.Amount).ToListAsync(ct);
        return amounts.Sum();
    }

    public async Task<decimal> GetCategorySpentAsync(Guid categoryId, DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        var query = BuildTransactionFilter(fromUtc, toUtc, TransactionType.Expense, categoryId, null);
        var amounts = await query.Select(t => t.Amount).ToListAsync(ct);
        return amounts.Sum();
    }

    public async Task<IReadOnlyList<Budget>> GetBudgetsAsync(int year, int month, CancellationToken ct = default) =>
        await _db.Budgets
            .Where(b => b.Year == year && b.Month == month)
            .ToListAsync(ct);

    public async Task<Budget?> GetBudgetByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.Budgets.FirstOrDefaultAsync(b => b.Id == id, ct);

    public async Task<Budget?> GetBudgetByCategoryMonthAsync(Guid categoryId, int year, int month, CancellationToken ct = default) =>
        await _db.Budgets.FirstOrDefaultAsync(b => b.CategoryId == categoryId && b.Year == year && b.Month == month, ct);

    public async Task AddBudgetAsync(Budget budget, CancellationToken ct = default) =>
        await _db.Budgets.AddAsync(budget, ct);

    public async Task<IReadOnlyList<SavingsGoal>> GetSavingsGoalsAsync(CancellationToken ct = default) =>
        await _db.SavingsGoals.OrderBy(g => g.IsCompleted).ThenBy(g => g.TargetDate).ToListAsync(ct);

    public async Task<SavingsGoal?> GetSavingsGoalByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.SavingsGoals.FirstOrDefaultAsync(g => g.Id == id, ct);

    public async Task AddSavingsGoalAsync(SavingsGoal goal, CancellationToken ct = default) =>
        await _db.SavingsGoals.AddAsync(goal, ct);

    private IQueryable<FinancialTransaction> BuildTransactionFilter(
        DateTime? fromUtc,
        DateTime? toUtc,
        TransactionType? type,
        Guid? categoryId,
        string? search)
    {
        var query = _db.FinancialTransactions.AsQueryable();
        if (fromUtc.HasValue) query = query.Where(t => t.TransactionDateUtc >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(t => t.TransactionDateUtc < toUtc.Value);
        if (type.HasValue) query = query.Where(t => t.Type == type.Value);
        if (categoryId.HasValue) query = query.Where(t => t.CategoryId == categoryId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t =>
                t.Description.ToLower().Contains(term) ||
                t.CategoryNameSnapshot.ToLower().Contains(term) ||
                (t.Notes != null && t.Notes.ToLower().Contains(term)));
        }

        return query;
    }
}
