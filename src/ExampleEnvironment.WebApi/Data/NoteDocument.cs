using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ExampleEnvironment.WebApi.Data;

public class NoteDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public required string Title { get; set; }
    public required string Content { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
