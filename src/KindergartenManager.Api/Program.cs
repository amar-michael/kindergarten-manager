using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using System.Threading.RateLimiting;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Services: what the application needs, created on demand ----

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("KindergartenManager")));

builder.Services.AddScoped<SchoolYears>();
builder.Services.AddScoped<SettingsReader>();
builder.Services.AddScoped<LatePickupCatalog>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<RegistrationForms>();
builder.Services.AddScoped<EmailSender>();
builder.Services.AddSingleton<PdfDocuments>();
builder.Services.AddScoped<Calendars>();
builder.Services.AddScoped<KindergartenManager.Api.Controllers.FormsController>();
builder.Services.AddHostedService<VisitReminders>();

// The public signing page (no login) answers each address at most 20 times a minute,
// so that the codes in the links cannot be guessed by trying many.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("public", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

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

// A school year that was not opened yet is the user's mistake, not a crash:
// it is answered as 400 with a message the screens can show.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception e) when (e is SchoolYearNotOpenException or FormRuleException && !context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { title = "One or more validation errors occurred.", status = 400, detail = e.Message });
    }
});

app.UseRateLimiter();
app.MapControllers();

app.Run();
