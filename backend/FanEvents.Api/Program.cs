using FanEvents.Api.DAL;

// Must run before CreateBuilder: the builder snapshots the environment, and
// ASPNETCORE_URLS is read from it too.
EnvFile.Load();

var builder = WebApplication.CreateBuilder(args);

var frontendOrigin = builder.Configuration["FRONTEND_ORIGIN"] ?? "http://localhost:4200";

builder.Services.AddControllers();
builder.Services.AddSingleton<DatabaseHelper>();
builder.Services.AddSingleton<DatabaseMigrator>();
builder.Services.AddCors(options =>
    options.AddPolicy("AllowFrontend", policy =>
        policy.WithOrigins(frontendOrigin)
              .AllowAnyHeader()
              .AllowAnyMethod()));

var app = builder.Build();

app.Services.GetRequiredService<DatabaseMigrator>().Run();

app.UseCors("AllowFrontend");
app.MapControllers();
app.Run();

// Top-level statements compile to an internal Program class; this makes it
// visible so the test project can boot the real app via WebApplicationFactory.
public partial class Program { }
