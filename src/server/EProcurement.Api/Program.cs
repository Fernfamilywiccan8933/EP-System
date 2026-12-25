using Microsoft.AspNetCore.DataProtection;
using EProcurement.Api;
using EProcurement.Api.Controllers;
using EProcurement.Api.Tenancy;
using EProcurement.Application;
using EProcurement.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddDataProtection().SetApplicationName("EProcurement");
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApi(builder.Configuration, builder.Environment);
builder.Services.AddScoped<LocalAdvisoryClient>();
builder.Services.AddHttpClient(BidAdvisoryController.ClientName, client =>
{
    client.BaseAddress = new Uri("http://127.0.0.1:8001/");
    client.Timeout = TimeSpan.FromSeconds(120);
    client.MaxResponseContentBufferSize = 64 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    UseProxy = false,
});
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
}

var app = builder.Build();

app.UseExceptionHandler();
app.UseRateLimiter();
var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
if (corsOrigins.Length > 0)
{
    app.UseCors("spa");
}

app.UseAuthentication();
app.UseMiddleware<EntityTenantMiddleware>();
app.UseMiddleware<SupplierOrganizationMiddleware>();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Json(new { status = "healthy" }));
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Run();

/// <summary>Exposes the implicit Program class for integration tests.</summary>
public partial class Program;
