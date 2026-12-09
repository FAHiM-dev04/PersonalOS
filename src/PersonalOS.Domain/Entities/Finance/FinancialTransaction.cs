using PersonalOS.Domain.Common;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.Finance;

public class FinancialTransaction : BaseEntity
{
    public TransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "BDT";
    public Guid CategoryId { get; set; }
    public string CategoryNameSnapshot { get; set; } = string.Empty;
    public DateTime TransactionDateUtc { get; set; } = DateTime.UtcNow;
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
    public string Description { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? ReceiptPath { get; set; }
    public Guid? SavingsGoalId { get; set; }

    public TransactionCategory? Category { get; set; }
    public SavingsGoal? SavingsGoal { get; set; }

    public void Validate()
    {
        if (Amount <= 0m)
        {
            throw new DomainException("Transaction amount must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(Description))
        {
            throw new DomainException("Transaction description is required.");
        }

        if (CategoryId == Guid.Empty)
        {
            throw new DomainException("Transaction category is required.");
        }
    }
}
