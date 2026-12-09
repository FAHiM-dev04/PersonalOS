using PersonalOS.Domain.Common;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.Finance;

public class TransactionCategory : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public TransactionType Type { get; set; }
    public string ColorHex { get; set; } = "#92D5C6";
    public string IconKey { get; set; } = "TagOutline";
    public bool IsSystemDefault { get; set; }
    public bool IsArchived { get; set; }

    public ICollection<FinancialTransaction> Transactions { get; set; } = new List<FinancialTransaction>();
    public ICollection<Budget> Budgets { get; set; } = new List<Budget>();
}
