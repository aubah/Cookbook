using Cookbook.Infrastructure.Persistence;
using Cookbook.Infrastructure.Recipes;
using Cookbook.Infrastructure.Settings;
using Cookbook.Web;
using Cookbook.Web.Health;
using Cookbook.Web.Startup;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.WebEncoders;
using System.Text.Encodings.Web;
using System.Text.Unicode;

// SPEC §6.9: a CLI command that must never start the server or touch the database.
if (args is [HashPasswordCommand.Name, ..])
{
    Environment.ExitCode = HashPasswordCommand.RunOnConsole();
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddHardening();

builder.Services.AddDbContext<CookbookDbContext>((services, options) =>
    options.UseSqlite(DatabaseStartup.GetConnectionString(services.GetRequiredService<IConfiguration>())));
builder.Services.AddHealthChecks().AddDbContextCheck<CookbookDbContext>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new DisplayTimeZone(
    TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["Ui:TimeZone"] ?? "Europe/Sofia")));
builder.Services.AddScoped<RecipeStore>();
builder.Services.AddScoped<SettingsStore>();
builder.Services.AddRecipeParser(builder.Configuration);
builder.Services.AddOwnerAuthentication(builder.Configuration);
// Recipes are often Bulgarian: emit Cyrillic as-is instead of &#x...; entities (output stays HTML-safe).
builder.Services.Configure<WebEncoderOptions>(options =>
    options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

await app.MigrateDatabaseAsync();
app.WarnIfDisabled();

app.UseForwardedHeaders();
app.UseHardening();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgery();
app.MapHealthChecks("/health", new() { ResponseWriter = HealthResponseWriter.WriteAsync }).AllowAnonymous();
app.MapControllers();

await app.RunAsync();

public partial class Program;
