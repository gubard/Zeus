using Gaia.Helpers;
using Gaia.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nestor.Db.Helpers;
using Nestor.Db.Services;
using Zeus.Services;

namespace Zeus.Helpers;

public static class WebApplicationExtension
{
    public static async ValueTask RunZeusApp<
        TServiceInterface,
        TGetRequest,
        TPostRequest,
        TGetResponse,
        TPostResponse
    >(this WebApplication app)
        where TServiceInterface : class,
            IService<TGetRequest, TPostRequest, TGetResponse, TPostResponse>
        where TGetResponse : notnull, new()
        where TPostResponse : class, new()
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseHttpsRedirection();
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapPost(
                RouteHelper.Get,
                async (TGetRequest request, TServiceInterface service, CancellationToken ct) =>
                    await service.GetAsync(request, ct)
            )
            .RequireAuthorization()
            .WithName(RouteHelper.GetName);

        app.MapPost(
                RouteHelper.Post,
                async (
                    TPostRequest request,
                    TServiceInterface service,
                    IHttpContextAccessor accessor,
                    IIdempotenceService idempotenceService,
                    ILogger<TServiceInterface> logger,
                    CancellationToken ct
                ) =>
                {
                    var idempotentId = accessor.HttpContext.ThrowIfNull().GetIdempotentId();
                    logger.PostRequestId(idempotentId);

                    var idempotence = await idempotenceService.GetAsync<TPostResponse>(
                        idempotentId,
                        ct
                    );

                    if (idempotence is not null)
                    {
                        return Results.Ok(idempotence);
                    }

                    var result = await service.PostAsync(idempotentId, request, ct);

                    if (!result.TryGet(out var value, out var error))
                    {
                        return Results.BadRequest(error);
                    }

                    await idempotenceService.AddAsync(idempotentId, value, ct);

                    return Results.Ok(value);
                }
            )
            .RequireAuthorization()
            .WithName(RouteHelper.PostName);

        //await app.Services.GetRequiredService<IZeusMigrator>().MigrateAsync(CancellationToken.None);
        await app.RunAsync();
    }
}
