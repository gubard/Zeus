using System.Collections.Frozen;
using System.Data.Common;
using Gaia.Helpers;
using Gaia.Models;
using Gaia.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nestor.Db.Models;
using Nestor.Db.Services;
using Serilog;
using Zeus.Services;

namespace Zeus.Helpers;

public static class WebApplicationBuilderExtension
{
    extension(WebApplicationBuilder builder)
    {
        public ValueTask CreateAndRunZeusApp<
            TServiceInterface,
            TService,
            TGetRequest,
            TPostRequest,
            TGetResponse,
            TPostResponse
        >(
            FrozenDictionary<string, SqlQuery> migrations,
            string name,
            Action<WebApplicationBuilder> configure
        )
            where TServiceInterface : class,
                IService<TGetRequest, TPostRequest, TGetResponse, TPostResponse>
            where TService : class, TServiceInterface
            where TGetResponse : notnull, new()
            where TPostResponse : class, new()
        {
            builder.AddServicesZeus<
                TServiceInterface,
                TService,
                TGetRequest,
                TPostRequest,
                TGetResponse,
                TPostResponse
            >(migrations, name);

            configure.Invoke(builder);

            var app = builder.Build();

            return app.RunZeusApp<
                TServiceInterface,
                TGetRequest,
                TPostRequest,
                TGetResponse,
                TPostResponse
            >();
        }

        public ValueTask CreateAndRunZeusApp<
            TServiceInterface,
            TService,
            TGetRequest,
            TPostRequest,
            TGetResponse,
            TPostResponse
        >(FrozenDictionary<string, SqlQuery> migrations, string name)
            where TServiceInterface : class,
                IService<TGetRequest, TPostRequest, TGetResponse, TPostResponse>
            where TService : class, TServiceInterface
            where TGetResponse : notnull, new()
            where TPostResponse : class, new()
        {
            return CreateAndRunZeusApp<
                TServiceInterface,
                TService,
                TGetRequest,
                TPostRequest,
                TGetResponse,
                TPostResponse
            >(builder, migrations, name, FuncHelper<WebApplicationBuilder>.Empty);
        }

        public WebApplicationBuilder AddServicesZeus<
            TServiceInterface,
            TService,
            TGetRequest,
            TPostRequest,
            TGetResponse,
            TPostResponse
        >(FrozenDictionary<string, SqlQuery> migrations, string name)
            where TServiceInterface : class,
                IService<TGetRequest, TPostRequest, TGetResponse, TPostResponse>
            where TService : class, TServiceInterface
            where TGetResponse : notnull, new()
            where TPostResponse : notnull, new()
        {
            builder.WebHost.ConfigureKestrel(options =>
                options.Limits.MaxRequestBodySize = 10 * 1024 * 1024
            );

            builder.Host.UseSerilog(
                (context, services, configuration) =>
                    configuration
                        .ReadFrom.Configuration(context.Configuration)
                        .ReadFrom.Services(services)
            );

            builder.Services.AddLogging();
            builder.Services.AddCors(o => o.AddAllowAllPolicy());
            builder.Services.AddOpenApi();
            builder.Services.AddAuthorization();
            builder.Services.AddHttpContextAccessor();

            builder.Services.AddSingleton<IStorageService>(sp => new StorageService(
                "Zeus",
                sp.GetRequiredService<ILogger<StorageService>>()
            ));

            builder.Services.AddTransient<TServiceInterface, TService>();

            builder.Services.AddSingleton<GuidDatabaseFactory>(sp =>
                new(
                    sp.GetRequiredService<IStorageService>(),
                    name,
                    sp.GetRequiredService<ILoggerFactory>()
                )
            );

            builder.Services.AddTransient<IMigrator>(_ => new Migrator(migrations));
            builder.Services.AddJwtAuthentication(builder.Configuration);
            builder.Services.AddZeusDb(name);
            builder.Services.AddIdempotence(name);
            builder.Services.AddScoped<IFactory<DbValues>, DbValuesFactory>();

            builder.Services.AddScoped<IDatabaseFactory<DbCommand>>(
                sp => new ValueDatabaseFactory<DbCommand>(
                    new AdoDatabase(
                        sp.GetRequiredService<IDbConnectionFactory>(),
                        sp.GetRequiredService<ILoggerFactory>()
                    )
                )
            );

            builder.Services.AddSingleton<IFactory<DbServiceOptions>>(
                _ => new DbServiceOptionsFactory(new(true))
            );

            builder.Services.AddTransient<IZeusMigrator, ZeusMigrator>(sp =>
                new(
                    sp.GetRequiredService<IStorageService>().GetDbDirectory().Combine(name),
                    sp.GetRequiredService<IMigrator>(),
                    sp.GetRequiredService<ILoggerFactory>()
                )
            );

            return builder;
        }
    }
}
