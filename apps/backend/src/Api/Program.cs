using System.Reflection;
using Api;
using Api.Configurations;
using Api.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var services = builder.Services;

services.AddAppSettings(builder.Configuration);
services.AddApiServices();
services.AddAuthServices();
services.AddPersistenceServices();

var app = builder.Build();

app.UseHttpConfiguration();
app.UseApiEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

// The build-time OpenAPI Generator runs this entry point: never touch the database then.
var isGeneratingOpenApi = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
if (!isGeneratingOpenApi)
{
    await app.Services.InitialiseDatabaseAsync();
}

app.Run();
