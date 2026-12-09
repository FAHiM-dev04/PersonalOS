# PersonalOS

PersonalOS is an offline-first Windows desktop application (**.NET 10 LTS, WPF, C#, SQLite, Entity Framework Core**) for personal productivity, academic course & assignment management, personal finance tracking, and privacy-preserving study-time observation.

---

## Download & Use 

1. Go to the **Releases** page of this GitHub repository.
2. **Windows**: Download **`PersonalOS-Setup.exe`** (Windows Installer) or **`PersonalOS-win-x64-portable.zip`**.
3. **Android**: Download **`PersonalOS-Android.apk`** and install it on Android 8.0+.

---

## Account-Based Real-Time Sync (PC ↔ Android)

PersonalOS includes **`src/PersonalOS.SyncServer`** (ASP.NET Core 10 Web API + JWT Email Auth + SignalR + PostgreSQL/SQLite):

- **Run locally / LAN**:
  ```powershell
  dotnet run --project src/PersonalOS.SyncServer/PersonalOS.SyncServer.csproj --urls "http://0.0.0.0:5080"
  ```
- **Deploy to Cloud**: Deploy `src/PersonalOS.SyncServer/Dockerfile` to Render, Railway, Fly.io, or any VPS with `DATABASE_URL` (PostgreSQL) and `JWT_SIGNING_KEY`.
- Sign in with the **same email & password** on both Windows (`Settings → PersonalOS Account & Real-Time Sync`) and Android (`Settings → PersonalOS Account & Real-Time Sync`). Changes made on PC automatically update your phone in real time via SignalR WebSockets.

---

## Key Features

- **Dashboard**: Real-time tasks, habit success rate chart, calendar timeline, upcoming deadlines, monthly income/expense/balance, and study progress.
- **Academic Manager**: Semesters, courses, course resources, assignment deadlines, priority & status tracking, and examination schedules.
- **Financial Manager**: Income & expense ledger (`BDT ৳` default, configurable), monthly budgets with threshold alerts, savings goals, LiveCharts2 charts, and decimal-accurate balance calculations.
- **Study Time Observer**: Manual & Pomodoro timer, opt-in Win32 idle-aware activity observer (excludes idle time; never records keystrokes or screenshots), session review, goals, and analytics.
- **Personal Planner**: Calendar, recurring tasks linked to assignments, notes, habits, and reminders.
- **Reports & Backups**: QuestPDF & ClosedXML (`.pdf` / `.xlsx`) exports plus SQLite online backup, validation, and safe restore.

---

## Architecture (Clean Architecture / Modular Monolith)

```
PersonalOS.sln
├── .github/workflows/
│   └── build-and-release.yml    # Automated CI tests, win-x64 publish, Inno Setup installer & GitHub Release
├── installer/
│   └── PersonalOS.iss           # Inno Setup installer definition (PersonalOS-Setup.exe)
├── src/
│   ├── PersonalOS.Domain          # Pure entities, enums, domain rules (zero dependencies)
│   ├── PersonalOS.Application     # Services, DTOs, repository & infrastructure abstractions
│   ├── PersonalOS.Infrastructure  # EF Core SQLite DbContext, migrations, repositories, backup, reports, sync
│   ├── PersonalOS.Desktop         # WPF shell, Plus Jakarta Sans UI theme, MVVM ViewModels & Views
│   └── PersonalOS.SyncServer      # ASP.NET Core Web API + JWT Auth + SignalR real-time sync server
├── android/                       # Native Kotlin + Jetpack Compose + SQLite Android app
└── tests/
    └── PersonalOS.Tests           # xUnit unit & SQLite integration tests
```


