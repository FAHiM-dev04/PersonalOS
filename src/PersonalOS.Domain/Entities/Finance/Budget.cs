using PersonalOS.Domain.Common;

namespace PersonalOS.Domain.Entities.Finance;

public class Budget : BaseEntity
{
    public Guid CategoryId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal LimitAmount { get; set; }
    public int AlertThresholdPercent { get; set; } = 80;

    public TransactionCategory? Category { get; set; }

    public void Validate()
    {
        if (LimitAmount <= 0m)
        {
            throw new DomainException("Budget limit must be greater than zero.");
        }

        if (Month is < 1 or > 12)
        {
            throw new DomainException("Budget month must be between 1 and 12.");
        }

        if (AlertThresholdPercent is < 1 or > 100)
        {
            throw new DomainException("Alert threshold percentage must be between 1 and 100.");
        }
    }

    public decimal CalculateUsagePercent(decimal spentAmount)
    {
        if (LimitAmount <= 0m) return 0m;
        return Math.Round((spentAmount / LimitAmount) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    public bool IsThresholdReached(decimal spentAmount) =>
        CalculateUsagePercent(spentAmount) >= AlertThresholdPercent;
}
