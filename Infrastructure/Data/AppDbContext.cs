using ClassFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Newtonsoft.Json;

namespace ClassFlow.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Entry> Entries { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure JSON conversion for Subjects property
        modelBuilder.Entity<Entry>()
            .Property(e => e.Subjects)
            .HasConversion(
                // Convert from List<string> to JSON string for storage
                v => v == null || v.Count == 0 ? null : JsonConvert.SerializeObject(v),
                // Convert from JSON string to List<string> when reading
                v => string.IsNullOrEmpty(v) ? new List<string>() : JsonConvert.DeserializeObject<List<string>>(v) ?? new List<string>()
            )
            .HasColumnType("TEXT") // Explicitly set column type for SQLite
            .Metadata.SetValueComparer(new ValueComparer<List<string>>(
                (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
                c => c == null ? 0 : c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
                c => c == null ? new List<string>() : c.ToList()
            ));
    }
} 