using PersonalOS.Domain.Common;

namespace PersonalOS.Domain.Entities.Finance;

public class SavingsGoal : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public decimal TargetAmount { get; set; }
    public decimal CurrentAmount { get; set; }
    public DateOnly? TargetDate { get; set; }
    public string ColorHex { get; set; } = "#A8C7FA";
    public string? Notes { get; set; }
    public bool IsCompleted { get; set; }

    public ICollection<FinancialTransaction> Transactions { get; set; } = new List<FinancialTransaction>();

    public void Deposit(decimal amount, DateTime utcNow)
    {
        if (amount <= 0m)
        {
            throw new DomainException("Deposit amount must be greater than zero.");
        }

        CurrentAmount += amount;
        if (TargetAmount > 0m && CurrentAmount >= TargetAmount)
        {
            IsCompleted = true;
        }

        Touch(utcNow);
    }

    public void Withdraw(decimal amount, DateTime utcNow)
    {
        if (amount <= 0m)
        {
            throw new DomainException("Withdrawal amount must be greater than zero.");
        }

        if (amount > CurrentAmount)
        {
            throw new DomainException("Cannot withdraw more than current savings amount.");
        }

        CurrentAmount -= amount;
        if (CurrentAmount < TargetAmount)
        {
            IsCompleted = false;
        }

        Touch(utcNow);
    }

    public decimal ProgressPercent =>
        TargetAmount <= 0m
            ? 0m
            : Math.Min(100m, Math.Round((CurrentAmount / TargetAmount) * 100m, 2, MidpointRounding.AwayFromZero));
}
