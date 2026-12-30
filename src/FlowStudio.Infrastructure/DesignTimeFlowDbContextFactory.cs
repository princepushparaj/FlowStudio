using FlowStudio.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

public sealed class DesignTimeFlowDbContextFactory : IDesignTimeDbContextFactory<FlowDbContext>
{
    public FlowDbContext CreateDbContext(string[] args)
    {
        var configuredConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Flow");
        var connectionString = string.IsNullOrWhiteSpace(configuredConnectionString)
            ? "Host=localhost;Database=flowstudio;Username=flowstudio"
            : configuredConnectionString;
        var options = new DbContextOptionsBuilder<FlowDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new FlowDbContext(options);
    }
}
