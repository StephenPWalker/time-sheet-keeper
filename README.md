# Time Sheet Keeper

A desktop timesheet app built with C# / .NET 8 and Avalonia. Log your work as time slot "cards" on a year calendar,
set weekly and monthly income goals, get a day-by-day plan for reaching them, and export well-formatted Excel timesheets.

## Features

- **Year calendar.** All 12 months at a glance, with each day shaded by hours worked. Hover a day for its total and click it to open it.
- **Time slot cards.** Each slot has a description, client/project, date, optional from and to times, duration, rate and notes.
  Set the from and to times and the hours and minutes are worked out for you; change the hours or minutes and the to time
  follows. A to time earlier than the from time counts as the next day.
  Durations are entered to the minute as hours + minutes (e.g. 1h 40m); you can also type decimal hours such as `1.75`
  into the Hours box and it becomes 1h 45m. The amount is calculated for you. Quick buttons (15m to 8h). New slots start where the last one
  ended, and picking a client you've used before fills in its last rate. Cards can be edited, copied or deleted
  (delete asks for confirmation).
- **Goals & Settings.** Weekly and monthly income goals, default hourly rate, maximum hours per day, working days, currency
  symbol, and your name for exports. It warns you when your goals don't fit your working week.
- **Planner.**
  - For this week and this month: earned vs. goal, hours still needed, and free capacity.
  - A day-by-day plan that spreads the remaining hours evenly (in quarter hours) over the remaining working days,
    without going over your daily maximum.
  - Tells you if you're ahead of or behind pace. When the goal doesn't fit, it suggests options: the rate you'd need,
    using non-working days, or changing your limits.
  - Recommendations: what this week needs for the *monthly* goal to stay on track, which client pays best (and how
    many hours that saves), and which clients pay below your rate.
  - Click "Plan at this rate" on any client to re-plan at that rate, or pick a different "plan from" date.
- **Dark mode.** Use the toggle in the header, or choose *Match system / Light / Dark* under Goals & Settings →
  Appearance. It applies instantly and is remembered between runs.
- **Export to .xlsx**
  - *Month:* summary (hours, earnings, goal %, average rate), a filterable table of every slot with totals, and
    breakdowns by week (against your weekly goal) and by client.
  - *Year:* a year summary (each month against your monthly goal, with data bars), a client breakdown, an "All Entries"
    sheet, and one sheet per month you worked.
  - Durations appear as decimal hours (1h 40m = 1.67) so they multiply by the rate; amounts use the exact minutes.
  - Totals are live formulas, and sheets are set up for printing (landscape, 1 page wide, repeated header row, page
    numbers). Tested in LibreOffice as well as through ClosedXML.

## Running

Requires the [.NET SDK](https://dotnet.microsoft.com/download) 8.0 or later (the app targets .NET 8 LTS).

```bash
dotnet run --project src/TimeSheetKeeper.App
```

### Building a Windows .exe

`dotnet build` produces `.dll` files plus a launcher for the OS you build on, so building on Linux or macOS gives no
`.exe`. To get a standalone Windows executable, publish it:

```powershell
.\publish.ps1            # Windows (PowerShell)
```
```bash
./publish.sh             # Linux / macOS
```

This creates **`publish/win-x64/TimeSheetKeeper.exe`**, a single self-contained file (~50 MB) that runs on 64-bit
Windows 10/11 without .NET installed. Copy it anywhere and double-click it. For other platforms pass a runtime, e.g.
`./publish.sh win-arm64`, `linux-x64`, `osx-arm64`.

If the window is blank or black (can happen in VMs, over Remote Desktop, or with broken graphics drivers), start it
with `TimeSheetKeeper.exe --software-rendering`.

Run the tests:

```bash
dotnet test
```

## Data

Everything is stored in a local SQLite database (via Entity Framework Core):

| OS      | Location                                                  |
|---------|-----------------------------------------------------------|
| Windows | `%APPDATA%\TimeSheetKeeper\timesheet.db`                  |
| macOS   | `~/Library/Application Support/TimeSheetKeeper/timesheet.db` (or `~/.config/...`, depending on the .NET version) |
| Linux   | `~/.config/TimeSheetKeeper/timesheet.db`                  |

Set the `TIMESHEET_DB` environment variable to use a different file (useful for testing, or to keep the database in a
synced folder). To back up, copy the file.

Exports default to `Documents/Timesheets`. If the system save dialog isn't available (some minimal Linux desktops),
files are saved there automatically and the app shows the path.

## Project layout

```
src/TimeSheetKeeper.Core   Models, EF Core database + repository, GoalPlanner, SpreadsheetExporter (no UI code)
src/TimeSheetKeeper.App    Avalonia UI (MVVM with CommunityToolkit.Mvvm): Calendar, Planner, Goals & Settings, Export
tests/TimeSheetKeeper.Tests  xUnit tests for the planner, exporter and database layer
```

## Notes / possible next steps

- The schema is created with `EnsureCreated()`. New columns added later are applied to existing databases by the small
  `UpgradeSchema` step in `TimeSheetRepository`. For bigger model changes, switch to EF Core migrations.
- Weeks start on Monday.
- Ideas: per-month goal overrides, public holidays in the planner, saved client rate presets, CSV/PDF export.
