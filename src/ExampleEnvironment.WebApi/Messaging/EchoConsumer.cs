using MassTransit;

namespace ExampleEnvironment.WebApi.Messaging;

public class EchoConsumer(ILogger<EchoConsumer> logger) : IConsumer<EchoRequest>
{
    public async Task Consume(ConsumeContext<EchoRequest> context)
    {
        logger.LogInformation("Mediator echo consumer handled \"{Text}\"", context.Message.Text);
        await context.RespondAsync(new EchoResponse(context.Message.Text, DateTimeOffset.UtcNow));
    }
}
