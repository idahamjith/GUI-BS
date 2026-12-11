using GalleFort.Shared;
using Microsoft.EntityFrameworkCore.Design;

namespace GalleFort.Api;

public sealed class DesignTimeDbFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) => new(DataStore.FromEnvironment().Options());
}
