using Backend.BAL.Contracts;
using Backend.BAL.Services;
using Backend.Tools.ExcelToPdf;
using Backend.Tools.ImageToPdf.Contracts;
using Backend.Tools.ImageToPdf.Services;
using Backend.Tools.PdfToImage.Contracts;
using Backend.Tools.PdfToImage.Services;
using Backend.Tools.PdfToExcel;
using Backend.Tools.PdfToMarkdown;
using Backend.Tools.PdfToPowerPoint;
using Backend.Tools.PdfToWord.Contracts;
using Backend.Tools.PdfToWord.Services;
using Backend.Tools.WordToPdf.Contracts;
using Backend.Tools.WordToPdf.Services;
using Backend.Tools.PowerPointToPdf;
using Backend.Tools.PdfOperations;
using Backend.Tools.PdfSecurity;
using Backend.Tools.PdfOptimize;
using Backend.Tools.PdfOcr;
using Backend.Tools.PdfSign;
using NSwag.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins("https://docconvert.mastercode.in")
            .AllowAnyMethod()
            .AllowAnyHeader()));
builder.Services.AddSingleton<IPdfOperations, PdfOperations>();
builder.Services.AddSingleton<IPdfSecurity, PdfSecurity>();
builder.Services.AddSingleton<IPdfSign, PdfSign>();
builder.Services.AddSingleton<IPdfOptimize>(_ =>
    new PdfOptimize(builder.Configuration["Qpdf:Executable"] ?? "qpdf"));
builder.Services.AddSingleton<IPdfOcr>(sp => new PdfOcr(
    sp.GetRequiredService<IPdfToImageConvert>(),
    builder.Configuration["Tesseract:DataPath"] ?? Path.Combine(builder.Environment.ContentRootPath, "tessdata")));
builder.Services.AddSingleton(TimeProvider.System);
string officeExecutable = builder.Configuration["LibreOffice:Executable"] ??
    (OperatingSystem.IsWindows() ? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LibreOffice", "program", "soffice.exe") : "soffice");
builder.Services.AddSingleton<IWordToPdfConvert>(_ => new WordToPdfConvert(officeExecutable));
builder.Services.AddSingleton<IPdfToWordConvert, PdfToWordConvert>();
builder.Services.AddSingleton(_ => new PowerPointToPdfConvert(officeExecutable));
builder.Services.AddSingleton(_ => new ExcelToPdfConvert(officeExecutable));
builder.Services.AddSingleton(sp => new PdfToPowerPointConvert(sp.GetRequiredService<IPdfToImageConvert>(), officeExecutable));
builder.Services.AddSingleton<PdfToExcelConvert>();
builder.Services.AddSingleton<PdfToMarkdownConvert>();
builder.Services.AddSingleton<IDocumentConversionService>(sp => new DocumentConversionService(
    sp.GetRequiredService<IWordToPdfConvert>(),
    sp.GetRequiredService<IPdfToWordConvert>(),
    sp.GetRequiredService<PowerPointToPdfConvert>(),
    sp.GetRequiredService<ExcelToPdfConvert>(),
    sp.GetRequiredService<PdfToPowerPointConvert>(),
    sp.GetRequiredService<PdfToExcelConvert>(),
    sp.GetRequiredService<PdfToMarkdownConvert>(),
    sp.GetRequiredService<ILogger<DocumentConversionService>>(),
    builder.Configuration["Storage:Root"] ?? Path.Combine(builder.Environment.ContentRootPath, "storage")));
builder.Services.AddSingleton<IPdfToImageService>(sp => new PdfToImageService(
    sp.GetRequiredService<IPdfToImageConvert>(),
    sp.GetRequiredService<ILogger<PdfToImageService>>(),
    builder.Configuration["Storage:PdfToImageRoot"] ??
        Path.Combine(builder.Configuration["Storage:Root"] ??
            Path.Combine(builder.Environment.ContentRootPath, "storage"), "pdf-to-image")));
builder.Services.AddSingleton<IPdfToImageConvert, PdfToImageConvert>();
builder.Services.AddSingleton<IImageToPdfService>(sp => new ImageToPdfService(
    sp.GetRequiredService<IImageToPdfConvert>(),
    sp.GetRequiredService<ILogger<ImageToPdfService>>(),
    builder.Configuration["Storage:Root"] ?? Path.Combine(builder.Environment.ContentRootPath, "storage")));
builder.Services.AddSingleton<IImageToPdfConvert, ImageToPdfConvert>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUi(options =>
        options.SwaggerRoutes.Add(new SwaggerUiRoute("API v1", "/openapi/v1.json")));
}

app.UseHttpsRedirection();
app.UseCors("Frontend");
app.MapControllers();


app.Run();

