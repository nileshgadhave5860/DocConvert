using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Backend.BAL.Contracts;
using Backend.api.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace PdfToImage.Tests;

public class PdfUploadHttpTests
{
    [Fact]
    public async Task Upload_ExposesBinaryFileAndAcceptsMultipartPdf()
    {
        var service = new UploadService();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers().AddApplicationPart(typeof(PdfToImageController).Assembly);
        builder.Services.AddOpenApi();
        builder.Services.AddSingleton<IPdfToImageService>(service);
        await using var app = builder.Build();
        app.MapControllers();
        app.MapOpenApi();
        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        using var client = new HttpClient { BaseAddress = new Uri(addresses.Addresses.Single()) };
        using var schema = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var root = schema.RootElement;
        var pdf = root.GetProperty("paths").GetProperty("/api/PdfToImage/upload")
            .GetProperty("post").GetProperty("requestBody").GetProperty("content")
            .GetProperty("multipart/form-data").GetProperty("schema")
            .GetProperty("properties").GetProperty("pdf");
        string reference = pdf.GetProperty("$ref").GetString()!;
        var fileSchema = root.GetProperty("components").GetProperty("schemas")
            .GetProperty(reference.Split('/').Last());
        Assert.Equal("string", fileSchema.GetProperty("type").GetString());
        Assert.Equal("binary", fileSchema.GetProperty("format").GetString());

        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent([37, 80, 68, 70]);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "pdf", "document.pdf");

        using var response = await client.PostAsync("/api/PdfToImage/upload", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("document.pdf", service.FileName);
        Assert.NotNull(response.Headers.Location);
    }

    private sealed class UploadService : IPdfToImageService
    {
        public string? FileName { get; private set; }

        public Task<Guid> UploadPdfAsync(IFormFile pdf, CancellationToken cancellationToken)
        {
            FileName = pdf.FileName;
            return Task.FromResult(Guid.NewGuid());
        }

        public PdfToImageStatus? GetStatus(Guid id) => null;
        public PdfToImageArchive? GetImagesArchive(Guid id) => null;
        public void DeleteJob(Guid id) { }
    }
}
