using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Application.Abstractions.Services;

namespace PersonalOS.Infrastructure.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _db;
    private readonly ILocalChangeNotifier? _changeNotifier;

    public UnitOfWork(ApplicationDbContext db, ILocalChangeNotifier? changeNotifier = null)
    {
        _db = db;
        _changeNotifier = changeNotifier;
    }

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var count = await _db.SaveChangesAsync(ct);
        if (count > 0 && _db.Database.CurrentTransaction is null)
        {
            _changeNotifier?.NotifyLocalDataChanged();
        }
        return count;
    }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken ct = default)
    {
        if (_db.Database.CurrentTransaction is not null)
        {
            await operation(ct);
            return;
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            await operation(ct);
            await tx.CommitAsync(ct);
            _changeNotifier?.NotifyLocalDataChanged();
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct = default)
    {
        if (_db.Database.CurrentTransaction is not null)
        {
            return await operation(ct);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await operation(ct);
            await tx.CommitAsync(ct);
            _changeNotifier?.NotifyLocalDataChanged();
            return result;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}
