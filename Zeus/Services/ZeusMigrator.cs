using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Nestor.Db.Services;
using Nestor.Db.Sqlite.Services;

namespace Zeus.Services;

public interface IZeusMigrator
{
    ConfiguredValueTaskAwaitable MigrateAsync(CancellationToken ct);
}

public sealed class ZeusMigrator : IZeusMigrator
{
    public ZeusMigrator(DirectoryInfo dbsDirectory, IMigrator migrator, ILoggerFactory logger)
    {
        _dbsDirectory = dbsDirectory;
        _migrator = migrator;
        _logger = logger;
    }

    public ConfiguredValueTaskAwaitable MigrateAsync(CancellationToken ct)
    {
        return MigrateCore(ct).ConfigureAwait(false);
    }

    private readonly DirectoryInfo _dbsDirectory;
    private readonly IMigrator _migrator;
    private readonly ILoggerFactory _logger;

    private async ValueTask MigrateCore(CancellationToken ct)
    {
        if (!_dbsDirectory.Exists)
        {
            _dbsDirectory.Create();
        }

        var files = _dbsDirectory.GetFiles("*.sqlite");

        foreach (var file in files)
        {
            var factory = new AdoDatabase(new FileSqliteDbConnectionFactory(file), _logger);
            await _migrator.MigrateAsync(factory, ct);
        }
    }
}
