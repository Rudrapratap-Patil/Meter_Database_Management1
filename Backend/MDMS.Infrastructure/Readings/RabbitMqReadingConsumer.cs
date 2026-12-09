using System.Text.Json;
using MDMS.Application.BillingContracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace MDMS.Infrastructure.Readings;

public sealed class RabbitMqReadingConsumer(
    IConfiguration configuration,
    IServiceScopeFactory scopes,
    ILogger<RabbitMqReadingConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var uri = configuration["RabbitMq:Uri"] ?? Environment.GetEnvironmentVariable("RABBITMQ_URL");
        if (string.IsNullOrWhiteSpace(uri))
        {
            logger.LogWarning("RabbitMQ reading consumer is disabled; configure RabbitMq:Uri or RABBITMQ_URL.");
            return;
        }
        var queue = configuration["RabbitMq:ReadingQueue"] ?? "mdms.meter-readings";
        var factory = new ConnectionFactory { Uri = new Uri(uri), ClientProvidedName = "MDMS reading processor" };

        while (!stoppingToken.IsCancellationRequested)
        {
            IConnection? connection = null;
            IChannel? channel = null;
            try
            {
                connection = await factory.CreateConnectionAsync(stoppingToken);
                channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
                    arguments: null, cancellationToken: stoppingToken);
                await channel.BasicQosAsync(0, 1, false, stoppingToken);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        var input = JsonSerializer.Deserialize<MeterReadingInput>(delivery.Body.Span,
                            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                            ?? throw new JsonException("Empty reading message.");
                        await using var scope = scopes.CreateAsyncScope();
                        var processor = scope.ServiceProvider.GetRequiredService<IMeterReadingIngestionService>();
                        await processor.ProcessAsync(input, stoppingToken);
                        await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogError(ex, "Failed to process a RabbitMQ meter reading.");
                        await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                    }
                };
                await channel.BasicConsumeAsync(queue, autoAck: false, consumer, stoppingToken);
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "RabbitMQ is unavailable; the reading consumer will retry in 10 seconds.");
                try { await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            }
            finally
            {
                if (channel is not null) await channel.DisposeAsync();
                if (connection is not null) await connection.DisposeAsync();
            }
        }
    }
}
