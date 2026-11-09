using EProcurement.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.MapGet("/health", () => Results.Json(new { status = "healthy" }));

app.Run();

/// <summary>Exposes the implicit Program class for integration tests.</summary>
public partial class Program;
