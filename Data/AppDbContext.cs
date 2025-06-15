using HourBook.Models;
using Microsoft.EntityFrameworkCore;

namespace HourBook.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Entry> Entries { get; set; } = null!;
} 