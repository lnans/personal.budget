using Personal.Budget.Api;
using Personal.Budget.Api.Common;
using Personal.Budget.Api.Configurations;
using Personal.Budget.Api.Generators;
using Personal.Budget.Api.Persistence;

new TypeScriptGenerator().GenerateTypeScriptFile(typeof(Program).Assembly, "");

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
builder.Configuration.AddEnvironmentVariables();

var appSettings = builder.Configuration.Get<AppSettings>()!;
var services = builder.Services;

services.AddSingleton(appSettings);
services.AddApiServices();
services.AddPersistenceServices(appSettings.Database);

var app = builder.Build();

app.UseApiEndpoints();
app.UseHttpConfiguration();

await app.Services.InitialiseDatabaseAsync();

app.Run();
