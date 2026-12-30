using FlowStudio.Application;
using FlowStudio.Engine;
using FlowStudio.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Flow");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Set ConnectionStrings:Flow (for example via ConnectionStrings__Flow) to a PostgreSQL connection string.");
var bridge = builder.Configuration.GetSection("Bridge").Get<BridgeOptions>() ?? new();
builder.Services
    .AddDbContextFactory<FlowDbContext>(o => o.UseNpgsql(connectionString))
    .AddSingleton(bridge)
    .AddSingleton<IMediaGenerator, ExtensionBridge>()
    .AddSingleton<VideoComposer>()
    .AddHostedService<RunWorker>();
builder.Build().Run();
