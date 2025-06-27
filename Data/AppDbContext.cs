using ClassFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace ClassFlow.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Entry> Entries { get; set; } = null!;
} 