using MassTransit;

namespace ExampleEnvironment.WebApi.Messaging;

public class BroadcastFirstConsumer(ILogger<BroadcastFirstConsumer> logger) : IConsumer<BroadcastMessage>
{
    public Task Consume(ConsumeContext<BroadcastMessage> context)
    {
        var message = context.Message;
        logger.LogInformation(
            "Broadcast consumer ONE received {MessageId} \"{Text}\" after {DeliveryMs:F0} ms",
            message.MessageId, message.Text, (DateTimeOffset.UtcNow - message.SentAt).TotalMilliseconds);
        return Task.CompletedTask;
    }
}

public class BroadcastSecondConsumer(ILogger<BroadcastSecondConsumer> logger) : IConsumer<BroadcastMessage>
{
    public Task Consume(ConsumeContext<BroadcastMessage> context)
    {
        var message = context.Message;
        logger.LogInformation(
            "Broadcast consumer TWO received {MessageId} \"{Text}\" after {DeliveryMs:F0} ms",
            message.MessageId, message.Text, (DateTimeOffset.UtcNow - message.SentAt).TotalMilliseconds);
        return Task.CompletedTask;
    }
}
