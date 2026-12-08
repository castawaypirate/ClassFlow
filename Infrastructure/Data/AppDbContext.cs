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

        // Compare Subjects by contents rather than by reference, so change tracking
        // notices items being added, removed or reordered in the same list instance
        var subjectsComparer = new ValueComparer<List<string>?>(
            (a, b) => a == null ? b == null : b != null && a.SequenceEqual(b),
            v => v == null ? 0 : v.Aggregate(0, (hash, s) => HashCode.Combine(hash, s)),
            v => v == null ? null : v.ToList());

        // Configure JSON conversion for Subjects property
        modelBuilder.Entity<Entry>()
            .Property(e => e.Subjects)
            .HasConversion(
                // Convert from List<string> to JSON string for storage
                v => v == null || v.Count == 0 ? null : JsonConvert.SerializeObject(v),
                // Convert from JSON string to List<string> when reading
                v => string.IsNullOrEmpty(v) ? new List<string>() : JsonConvert.DeserializeObject<List<string>>(v) ?? new List<string>(),
                subjectsComparer
            )
            .HasColumnType("TEXT"); // Explicitly set column type for SQLite
    }
}