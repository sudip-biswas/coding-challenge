using FanEvents.Api.DAL;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton<DatabaseHelper>();
builder.Services.AddCors(options =>
    options.AddPolicy("AllowFrontend", policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()));

var app = builder.Build();

using (var conn = app.Services.GetRequiredService<DatabaseHelper>().GetConnection())
{
    using var cmd = new NpgsqlCommand(@"
        CREATE TABLE IF NOT EXISTS rsvps (
            rsvp_id    SERIAL PRIMARY KEY,
            event_id   INT NOT NULL REFERENCES events(event_id) ON DELETE CASCADE,
            fan_name   VARCHAR(200) NOT NULL,
            email      VARCHAR(200) NOT NULL,
            created_at TIMESTAMP NOT NULL DEFAULT NOW(),
            UNIQUE (event_id, email)
        );", conn);
    cmd.ExecuteNonQuery();
}

app.UseCors("AllowFrontend");
app.MapControllers();
app.Run();
