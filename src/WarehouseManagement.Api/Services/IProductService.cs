using System;
using WarehouseManagement.Api.Common;
using WarehouseManagement.Api.DTOs;

namespace WarehouseManagement.Api.Services;

public interface IProductService
{
    Task<PagedResult<ProductDto>> GetAllAsync(ProductQueryParameters query, CancellationToken cancellationToken);

    Task<Result<ProductStockResponse>> IncreaseStockAsync(int productId, ProductStockRequest request, CancellationToken cancellationToken);

    Task<Result<ProductStockResponse>> AdjustStockAsync(int id, AdjustStockRequest request, CancellationToken cancellationToken);
}
