using Microsoft.EntityFrameworkCore;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.Core.Data;

/// <summary>Client name with the rate most recently used for it.</summary>
public record KnownClient(string Name, decimal LastRate);

/// <summary>All database access for the app. Each call uses a short-lived context.</summary>
public class TimeSheetRepository
{
    private readonly string _databasePath;

    public TimeSheetRepository(string databasePath)
    {
        _databasePath = databasePath;
        var dir = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        using var db = Open();
        db.Database.EnsureCreated();
        UpgradeSchema(db);
    }

    /// <summary>
    /// Adds columns introduced after the first release to existing databases.
    /// (EnsureCreated only creates missing databases; it never alters existing tables.)
    /// </summary>
    private static void UpgradeSchema(TimeSheetDbContext db)
    {
        AddColumnIfMissing(db, "Settings", "ThemeMode", "INTEGER NOT NULL DEFAULT 0");
    }

    private static void AddColumnIfMissing(TimeSheetDbContext db, string table, string column, string definition)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
            conn.Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}'";
            if (Convert.ToInt64(cmd.ExecuteScalar()) > 0)
                return;
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition}";
            cmd.ExecuteNonQuery();
        }
    }

    public string DatabasePath => _databasePath;

    public static string DefaultDatabasePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
            "TimeSheetKeeper",
            "timesheet.db");

    private TimeSheetDbContext Open() => new(_databasePath);

    public List<TimeEntry> GetEntries(DateOnly from, DateOnly to)
    {
        using var db = Open();
        return db.TimeEntries.AsNoTracking()
            .Where(e => e.Date >= from && e.Date <= to)
            .AsEnumerable()
            .OrderBy(e => e.Date).ThenBy(e => e.StartTime ?? TimeOnly.MaxValue).ThenBy(e => e.Id)
            .ToList();
    }

    public List<TimeEntry> GetEntriesForYear(int year) =>
        GetEntries(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

    public TimeEntry Add(TimeEntry entry)
    {
        using var db = Open();
        var copy = entry.Clone();
        copy.Id = 0;
        db.TimeEntries.Add(copy);
        db.SaveChanges();
        return copy;
    }

    public void Update(TimeEntry entry)
    {
        using var db = Open();
        db.TimeEntries.Update(entry.Clone());
        db.SaveChanges();
    }

    public void Delete(int id)
    {
        using var db = Open();
        db.TimeEntries.Where(e => e.Id == id).ExecuteDelete();
    }

    public List<KnownClient> GetKnownClients()
    {
        using var db = Open();
        return db.TimeEntries.AsNoTracking()
            .Where(e => e.Client != null && e.Client != "")
            .AsEnumerable()
            .GroupBy(e => e.Client!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var latest = g.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id).First();
                return new KnownClient(latest.Client!.Trim(), latest.Rate);
            })
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public AppSettings GetSettings()
    {
        using var db = Open();
        return db.Settings.AsNoTracking().FirstOrDefault(s => s.Id == AppSettings.SingletonId) ?? new AppSettings();
    }

    public void SaveThemeMode(ThemeMode mode)
    {
        var settings = GetSettings();
        settings.ThemeMode = mode;
        SaveSettings(settings);
    }

    public void SaveSettings(AppSettings settings)
    {
        using var db = Open();
        settings.Id = AppSettings.SingletonId;
        if (db.Settings.Any(s => s.Id == AppSettings.SingletonId))
            db.Settings.Update(settings);
        else
            db.Settings.Add(settings);
        db.SaveChanges();
    }
}
