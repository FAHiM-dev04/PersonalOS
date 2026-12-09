using PersonalOS.Domain.Enums;

namespace PersonalOS.Application.DTOs;

public sealed record FinanceOverviewDto(
    string CurrencySymbol,
    decimal TotalLifetimeBalance,
    decimal MonthIncome,
    decimal MonthExpenses,
    decimal MonthNetSavings,
    decimal TotalSavingsGoalsAccumulated,
    IReadOnlyList<CategoryBreakdownDto> ExpenseByCategory,
    IReadOnlyList<MonthlyComparisonDto> MonthlyTrend,
    IReadOnlyList<BudgetStatusDto> Budgets,
    IReadOnlyList<SavingsGoalDto> SavingsGoals);

public sealed record CategoryBreakdownDto(
    Guid CategoryId,
    string CategoryName,
    string ColorHex,
    decimal Amount,
    decimal Percentage);

public sealed record MonthlyComparisonDto(
    int Year,
    int Month,
    string Label,
    decimal Income,
    decimal Expense,
    decimal Net);

public sealed record TransactionDto(
    Guid Id,
    TransactionType Type,
    decimal Amount,
    string CurrencyCode,
    Guid CategoryId,
    string CategoryName,
    string CategoryColorHex,
    DateTime TransactionDateLocal,
    PaymentMethod PaymentMethod,
    string Description,
    string? Notes,
    string? ReceiptPath,
    Guid? SavingsGoalId);

public sealed record SaveTransactionRequest(
    Guid? Id,
    TransactionType Type,
    decimal Amount,
    Guid CategoryId,
    DateTime TransactionDateLocal,
    PaymentMethod PaymentMethod,
    string Description,
    string? Notes,
    string? ReceiptPath,
    Guid? SavingsGoalId);

public sealed record BudgetStatusDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string CategoryColorHex,
    int Year,
    int Month,
    decimal LimitAmount,
    decimal SpentAmount,
    decimal RemainingAmount,
    decimal UsagePercent,
    int AlertThresholdPercent,
    bool IsThresholdReached,
    bool IsExceeded);

public sealed record SaveBudgetRequest(
    Guid? Id,
    Guid CategoryId,
    int Year,
    int Month,
    decimal LimitAmount,
    int AlertThresholdPercent);

public sealed record SavingsGoalDto(
    Guid Id,
    string Title,
    decimal TargetAmount,
    decimal CurrentAmount,
    decimal ProgressPercent,
    DateOnly? TargetDate,
    string ColorHex,
    string? Notes,
    bool IsCompleted);

public sealed record SaveSavingsGoalRequest(
    Guid? Id,
    string Title,
    decimal TargetAmount,
    DateOnly? TargetDate,
    string ColorHex,
    string? Notes);
