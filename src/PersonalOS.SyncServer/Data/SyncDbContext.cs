using Microsoft.EntityFrameworkCore;

namespace PersonalOS.SyncServer.Data;

public sealed class UserAccount
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string NormalizedEmail { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = "Scholar";
    public string PasswordHash { get; set; } = string.Empty;
    public long CurrentCursor { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class SyncEntityRecord
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public long UpdatedAtUtcMs { get; set; }
    public long SyncVersion { get; set; }
    public bool IsDeleted { get; set; }
    public long ServerSequence { get; set; }
    public string PayloadJson { get; set; } = "{}";
}

public sealed class SyncDbContext : DbContext
{
    public SyncDbContext(DbContextOptions<SyncDbContext> options) : base(options)
    {
    }

    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<SyncEntityRecord> SyncRecords => Set<SyncEntityRecord>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<UserAccount>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
        });

        b.Entity<SyncEntityRecord>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.EntityType).HasMaxLength(64).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(128).IsRequired();
            e.HasIndex(x => new { x.UserId, x.EntityType, x.EntityId }).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ServerSequence });
        });
    }
}
