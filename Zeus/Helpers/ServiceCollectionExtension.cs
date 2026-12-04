using Gaia.Helpers;
using Gaia.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nestor.Db.LiteDb.Services;
using Nestor.Db.Services;
using Nestor.Db.Sqlite.Services;
using Zeus.Services;
using JsonSerializer = Gaia.Services.JsonSerializer;

namespace Zeus.Helpers;

public static class ServiceCollectionExtension
{
    extension(IServiceCollection serviceCollection)
    {
        public IServiceCollection AddIdempotence(string name)
        {
            serviceCollection.AddTransient<ISerializer, JsonSerializer>();
            serviceCollection.AddScoped<IIdempotenceService, LiteDbIdempotenceService>();

            serviceCollection.AddHostedService(sp => new AdoIdempotenceCleanerBackgroundService(
                sp.GetRequiredService<IStorageService>().GetDbDirectory().Combine(name),
                sp.GetRequiredService<GuidDatabaseFactory>(),
                sp.GetRequiredService<ILogger<AdoIdempotenceCleanerBackgroundService>>()
            ));

            return serviceCollection;
        }

        public IServiceCollection AddJwtAuthentication(IConfiguration configuration)
        {
            serviceCollection
                .AddAuthentication(x => x.SetJwtBearerDefaults())
                .AddJwtBearer(x => x.SetJwtOptions(configuration));

            return serviceCollection;
        }

        public IServiceCollection AddZeusDb(string name)
        {
            return serviceCollection.AddScoped<IAdoDatabase>(sp =>
            {
                var httpContextAccessor = sp.GetRequiredService<IHttpContextAccessor>();
                var userId = httpContextAccessor.HttpContext.ThrowIfNull().GetUserId();

                var dataSourceFile = sp.GetRequiredService<IStorageService>()
                    .GetDbDirectory()
                    .Combine(name)
                    .ToFile($"{userId}.db");

                var factory = new AdoDatabase(
                    new FileSqliteDbConnectionFactory(dataSourceFile),
                    sp.GetRequiredService<ILogger>()
                );

                if (dataSourceFile.Exists)
                {
                    return factory;
                }

                if (dataSourceFile.Directory?.Exists != true)
                {
                    dataSourceFile.Directory?.Create();
                }

                sp.GetRequiredService<IMigrator>().MigrateAsync(factory, CancellationToken.None);

                return factory;
            });
        }
    }
}
