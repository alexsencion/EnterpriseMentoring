using System;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using WarehouseManagement.Api.Common;
using WarehouseManagement.Api.Data;
using WarehouseManagement.Api.DTOs;

namespace WarehouseManagement.Api.Services;

public class CachedProductService : IProductService
{
    private const string VersionKey = "wms:v1:products:version";

    private readonly IProductService _innerService;
    private readonly IDistributedCache _cache;
    private readonly ILogger<CachedProductService> _logger;

    public CachedProductService(IProductService innerService, IDistributedCache cache, ILogger<CachedProductService> logger)
    {
        _innerService = innerService;
        _cache = cache;
        _logger = logger;
    }

    public async Task<Result<ProductStockResponse>> AdjustStockAsync(int id, AdjustStockRequest request, CancellationToken cancellationToken)
    {
        var result = await _innerService.AdjustStockAsync(id, request, cancellationToken);

        if (result.IsSuccess)
        {
            await TryInvalidateCacheAsync(id, cancellationToken);
        }

        return result;
    }

    public async Task<PagedResult<ProductDto>> GetAllAsync(ProductQueryParameters query, CancellationToken cancellationToken)
    {
        var cacheKey = await BuildListCacheKeyAsync(query, cancellationToken);

        try
        {
            var cachedBytes = await _cache.GetAsync(cacheKey, cancellationToken);
            if (cachedBytes is not null)
            {
                var json = Encoding.UTF8.GetString(cachedBytes);
                var cached = JsonSerializer.Deserialize<PagedResult<ProductDto>>(json);
                if (cached is not null)
                {
                    Console.WriteLine("CACHE HIT!");
                    return cached;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Cache read failed for key {CacheKey}. Falling back to inner service.", cacheKey);
        }
        
        var result = await _innerService.GetAllAsync(query, cancellationToken);

        try
        {
            var json = JsonSerializer.Serialize(result);
            var bytes = Encoding.UTF8.GetBytes(json);

            await _cache.SetAsync(cacheKey, bytes, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            }, cancellationToken);
            Console.WriteLine("CACHE SET.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Cache write failed for key {CacheKey}.", cacheKey);
        }

        return result;
    }

    public async Task<Result<ProductStockResponse>> IncreaseStockAsync(int productId, ProductStockRequest request, CancellationToken cancellationToken)
    {
        var result = await _innerService.IncreaseStockAsync(productId, request, cancellationToken);

        if (result.IsSuccess)
        {
            await TryInvalidateCacheAsync(productId, cancellationToken);
        }

        return result;
    }

    private async Task<string> BuildListCacheKeyAsync(ProductQueryParameters query, CancellationToken cancellationToken)
    {
        var version = "1";
        try
        {
            var versionBytes = await _cache.GetAsync(VersionKey, cancellationToken);
            if (versionBytes is not null) 
            {
                version = Encoding.UTF8.GetString(versionBytes);
                Console.WriteLine($"RAW REDIS JSON: {versionBytes}");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Cache read failed for key {CacheKey}. Falling back to database.",
                VersionKey
            );
        }

        var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
        var pageSize = query.PageSize > 50 ? 50 : query.PageSize;
        var search = string.IsNullOrWhiteSpace(query.SearchTerm)
            ? "all"
            : query.SearchTerm.Trim().ToLowerInvariant();

        return $"wms:v1:products:list:v={version}:p={pageNumber}:s={pageSize}:q={search}";
    }

    private async Task TryInvalidateCacheAsync(int productId, CancellationToken cancellationToken)
    {
        try
        {
            var currentBytes = await _cache.GetAsync(VersionKey, cancellationToken);
            var currentVersion = currentBytes is null
                ? 1
                : int.Parse(Encoding.UTF8.GetString(currentBytes));

            var nextBytes = Encoding.UTF8.GetBytes((currentVersion + 1).ToString());
            await _cache.SetAsync(
                VersionKey,
                nextBytes,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
                },
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to invalidate product cache after update for ProductId {ProductId}.", productId);
        }
    }
}
