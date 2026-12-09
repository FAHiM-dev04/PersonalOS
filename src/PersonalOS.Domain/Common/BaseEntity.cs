namespace PersonalOS.Domain.Common;

/// <summary>
/// Base entity with globally unique chronological identifier and offline-first sync metadata.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public long SyncVersion { get; set; } = 1;

    public void Touch(DateTime? utcNow = null)
    {
        UpdatedAtUtc = utcNow ?? DateTime.UtcNow;
        SyncVersion++;
    }

    public void MarkDeleted(DateTime? utcNow = null)
    {
        IsDeleted = true;
        Touch(utcNow);
    }
}
