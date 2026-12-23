using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Services: what the application needs, created on demand ----

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("KindergartenManager")));

builder.Services.AddScoped<SettingsReader>();

builder.Services.AddControllers().AddJsonOptions(options =>
{
    // Enums as text ("Percent") instead of numbers (2), so the JSON is readable.
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    // Hebrew as Hebrew letters instead of \u05D0-style escapes.
    options.JsonSerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
});

builder.Services.AddOpenApi();

var app = builder.Build();

// ---- Pipeline: what happens to every request, in order ----

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                 // the API description, at /openapi/v1.json
}
else
{
    app.UseHttpsRedirection();
}

app.MapControllers();

app.Run();
