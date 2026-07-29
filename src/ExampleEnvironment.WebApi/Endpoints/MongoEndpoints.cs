using MongoDB.Bson;
using MongoDB.Driver;
using ExampleEnvironment.WebApi.Data;

namespace ExampleEnvironment.WebApi.Endpoints;

public static class MongoEndpoints
{
    private sealed class Log;

    public static IEndpointRouteBuilder MapMongoEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/mongo");

        group.MapPost("/", async (NoteCreateRequest request, IMongoDatabase database, ILogger<Log> logger) =>
        {
            var document = new NoteDocument
            {
                Title = request.Title,
                Content = request.Content,
                CreatedAt = DateTimeOffset.UtcNow,
            };

            await database.GetCollection<NoteDocument>("notes").InsertOneAsync(document);

            logger.LogInformation("Mongo note {NoteId} created with title {Title}", document.Id, document.Title);
            return Results.Created($"/mongo/{document.Id}", new { document.Id });
        });

        group.MapGet("/{id}", async (string id, IMongoDatabase database, ILogger<Log> logger) =>
        {
            if (!ObjectId.TryParse(id, out _))
            {
                return Results.BadRequest(new { error = "id must be a valid ObjectId" });
            }

            var document = await database.GetCollection<NoteDocument>("notes")
                .Find(d => d.Id == id)
                .FirstOrDefaultAsync();

            logger.LogInformation("Mongo note {NoteId} read (found: {Found})", id, document is not null);
            return document is null ? Results.NotFound() : Results.Ok(document);
        });

        return routes;
    }
}
