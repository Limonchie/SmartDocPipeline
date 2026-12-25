namespace SmartDoc.Api.Messaging;

public interface IDocumentMessagePublisher
{
    Task PublishAsync(DocumentProcessingMessage message, CancellationToken cancellationToken);
}
