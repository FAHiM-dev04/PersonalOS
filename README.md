# PersonalOS

PersonalOS is an offline-first Windows desktop application (**.NET 10 LTS, WPF, C#, SQLite, Entity Framework Core**) for personal productivity, academic course & assignment management, personal finance tracking, and privacy-preserving study-time observation.

---

## Download & Use (For End Users — No Coding Required)

1. Go to the **Releases** page of this GitHub repository.
2. Download **`PersonalOS-Setup.exe`** (Windows Installer) or **`PersonalOS-win-x64-portable.zip`** (portable single-file `.exe`).
3. Run **`PersonalOS-Setup.exe`** and launch **PersonalOS**.

> **System Requirements**: Windows 10 or Windows 11 (64-bit). No separate .NET runtime installation is required for the released builds.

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
│   ├── PersonalOS.Infrastructure  # EF Core SQLite DbContext, migrations, repositories, backup, reports, observer
│   └── PersonalOS.Desktop         # WPF shell, Plus Jakarta Sans UI theme, MVVM ViewModels & Views
└── tests/
    └── PersonalOS.Tests           # xUnit unit & SQLite integration tests
```

## Data Storage & Privacy

- **SQLite Database**: `%LOCALAPPDATA%\PersonalOS\Data\personalos.db` (WAL mode + foreign keys enforced).
- **Backups**: `%LOCALAPPDATA%\PersonalOS\Backups\` using SQLite's online `BackupDatabase` API with `PRAGMA integrity_check` validation and automatic pre-restore safety snapshots.
- **Logs**: `%LOCALAPPDATA%\PersonalOS\Logs\personalos-.log` via Serilog.
- **Study Observer Privacy**: Opt-in only; inspects system idle time (`GetLastInputInfo`) and active foreground process name locally. Never records keystrokes, passwords, or screenshots, and never transmits data externally.

---

## Build from Source (For Developers)

```powershell
# 1. Restore & run xUnit tests
dotnet restore PersonalOS.sln -r win-x64
dotnet test PersonalOS.sln -c Release --no-restore

# 2. Run the WPF Desktop app
dotnet run --project src/PersonalOS.Desktop/PersonalOS.Desktop.csproj

# 3. Publish self-contained win-x64 executable (+ Inno Setup installer if ISCC.exe is installed)
.\publish.ps1
```
