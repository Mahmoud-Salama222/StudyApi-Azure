using Microsoft.EntityFrameworkCore;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Todo> Todos => Set<Todo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Todo>().HasData(
            new Todo(1, "Walk the dog"),
            new Todo(2, "Learn Azure App Service", new DateOnly(2026, 12, 6), true),
            new Todo(3, "Connect API to Azure SQL", new DateOnly(2026, 12, 7))
        );
    }
}
