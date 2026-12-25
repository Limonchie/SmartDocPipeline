namespace SmartDoc.Api.Messaging;

public sealed record DocumentProcessingMessage(Guid DocumentId, string FileName);
