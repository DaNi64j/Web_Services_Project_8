using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Services;

var builder = WebApplication.CreateBuilder(args);

var connString = Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=utility_billing.db";

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connString));
builder.Services.AddScoped<BillingService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Utility Billing API",
        Version = "v1",
        Description = "Веб-сервис учёта коммунальных показаний, начислений и оплат (Билет №8 - Satbayev University)"
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var billing = scope.ServiceProvider.GetRequiredService<BillingService>();
    await DbSeeder.SeedAsync(db, billing);
}

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

app.MapGet("/api/v1/health", () => Results.Ok(new
{
    status = "ok",
    service = "Utility Billing API",
    version = "1.0.0"
}));

app.MapPost("/api/v1/demo/reset", async (AppDbContext db, BillingService billing) =>
{
    await DbSeeder.SeedAsync(db, billing, reset: true);
    return Results.Ok(new { message = "Демо-данные сброшены в исходное состояние." });
});

app.MapControllers();

app.Run();
