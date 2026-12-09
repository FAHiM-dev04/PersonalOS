using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PersonalOS.Application.DTOs;
using PersonalOS.SyncServer.Data;
using PersonalOS.SyncServer.Hubs;
using PersonalOS.SyncServer.Services;

var builder = WebApplication.CreateBuilder(args);

if (int.TryParse(Environment.GetEnvironmentVariable("PORT"), out var cloudPort) && cloudPort > 0)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{cloudPort}");
}

var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtOptions = jwtSection.Get<JwtOptions>() ?? new JwtOptions();
var envJwtKey = Environment.GetEnvironmentVariable("JWT_SIGNING_KEY");
if (!string.IsNullOrWhiteSpace(envJwtKey))
{
    jwtOptions.SigningKey = envJwtKey;
}
builder.Services.Configure<JwtOptions>(opt =>
{
    opt.SigningKey = jwtOptions.SigningKey;
    opt.Issuer = jwtOptions.Issuer;
    opt.Audience = jwtOptions.Audience;
    opt.ExpirationDays = jwtOptions.ExpirationDays;
});

// Database: PostgreSQL (DATABASE_URL or ConnectionStrings:Postgres) or local SQLite fallback
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL")
                  ?? builder.Configuration.GetConnectionString("Postgres");

builder.Services.AddDbContext<SyncDbContext>(options =>
{
    if (!string.IsNullOrWhiteSpace(databaseUrl))
    {
        var npgsqlConn = databaseUrl.StartsWith("postgres", StringComparison.OrdinalIgnoreCase)
            ? ConvertPostgresUri(databaseUrl)
            : databaseUrl;
        options.UseNpgsql(npgsqlConn);
    }
    else
    {
        var dataDir = Environment.GetEnvironmentVariable("SYNC_DATA_DIR")
                      ?? Path.Combine(AppContext.BaseDirectory, "data");
        Directory.CreateDirectory(dataDir);
        options.UseSqlite($"Data Source={Path.Combine(dataDir, "syncserver.db")}");
    }
});

builder.Services.AddScoped<IPasswordHasher<UserAccount>, PasswordHasher<UserAccount>>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSignalR();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey))
        };

        // Allow SignalR WebSocket clients to authenticate via ?access_token=
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/sync"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();
app.UseForwardedHeaders();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SyncDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "PersonalOS.SyncServer", utc = DateTime.UtcNow }));

app.MapPost("/api/auth/register", async (
    RegisterAccountRequest req,
    SyncDbContext db,
    IPasswordHasher<UserAccount> hasher,
    JwtTokenService tokens) =>
{
    var email = req.Email.Trim();
    if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        return Results.BadRequest(new { error = "Valid email address is required." });
    if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
        return Results.BadRequest(new { error = "Password must be at least 6 characters." });

    var norm = email.ToUpperInvariant();
    if (await db.Users.AnyAsync(u => u.NormalizedEmail == norm))
        return Results.Conflict(new { error = "An account with this email already exists." });

    var user = new UserAccount
    {
        Email = email.ToLowerInvariant(),
        NormalizedEmail = norm,
        DisplayName = string.IsNullOrWhiteSpace(req.DisplayName) ? email.Split('@')[0] : req.DisplayName.Trim()
    };
    user.PasswordHash = hasher.HashPassword(user, req.Password);

    db.Users.Add(user);
    await db.SaveChangesAsync();

    var (jwt, exp) = tokens.GenerateToken(user);
    return Results.Ok(new AuthResponse(jwt, user.Id, user.Email, user.DisplayName, exp));
});

app.MapPost("/api/auth/login", async (
    LoginAccountRequest req,
    SyncDbContext db,
    IPasswordHasher<UserAccount> hasher,
    JwtTokenService tokens) =>
{
    var norm = req.Email.Trim().ToUpperInvariant();
    var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == norm);
    if (user is null)
        return Results.Unauthorized();

    var result = hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
    if (result == PasswordVerificationResult.Failed)
        return Results.Unauthorized();

    var (jwt, exp) = tokens.GenerateToken(user);
    return Results.Ok(new AuthResponse(jwt, user.Id, user.Email, user.DisplayName, exp));
});

