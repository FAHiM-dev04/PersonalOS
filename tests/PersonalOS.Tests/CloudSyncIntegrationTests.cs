using System.Diagnostics;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PersonalOS.Application;
using PersonalOS.Application.DTOs;
using PersonalOS.Application.Services;
using PersonalOS.Domain.Enums;
using PersonalOS.Infrastructure;
using PersonalOS.Infrastructure.Persistence;
using PersonalOS.Infrastructure.Services;

namespace PersonalOS.Tests;

public sealed class CloudSyncIntegrationTests
{
    [Fact]
    public async Task SameEmailOnTwoDevices_SyncsAutomaticallyViaSignalR()
    {
        var serverDll = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "PersonalOS.SyncServer", "bin", "Debug", "net10.0", "PersonalOS.SyncServer.dll"));

        if (!File.Exists(serverDll))
        {
            serverDll = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..", "..",
                "src", "PersonalOS.SyncServer", "bin", "Release", "net10.0", "PersonalOS.SyncServer.dll"));
        }

        Assert.True(File.Exists(serverDll), $"SyncServer binary not found at {serverDll}");

        var port = GetFreePort();
        var serverUrl = $"http://127.0.0.1:{port}";
        var serverWorkDir = Path.Combine(Path.GetTempPath(), "PersonalOS_SyncServerTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(serverWorkDir);

        var psi = new ProcessStartInfo("dotnet", $"\"{serverDll}\" --urls \"{serverUrl}\"")
        {
            WorkingDirectory = serverWorkDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["SYNC_DATA_DIR"] = serverWorkDir;

        using var serverProc = Process.Start(psi)!;
        try
        {
            // Wait for /health
            using var probe = new HttpClient();
            bool ready = false;
            for (int i = 0; i < 30; i++)
            {
                try
                {
                    var res = await probe.GetAsync($"{serverUrl}/health");
                    if (res.IsSuccessStatusCode) { ready = true; break; }
                }
                catch { /* server booting */ }
                await Task.Delay(250);
            }
            Assert.True(ready, "SyncServer did not become healthy in time.");

            var dirA = Path.Combine(serverWorkDir, "DeviceA");
            var dirB = Path.Combine(serverWorkDir, "DeviceB");
            Directory.CreateDirectory(dirA);
            Directory.CreateDirectory(dirB);

            await using var providerA = BuildDeviceProvider(Path.Combine(dirA, "a.db"));
            await using var providerB = BuildDeviceProvider(Path.Combine(dirB, "b.db"));

            await InitializeDbAsync(providerA);
            await InitializeDbAsync(providerB);

            var syncA = providerA.GetRequiredService<CloudSyncService>();
            var syncB = providerB.GetRequiredService<CloudSyncService>();

            // Device A registers email; Device B logs in with the SAME email
            var testEmail = $"fahim+{Guid.NewGuid():N}@personalos.test";
            await syncA.RegisterAsync(serverUrl, testEmail, "Secret123!", "Fahim");
            await syncB.LoginAsync(serverUrl, testEmail, "Secret123!");

            Assert.True(syncA.CurrentStatus.IsRealtimeConnected);
            Assert.True(syncB.CurrentStatus.IsRealtimeConnected);

            // Attach signal listener AFTER initial login sync completes
            var remoteSignalB = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            syncB.RemoteDataApplied += (_, _) => remoteSignalB.TrySetResult(true);

            // Device A creates a PlannerTask & Expense locally -> UnitOfWork auto-notifies CloudSyncService
            using (var scopeA = providerA.CreateScope())
            {
                var plannerA = scopeA.ServiceProvider.GetRequiredService<PlannerService>();
                await plannerA.SaveTaskAsync(new SavePlannerTaskRequest(
                    null, "Review Sync Architecture", "Verify PC to Phone", "Academic",
                    DateOnly.FromDateTime(DateTime.Today), new TimeOnly(10, 0), null,
                    PriorityLevel.High, TaskRecurrence.None, null, null, "#E6927E"));

                var financeA = scopeA.ServiceProvider.GetRequiredService<FinanceService>();
                var expCat = (await financeA.GetCategoriesAsync(TransactionType.Expense)).First();
                await financeA.SaveTransactionAsync(new SaveTransactionRequest(
                    null, TransactionType.Expense, 450.75m, expCat.Id, DateTime.Now,
                    PaymentMethod.Cash, "Coffee & Notes", null, null, null));

                var settingsA = scopeA.ServiceProvider.GetRequiredService<SettingsService>();
                var snapA = await settingsA.GetSettingsAsync(dirA);
                await settingsA.SaveSettingsAsync(snapA with { UserDisplayName = "Fahim Shahriar" });
            }

            // Wait for SignalR push to automatically trigger Device B pull (up to 10s)
            var completed = await Task.WhenAny(remoteSignalB.Task, Task.Delay(TimeSpan.FromSeconds(10)));
            Assert.Equal(remoteSignalB.Task, completed);

            using (var scopeB = providerB.CreateScope())
            {
                var plannerB = scopeB.ServiceProvider.GetRequiredService<PlannerService>();
                var tasksB = await plannerB.GetTasksAsync();
                Assert.Contains(tasksB, t => t.Title == "Review Sync Architecture");

                var financeB = scopeB.ServiceProvider.GetRequiredService<FinanceService>();
                var (txsB, totalB) = await financeB.GetTransactionsPagedAsync(1, 10);
                Assert.Equal(1, totalB);
                Assert.Equal(450.75m, txsB[0].Amount);
                Assert.Equal("Coffee & Notes", txsB[0].Description);

                var settingsB = scopeB.ServiceProvider.GetRequiredService<SettingsService>();
                var snapB = await settingsB.GetSettingsAsync(dirB);
                Assert.Equal("Fahim Shahriar", snapB.UserDisplayName);
            }
        }
        finally
        {
            if (!serverProc.HasExited) serverProc.Kill(entireProcessTree: true);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(serverWorkDir, recursive: true); } catch { /* ignore */ }
        }
    }

    private static ServiceProvider BuildDeviceProvider(string dbPath)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddInfrastructureServices(dbPath);
        return services.BuildServiceProvider();
    }

    private static async Task InitializeDbAsync(ServiceProvider sp)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await DatabaseInitializer.InitializeAsync(db);
    }

    private static int GetFreePort()
    {
        using var l = new TcpListener(System.Net.IPAddress.Loopback, 0);
        l.Start();
        return ((System.Net.IPEndPoint)l.LocalEndpoint).Port;
    }
}
