using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default);
});

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default"), sql => sql.EnableRetryOnFailure()));

builder.Services.AddSingleton(new BlobServiceClient(builder.Configuration.GetConnectionString("Storage")));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var todosApi = app.MapGroup("/todos");
todosApi.MapGet("/", async (AppDbContext db) => await db.Todos.ToArrayAsync())
        .WithName("GetTodos");

todosApi.MapGet("/{id}", async Task<Results<Ok<Todo>, NotFound>> (int id, AppDbContext db) =>
    await db.Todos.FindAsync(id) is { } todo
        ? TypedResults.Ok(todo)
        : TypedResults.NotFound())
    .WithName("GetTodoById");
app.MapGet("/hello", () => "Hello from GitHub Actions!");

var imagesApi = app.MapGroup("/images");

imagesApi.MapPost("/", async (IFormFile file, BlobServiceClient blobServiceClient) =>
{
    string[] allowedContentTypes = ["image/jpeg", "image/png", "image/webp"];
    const long maxSizeBytes = 5 * 1024 * 1024;

    if (!allowedContentTypes.Contains(file.ContentType) || file.Length > maxSizeBytes)
    {
        return Results.BadRequest();
    }

    var containerClient = blobServiceClient.GetBlobContainerClient("images");
    await containerClient.CreateIfNotExistsAsync(PublicAccessType.None);

    var blobName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
    var blobClient = containerClient.GetBlobClient(blobName);

    await using var stream = file.OpenReadStream();
    await blobClient.UploadAsync(stream, new BlobHttpHeaders { ContentType = file.ContentType });

    return Results.Created($"/images/{blobName}", blobName);
})
.DisableAntiforgery();

imagesApi.MapGet("/", async (BlobServiceClient blobServiceClient) =>
{
    var containerClient = blobServiceClient.GetBlobContainerClient("images");
    if (!await containerClient.ExistsAsync())
    {
        return Array.Empty<string>();
    }

    var names = new List<string>();
    await foreach (var blobItem in containerClient.GetBlobsAsync())
    {
        names.Add(blobItem.Name);
    }

    return names.ToArray();
});

imagesApi.MapGet("/{name}", async (string name, BlobServiceClient blobServiceClient) =>
{
    var containerClient = blobServiceClient.GetBlobContainerClient("images");
    var blobClient = containerClient.GetBlobClient(name);

    if (!await blobClient.ExistsAsync())
    {
        return Results.NotFound();
    }

    var download = await blobClient.DownloadStreamingAsync();
    return Results.Stream(download.Value.Content, download.Value.Details.ContentType);
});

app.Run();

public record Todo(int Id, string? Title, DateOnly? DueBy = null, bool IsComplete = false);

[JsonSerializable(typeof(Todo[]))]
internal partial class AppJsonSerializerContext : JsonSerializerContext
{

}