app.MapGet("/api/auth/me", async (ClaimsPrincipal principal, SyncDbContext db) =>
{
    var userId = GetUserId(principal);
    if (userId is null) return Results.Unauthorized();
    var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId.Value);
    return user is null
        ? Results.Unauthorized()
        : Results.Ok(new { user.Id, user.Email, user.DisplayName, user.CurrentCursor });
}).RequireAuthorization();

app.MapPost("/api/sync/exchange", async (
    SyncExchangeRequest req,
    ClaimsPrincipal principal,
    SyncDbContext db,
    IHubContext<SyncHub> hub,
    CancellationToken ct) =>
{
    var userId = GetUserId(principal);
    if (userId is null) return Results.Unauthorized();

    await using var tx = await db.Database.BeginTransactionAsync(ct);
    var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct);
    if (user is null) return Results.Unauthorized();

    var existingRecords = await db.SyncRecords
        .Where(r => r.UserId == userId.Value)
        .ToDictionaryAsync(r => (r.EntityType, r.EntityId), ct);

    int acceptedCount = 0;
    foreach (var incoming in req.Changes)
    {
        if (string.IsNullOrWhiteSpace(incoming.EntityType) || string.IsNullOrWhiteSpace(incoming.EntityId))
            continue;

        var key = (incoming.EntityType, incoming.EntityId);
        if (!existingRecords.TryGetValue(key, out var existing))
        {
            user.CurrentCursor++;
            var record = new SyncEntityRecord
            {
                UserId = userId.Value,
                EntityType = incoming.EntityType,
                EntityId = incoming.EntityId,
                UpdatedAtUtcMs = incoming.UpdatedAtUtcMs,
                SyncVersion = incoming.SyncVersion,
                IsDeleted = incoming.IsDeleted,
                ServerSequence = user.CurrentCursor,
                PayloadJson = incoming.PayloadJson
            };
            db.SyncRecords.Add(record);
            existingRecords[key] = record;
            acceptedCount++;
        }
        else if (incoming.UpdatedAtUtcMs > existing.UpdatedAtUtcMs ||
                 (incoming.UpdatedAtUtcMs == existing.UpdatedAtUtcMs && incoming.SyncVersion > existing.SyncVersion))
        {
            user.CurrentCursor++;
            existing.UpdatedAtUtcMs = incoming.UpdatedAtUtcMs;
            existing.SyncVersion = incoming.SyncVersion;
            existing.IsDeleted = incoming.IsDeleted;
            existing.ServerSequence = user.CurrentCursor;
            existing.PayloadJson = incoming.PayloadJson;
            acceptedCount++;
        }
    }

    await db.SaveChangesAsync(ct);
    await tx.CommitAsync(ct);

    // Fetch all records newer than client's cursor
    var delta = await db.SyncRecords
        .AsNoTracking()
        .Where(r => r.UserId == userId.Value && r.ServerSequence > req.LastSyncedCursor)
        .OrderBy(r => r.ServerSequence)
        .Select(r => new SyncRecordDto(r.EntityType, r.EntityId, r.UpdatedAtUtcMs, r.SyncVersion, r.IsDeleted, r.PayloadJson))
        .ToListAsync(ct);

    if (acceptedCount > 0)
    {
        var group = SyncHub.GroupName(userId.Value);
        if (!string.IsNullOrWhiteSpace(req.ClientConnectionId))
            await hub.Clients.GroupExcept(group, req.ClientConnectionId).SendAsync("SyncRequired", user.CurrentCursor, ct);
        else
            await hub.Clients.Group(group).SendAsync("SyncRequired", user.CurrentCursor, ct);
    }

    return Results.Ok(new SyncExchangeResponse(user.CurrentCursor, acceptedCount, delta));
}).RequireAuthorization();

app.MapHub<SyncHub>("/hubs/sync");

app.Run();

static Guid? GetUserId(ClaimsPrincipal principal)
{
    var sub = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
    return Guid.TryParse(sub, out var id) ? id : null;
}

static string ConvertPostgresUri(string uriStr)
{
    var uri = new Uri(uriStr);
    var userInfo = uri.UserInfo.Split(':', 2);
    var username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "";
    var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
    var port = uri.Port > 0 ? uri.Port : 5432;
    return $"Host={uri.Host};Port={port};Database={uri.AbsolutePath.TrimStart('/')};Username={username};Password={password};SSL Mode=Prefer;Trust Server Certificate=true";
}

public partial class Program { }
