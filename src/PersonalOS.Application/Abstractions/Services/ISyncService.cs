using PersonalOS.Application.DTOs;

namespace PersonalOS.Application.Abstractions.Services;

public interface ILocalChangeNotifier
{
    void NotifyLocalDataChanged();
}

public interface ISyncService
{
    AccountSyncStatusDto CurrentStatus { get; }
    event EventHandler<AccountSyncStatusDto>? StatusChanged;
    event EventHandler? RemoteDataApplied;

    Task InitializeAsync(CancellationToken ct = default);
    Task<AccountSyncStatusDto> RegisterAsync(string serverUrl, string email, string password, string displayName, CancellationToken ct = default);
    Task<AccountSyncStatusDto> LoginAsync(string serverUrl, string email, string password, CancellationToken ct = default);
    Task LogoutAsync(CancellationToken ct = default);
    Task SyncNowAsync(CancellationToken ct = default);
}
