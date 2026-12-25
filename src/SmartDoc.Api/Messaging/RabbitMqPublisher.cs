using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace SmartDoc.Api.Messaging;

public sealed class RabbitMqPublisher(
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqPublisher> logger) : IDocumentMessagePublisher, IHostedService, IAsyncDisposable
{
    private readonly RabbitMqOptions _options = options.Value;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;
    private bool _disposed;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.Host,
            Port = _options.Port,
            UserName = _options.UserName,
            Password = _options.Password,
            VirtualHost = _options.VirtualHost,
            ClientProvidedName = "smartdoc-api"
        };

        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

        var deadLetterArgs = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = "doc_processing_dlx",
            ["x-dead-letter-routing-key"] = "dead"
        };

        await _channel.QueueDeclareAsync(
            queue: _options.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: deadLetterArgs,
            cancellationToken: cancellationToken);

        logger.LogInformation("RabbitMQ publisher connected; queue {QueueName} declared", _options.QueueName);
    }

    public async Task PublishAsync(DocumentProcessingMessage message, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_channel is null || !_channel.IsOpen)
                throw new InvalidOperationException("RabbitMQ channel is not available.");

            var body = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message);
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = message.DocumentId.ToString()
            };

            await _channel.BasicPublishAsync(
                exchange: "",
                routingKey: _options.QueueName,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => DisposeAsync().AsTask();

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await _gate.WaitAsync();
        try
        {
            if (_channel is not null) await _channel.DisposeAsync();
            if (_connection is not null) await _connection.DisposeAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error while disposing RabbitMQ resources");
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }
}
