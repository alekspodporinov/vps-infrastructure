using ExampleEnvironment.WebApi.Data;

namespace ExampleEnvironment.WebApi.Endpoints;

public record NoteCreateRequest(string Title, string Content);

public static class PostgresEndpoints
{
    private sealed class Log;

    public static IEndpointRouteBuilder MapPostgresEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/postgres");

        group.MapPost("/", async (NoteCreateRequest request, AppDbContext dbContext, ILogger<Log> logger) =>
        {
            var note = new Note
            {
                Id = Guid.NewGuid(),
                Title = request.Title,
                Content = request.Content,
                CreatedAt = DateTimeOffset.UtcNow,
            };

            dbContext.Notes.Add(note);
            await dbContext.SaveChangesAsync();

            logger.LogInformation("Postgres note {NoteId} created with title {Title}", note.Id, note.Title);
            return Results.Created($"/postgres/{note.Id}", new { note.Id });
        });

        group.MapGet("/{id:guid}", async (Guid id, AppDbContext dbContext, ILogger<Log> logger) =>
        {
            var note = await dbContext.Notes.FindAsync(id);
            logger.LogInformation("Postgres note {NoteId} read (found: {Found})", id, note is not null);
            return note is null ? Results.NotFound() : Results.Ok(note);
        });

        return routes;
    }
}
