using MassTransit;
using MassTransit.Mediator;
using ExampleEnvironment.WebApi.Messaging;

namespace ExampleEnvironment.WebApi.Endpoints;

public record RabbitSendRequest(string Text, int? DelaySeconds);

public record MediatorEchoRequest(string Text);

public static class RabbitEndpoints
{
    private sealed class Log;

    private static readonly Uri DirectQueue = new("queue:direct-message");

    public static IEndpointRouteBuilder MapRabbitEndpoints(this IEndpointRouteBuilder routes)
    {
        var rabbit = routes.MapGroup("/rabbit");

        rabbit.MapPost("/direct", async (RabbitSendRequest request,
            ISendEndpointProvider sendEndpointProvider, IMessageScheduler scheduler, ILogger<Log> logger) =>
        {
            var message = new DirectMessage(Guid.NewGuid(), request.Text, DateTimeOffset.UtcNow);

            if (request.DelaySeconds is > 0)
            {
                await scheduler.ScheduleSend(DirectQueue,
                    DateTime.UtcNow.AddSeconds(request.DelaySeconds.Value), message);
            }
            else
            {
                var endpoint = await sendEndpointProvider.GetSendEndpoint(DirectQueue);
                await endpoint.Send(message);
            }

            logger.LogInformation("Direct message {MessageId} sent (delay: {DelaySeconds}s)",
                message.MessageId, request.DelaySeconds ?? 0);
            return Results.Accepted(value: new { message.MessageId, delaySeconds = request.DelaySeconds ?? 0 });
        });

        rabbit.MapPost("/fanout", async (RabbitSendRequest request,
            IPublishEndpoint publishEndpoint, IMessageScheduler scheduler, ILogger<Log> logger) =>
        {
            var message = new BroadcastMessage(Guid.NewGuid(), request.Text, DateTimeOffset.UtcNow);

            if (request.DelaySeconds is > 0)
            {
                await scheduler.SchedulePublish(
                    DateTime.UtcNow.AddSeconds(request.DelaySeconds.Value), message);
            }
            else
            {
                await publishEndpoint.Publish(message);
            }

            logger.LogInformation("Broadcast message {MessageId} published (delay: {DelaySeconds}s)",
                message.MessageId, request.DelaySeconds ?? 0);
            return Results.Accepted(value: new { message.MessageId, delaySeconds = request.DelaySeconds ?? 0 });
        });

        routes.MapPost("/mediator/echo", async (MediatorEchoRequest request, IMediator mediator, ILogger<Log> logger) =>
        {
            var client = mediator.CreateRequestClient<EchoRequest>();
            var response = await client.GetResponse<EchoResponse>(new EchoRequest(request.Text));

            logger.LogInformation("Mediator echo round-trip completed for \"{Text}\"", request.Text);
            return Results.Ok(response.Message);
        });

        return routes;
    }
}
