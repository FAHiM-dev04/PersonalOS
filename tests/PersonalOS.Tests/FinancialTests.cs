using PersonalOS.Application.DTOs;
using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Finance;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Tests;

public sealed class FinancialTests
{
    [Fact]
    public async Task IncomeExpenseAndLifetimeBalance_AreCalculatedWithDecimalAccuracy()
    {
        await using var harnessHolder = new AsyncDisposableHarness();
        var h = harnessHolder.Harness;
        await h.InitializeAsync();

        var incomeCat = (await h.FinanceService.GetCategoriesAsync(TransactionType.Income)).First();
        var expenseCat = (await h.FinanceService.GetCategoriesAsync(TransactionType.Expense)).First();

        // Older month transaction (October 2026)
        await h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
            null, TransactionType.Income, 15000.25m, incomeCat.Id,
            new DateTime(2026, 10, 15, 10, 0, 0, DateTimeKind.Local),
            PaymentMethod.BankTransfer, "October Stipend", null, null, null));

        // Current month transactions (December 2026)
        await h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
            null, TransactionType.Income, 25000.50m, incomeCat.Id,
            new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Local),
            PaymentMethod.BankTransfer, "December Salary", null, null, null));

        await h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
            null, TransactionType.Expense, 4320.75m, expenseCat.Id,
            new DateTime(2026, 12, 5, 15, 0, 0, DateTimeKind.Local),
            PaymentMethod.Cash, "Textbooks", null, null, null));

        var decOverview = await h.FinanceService.GetOverviewAsync(2026, 12);

        Assert.Equal("৳", decOverview.CurrencySymbol);
        Assert.Equal(25000.50m, decOverview.MonthIncome);
        Assert.Equal(4320.75m, decOverview.MonthExpenses);
        Assert.Equal(20679.75m, decOverview.MonthNetSavings);
        // Lifetime balance includes October + December transactions!
        Assert.Equal(35680.00m, decOverview.TotalLifetimeBalance);
    }

    [Fact]
    public async Task SaveTransaction_RejectsZeroOrNegativeAmount()
    {
        await using var harnessHolder = new AsyncDisposableHarness();
        var h = harnessHolder.Harness;
        await h.InitializeAsync();

        var expenseCat = (await h.FinanceService.GetCategoriesAsync(TransactionType.Expense)).First();

        await Assert.ThrowsAsync<DomainException>(() =>
            h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
                null, TransactionType.Expense, -100m, expenseCat.Id,
                DateTime.Now, PaymentMethod.Cash, "Invalid", null, null, null)));

        await Assert.ThrowsAsync<DomainException>(() =>
            h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
                null, TransactionType.Expense, 0m, expenseCat.Id,
                DateTime.Now, PaymentMethod.Cash, "Zero", null, null, null)));
    }

    [Fact]
    public void Budget_CalculatesUsagePercentAndThresholdAccurately()
    {
        var budget = new Budget
        {
            CategoryId = Guid.NewGuid(),
            Year = 2026,
            Month = 12,
            LimitAmount = 5000m,
            AlertThresholdPercent = 80
        };

        Assert.Equal(79.90m, budget.CalculateUsagePercent(3995m));
        Assert.False(budget.IsThresholdReached(3995m));
        Assert.Equal(80.00m, budget.CalculateUsagePercent(4000m));
        Assert.True(budget.IsThresholdReached(4000m));
    }

    [Fact]
    public async Task EditingCategory_PreservesHistoricalTransactions()
    {
        await using var harnessHolder = new AsyncDisposableHarness();
        var h = harnessHolder.Harness;
        await h.InitializeAsync();

        var cat = await h.FinanceService.SaveCategoryAsync(null, "Research Books", TransactionType.Expense, "#A8C7FA", "Book");
        await h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
            null, TransactionType.Expense, 1250m, cat.Id,
            new DateTime(2026, 12, 4, 11, 0, 0, DateTimeKind.Local),
            PaymentMethod.Cash, "Compilers Book", null, null, null));

        // Rename category
        await h.FinanceService.SaveCategoryAsync(cat.Id, "Academic Textbooks", TransactionType.Expense, "#E6927E", "Book");

        var (items, total) = await h.FinanceService.GetTransactionsPagedAsync(1, 10, categoryId: cat.Id);
        Assert.Equal(1, total);
        Assert.Equal("Academic Textbooks", items[0].CategoryName);
        Assert.Equal(1250m, items[0].Amount);
    }

    [Fact]
    public async Task SavingsGoal_DepositAndWithdrawAreAtomicAndValidated()
    {
        await using var harnessHolder = new AsyncDisposableHarness();
        var h = harnessHolder.Harness;
        await h.InitializeAsync();

        var goal = await h.FinanceService.SaveSavingsGoalAsync(new SaveSavingsGoalRequest(
            null, "Laptop Fund", 100000m, new DateOnly(2027, 6, 1), "#A8C7FA", null));

        var incomeCat = (await h.FinanceService.GetCategoriesAsync(TransactionType.Income)).First();
        await h.FinanceService.SaveTransactionAsync(new SaveTransactionRequest(
            null, TransactionType.Income, 30000m, incomeCat.Id,
            new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Local),
            PaymentMethod.BankTransfer, "Bonus to Laptop Fund", null, null, goal.Id));

        var goalsAfterDeposit = await h.FinanceService.GetSavingsGoalsAsync();
        Assert.Equal(30000m, goalsAfterDeposit.Single().CurrentAmount);
        Assert.Equal(30m, goalsAfterDeposit.Single().ProgressPercent);

        await Assert.ThrowsAsync<DomainException>(() =>
            h.FinanceService.ContributeToSavingsGoalAsync(goal.Id, 50000m, isWithdraw: true, null));
    }
}

internal sealed class AsyncDisposableHarness : IAsyncDisposable
{
    public SqliteTestHarness Harness { get; } = new();
    public ValueTask DisposeAsync() => new(Harness.DisposeAsync());
}
