namespace ExampleEnvironment.WebApi.Messaging;

public record DirectMessage(Guid MessageId, string Text, DateTimeOffset SentAt);

public record BroadcastMessage(Guid MessageId, string Text, DateTimeOffset SentAt);

public record EchoRequest(string Text);

public record EchoResponse(string Text, DateTimeOffset HandledAt);
