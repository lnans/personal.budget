using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Personal.Budget.Api.Persistence.Entities;

namespace Personal.Budget.Api.Persistence;

internal class AppDbContext : DbContext
{
    public DbSet<Tag> Tags => Set<Tag>();

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        base.OnModelCreating(modelBuilder);
    }
}
