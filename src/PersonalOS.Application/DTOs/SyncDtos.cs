namespace PersonalOS.Application.DTOs;

public sealed record RegisterAccountRequest(string Email, string Password, string DisplayName);
public sealed record LoginAccountRequest(string Email, string Password);

public sealed record AuthResponse(
    string Token,
    Guid UserId,
    string Email,
    string DisplayName,
    DateTime ExpiresAtUtc);

public sealed record SyncRecordDto(
    string EntityType,
    string EntityId,
    long UpdatedAtUtcMs,
    long SyncVersion,
    bool IsDeleted,
    string PayloadJson);

public sealed record SyncExchangeRequest(
    long LastSyncedCursor,
    string? ClientConnectionId,
    IReadOnlyList<SyncRecordDto> Changes);

public sealed record SyncExchangeResponse(
    long CurrentCursor,
    int AcceptedChangesCount,
    IReadOnlyList<SyncRecordDto> Changes);

public sealed record AccountSyncStatusDto(
    bool IsSignedIn,
    string ServerUrl,
    string? Email,
    string? DisplayName,
    bool IsRealtimeConnected,
    bool IsSyncing,
    DateTime? LastSyncedLocal,
    string? LastError);
