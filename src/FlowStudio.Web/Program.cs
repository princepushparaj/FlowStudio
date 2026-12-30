using FlowStudio.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages();
var connectionString = builder.Configuration.GetConnectionString("Flow");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Set ConnectionStrings:Flow (for example via ConnectionStrings__Flow) to a PostgreSQL connection string.");
builder.Services.AddDbContextFactory<FlowDbContext>(o => o.UseNpgsql(connectionString));
var app = builder.Build();
await using (var db = await app.Services.GetRequiredService<IDbContextFactory<FlowDbContext>>().CreateDbContextAsync())
    await db.Database.MigrateAsync();
app.MapRazorPages();
app.Run();
