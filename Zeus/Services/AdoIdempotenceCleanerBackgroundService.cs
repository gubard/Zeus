using Gaia.Helpers;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nestor.Db.Helpers;
using Nestor.Db.Models;
using UltraLiteDB;
using Zeus.Helpers;

namespace Zeus.Services;

public sealed class AdoIdempotenceCleanerBackgroundService : BackgroundService
{
    public AdoIdempotenceCleanerBackgroundService(
        DirectoryInfo dbsDirectory,
        GuidDatabaseFactory factory,
        ILogger<AdoIdempotenceCleanerBackgroundService> logger
    )
    {
        _dbsDirectory = dbsDirectory;
        _factory = factory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (!_dbsDirectory.Exists)
                {
                    return;
                }

                var files = _dbsDirectory.GetFiles("*.litedb");

                foreach (var file in files)
                {
                    if (!Guid.TryParse(file.GetFileNameWithoutExtension(), out var id))
                    {
                        continue;
                    }

                    var database = _factory.Create(id);

                    await database.ExecuteAsync(
                        async command =>
                        {
                            var collection = await command
                                .ReadIdempotentsAsync(IdempotentsExt.SelectQuery, ct)
                                .ToArrayAsync();

                            var deleteIds = collection
                                .Where(x => DateTimeOffset.UtcNow - x.CreatedAt >= Offset)
                                .Select(x => x.Id)
                                .ToArray();

                            if (deleteIds.Length == 0)
                            {
                                return;
                            }

                            await command.ExecuteNonQueryAsync(
                                deleteIds.CreateDeleteIdempotentsQuery(),
                                ct
                            );

                            _logger.DeleteIdempotentEntities(id, deleteIds);
                        },
                        ct
                    );
                }

                await Task.Delay(Offset, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            _logger.LogError(e, $"{nameof(AdoIdempotenceCleanerBackgroundService)} error");
        }
    }

    private static readonly TimeSpan Offset = TimeSpan.FromDays(1);

    private readonly DirectoryInfo _dbsDirectory;
    private readonly GuidDatabaseFactory _factory;
    private readonly ILogger<AdoIdempotenceCleanerBackgroundService> _logger;
}
