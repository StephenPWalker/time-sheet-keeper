using Microsoft.EntityFrameworkCore;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.Core.Data;

public class TimeSheetDbContext(string databasePath) : DbContext
{
    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();

    public DbSet<AppSettings> Settings => Set<AppSettings>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlite($"Data Source={databasePath}");

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<TimeEntry>(e =>
        {
            e.HasIndex(x => x.Date);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Client).HasMaxLength(200);
        });

        model.Entity<AppSettings>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.CurrencySymbol).HasMaxLength(8);
        });
    }
}
