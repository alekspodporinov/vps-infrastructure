using MassTransit;

namespace ExampleEnvironment.WebApi.Messaging;

public class DirectMessageConsumer(ILogger<DirectMessageConsumer> logger) : IConsumer<DirectMessage>
{
    public Task Consume(ConsumeContext<DirectMessage> context)
    {
        var message = context.Message;
        logger.LogInformation(
            "Direct consumer received {MessageId} \"{Text}\" after {DeliveryMs:F0} ms",
            message.MessageId, message.Text, (DateTimeOffset.UtcNow - message.SentAt).TotalMilliseconds);
        return Task.CompletedTask;
    }
}
