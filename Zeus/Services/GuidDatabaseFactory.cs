using System.Collections.Concurrent;
using System.Data.Common;
using Gaia.Services;
using Microsoft.Extensions.Logging;
using Nestor.Db.LiteDb.Services;
using Nestor.Db.Services;
using Nestor.Db.Sqlite.Services;
using UltraLiteDB;

namespace Zeus.Services;

public sealed class GuidDatabaseFactory
{
    public GuidDatabaseFactory(IStorageService storageService, string appName, ILogger logger)
    {
        _storageService = storageService;
        _appName = appName;
        _logger = logger;
    }

    public IDatabase<DbCommand> Create(Guid id)
    {
        InitDbContext(id);

        return _cache[id];
    }

    private readonly ConcurrentDictionary<Guid, IDatabase<DbCommand>> _cache = new();
    private readonly IStorageService _storageService;
    private readonly string _appName;
    private readonly ILogger _logger;

    private FileInfo CreateDbFile(Guid id)
    {
        return new($"{_storageService.GetDbDirectory()}/{_appName}/{id}.litedb");
    }

    private void InitDbContext(Guid id)
    {
        if (_cache.ContainsKey(id))
        {
            return;
        }

        var file = CreateDbFile(id);
        var database = new AdoDatabase(new FileSqliteDbConnectionFactory(file), _logger);
        _cache.TryAdd(id, database);
    }
}
