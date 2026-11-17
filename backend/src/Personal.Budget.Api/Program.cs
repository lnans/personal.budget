using Personal.Budget.Api;
using Personal.Budget.Api.Configurations;
using Personal.Budget.Api.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var services = builder.Services;

services.AddAppSettings(builder.Configuration);
services.AddApiServices();
services.AddPersistenceServices();

var app = builder.Build();

app.UseHttpConfiguration();
app.UseApiEndpoints();

await app.Services.InitialiseDatabaseAsync();

app.Run();
