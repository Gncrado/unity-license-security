
using Microsoft.EntityFrameworkCore;
using LicenseServer.Api.Models;

namespace LicenseServer.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<License> Licenses => Set<License>();
    public DbSet<GameSession> GameSessions => Set<GameSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        modelBuilder.Entity<License>()
            .HasIndex(l => l.UserId)
            .IsUnique();

        modelBuilder.Entity<License>()
            .HasOne<User>()
            .WithOne()
            .HasForeignKey<License>(l => l.UserId);

        modelBuilder.Entity<GameSession>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.UserId);

        modelBuilder.Entity<GameSession>()
            .HasIndex(s => s.RequestId)
            .IsUnique();
    }
}
