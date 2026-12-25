using Microsoft.EntityFrameworkCore;
using SmartDoc.Api.Data;
using SmartDoc.Api.Messaging;
using SmartDoc.Api.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException("ConnectionStrings:Postgres is required.")));

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddSingleton<IDocumentMessagePublisher>(sp => sp.GetRequiredService<RabbitMqPublisher>());
builder.Services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<RabbitMqPublisher>());

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>();
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GlobalExceptionHandler");
        if (feature?.Error is not null)
            logger.LogError(feature.Error, "Unhandled request exception at {Path}", context.Request.Path);

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "An unexpected server error occurred." });
    });
});

try
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
}
catch (Exception ex)
{
    app.Logger.LogCritical(ex, "Database initialization failed");
    throw;
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/api/documents", async (
    IFormFile? file,
    AppDbContext db,
    IDocumentMessagePublisher publisher,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    if (file is null || file.Length == 0)
        return Results.BadRequest(new { error = "A non-empty file is required in form field 'file'." });

    const long maxFileSize = 10 * 1024 * 1024;
    if (file.Length > maxFileSize)
        return Results.BadRequest(new { error = "Maximum file size is 10 MiB." });

    var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (extension is not ".pdf" and not ".txt")
        return Results.BadRequest(new { error = "Only .pdf and .txt files are supported." });

    var id = Guid.NewGuid();
    var safeFileName = $"{id:N}{extension}";
    var document = new Document
    {
        Id = id,
        FileName = safeFileName,
        Status = DocumentStatuses.Processing,
        CreatedAt = DateTime.UtcNow
    };

    db.Documents.Add(document);
    await db.SaveChangesAsync(cancellationToken);

    try
    {
        await publisher.PublishAsync(new DocumentProcessingMessage(id, safeFileName), cancellationToken);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to publish processing message for document {DocumentId}", id);
        document.Status = DocumentStatuses.Failed;
        await db.SaveChangesAsync(CancellationToken.None);
        return Results.Problem(
            title: "Document was registered but could not be queued.",
            statusCode: StatusCodes.Status503ServiceUnavailable,
            extensions: new Dictionary<string, object?> { ["documentId"] = id });
    }

    logger.LogInformation("Document {DocumentId} accepted as {FileName}", id, safeFileName);
    return Results.Accepted($"/api/documents/{id}", new
    {
        documentId = id,
        fileName = safeFileName,
        status = document.Status
    });
})
.DisableAntiforgery();

app.MapGet("/api/documents/{id:guid}", async (Guid id, AppDbContext db, CancellationToken cancellationToken) =>
{
    var document = await db.Documents.AsNoTracking()
        .Where(x => x.Id == id)
        .Select(x => new { documentId = x.Id, fileName = x.FileName, status = x.Status, createdAt = x.CreatedAt })
        .FirstOrDefaultAsync(cancellationToken);

    return document is null ? Results.NotFound(new { error = "Document not found." }) : Results.Ok(document);
});

app.Run();

public partial class Program { }
