using System.Reflection;
using Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Api.Persistence;

internal class AppDbContext : DbContext
{
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<User> Users => Set<User>();

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        base.OnModelCreating(modelBuilder);
    }
}
