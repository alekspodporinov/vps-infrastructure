using Microsoft.EntityFrameworkCore;

namespace ExampleEnvironment.WebApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();
}
