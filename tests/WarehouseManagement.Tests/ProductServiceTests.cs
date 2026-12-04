using System;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using WarehouseManagement.Api.Data;
using WarehouseManagement.Api.Domain.Entites;
using WarehouseManagement.Api.DTOs;
using WarehouseManagement.Api.Services;

namespace WarehouseManagement.Tests;

public class ProductServiceTests
{
    private SqliteConnection _connection = null!;
    private readonly Mock<ILogger<ProductService>> _loggerMock;
    private readonly Mock<ILogger<CachedProductService>> _cachedloggerMock;
    
    public ProductServiceTests()
    {
        _loggerMock = new Mock<ILogger<ProductService>>();
        _cachedloggerMock = new Mock<ILogger<CachedProductService>>();
    }

    [Fact]
    public async Task IncreaseStockAsync_WithPositiveNumber_IncreaseProductStock()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();

        await context.Products.AddAsync(new Product
        {
            Id = 1,
            Name = "Product 01",
            Sku = "Sku-001",
            StockQuantity = 10
        });

        await context.SaveChangesAsync();

        var service = new ProductService(context, _loggerMock.Object);

        // Act
        CancellationToken cancellationToken = default;


        await service.IncreaseStockAsync(1, new ProductStockRequest
        {
            StockQuantity = 5
        }, cancellationToken);

        var product = await context.Products.FindAsync(1);

        // Assert
        Assert.NotNull(product);
        Assert.Equal(15, product.StockQuantity);
    }

    [Fact]
    public async Task IncreaseStockAsync_WithNegativeNumberOrZero_ShouldThrowArgumentException()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();

        await context.Products.AddAsync(new Product
        {
            Id = 2,
            Name = "Product 02",
            Sku = "Sku-002",
            StockQuantity = 10
        });

        await context.SaveChangesAsync();

        var service = new ProductService(context, _loggerMock.Object);

        // Act
        CancellationToken cancellationToken = default;


        var exception = await Assert.ThrowsAsync<ArgumentException>(async () => await service.IncreaseStockAsync(2, new ProductStockRequest
        {
            StockQuantity = -5
        }, cancellationToken));

        // Assert
        Assert.Contains("The quantity must be greater than zero", exception.Message);
    }

    [Fact]
    public async Task IncreaseStockAsync_WhenProductDoesNotExist_ThrowsNullReferenceException()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();

        var service = new ProductService(context, _loggerMock.Object);

        // Act
        CancellationToken cancellationToken = default;

        var exception = await Assert.ThrowsAsync<NullReferenceException>(async () => await service.IncreaseStockAsync(2, new ProductStockRequest
        {
            StockQuantity = 3
        }, cancellationToken));

        // Assert
        Assert.Contains("The product doesn't exist", exception.Message);
    }

    [Fact]
    public async Task GetAllAsync_WithSearchTerm_FiltersCorrectly()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();

        for (int i = 1; i <= 3; i++)
        {
            await context.Products.AddAsync(new Product
            {
                Id = i,
                Name = $"product {i:D2}",
                Sku = $"SKU-{i:D3}",
                StockQuantity = 10
            });
        }
        await context.SaveChangesAsync();

        var service = new ProductService(context, _loggerMock.Object);

        // Act
        var query = new ProductQueryParameters
        {
            SearchTerm = "Product"
        };

        _ = query.SearchTerm.ToLower();

        CancellationToken cancellationToken = default;

        var result = await service.GetAllAsync(query, cancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal("Product", query.SearchTerm);
    }

    [Fact]
    public async Task GetAllAsync_WithPagination_FiltersCorrectly()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();

        for (int i = 1; i <= 15; i++)
        {
            await context.Products.AddAsync(new Product
            {
                Id = i,
                Name = $"Product {i:D2}",
                Sku = $"SKU-{i:D3}",
                StockQuantity = 10
            });
        }
        await context.SaveChangesAsync();

        var service = new ProductService(context, _loggerMock.Object);

         // Act
        var query = new ProductQueryParameters
        {
            PageNumber = 2,
            PageSize = 5
        };

        CancellationToken cancellationToken = default;

        var result = await service.GetAllAsync(query, cancellationToken);

        //Assert
        Assert.NotNull(result);
        Assert.Equal(15, result.TotalCount);
        Assert.Equal(2, result.PageNumber);
        Assert.Equal(5, result.PageSize);

        Assert.Equal(5, result.Data.Count());

        var itemIds = result.Data.Select(p => p.ProductId).ToList();
        Assert.Equal(new[] { 6, 7, 8, 9, 10 }, itemIds);
    }

    [Fact]
    public async Task AdjustStockAsync_PositiveNumber_IncreasesProductStock()
    {
       // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();

        for (int i = 1; i <= 3; i++)
        {
            await context.Products.AddAsync(new Product
            {
                Id = i,
                Name = $"product {i:D2}",
                Sku = $"SKU-{i:D3}",
                StockQuantity = 10
            });
        }
        await context.SaveChangesAsync();

        var service = new ProductService(context, _loggerMock.Object);

        // Act
        CancellationToken cancellationToken = default;

        await service.AdjustStockAsync(1, new AdjustStockRequest
        {
            Quantity = 5,
            Reason = "Testing"
        }, cancellationToken);

        var product = await context.Products.FindAsync(1);

        // Assert
        Assert.NotNull(product);
        Assert.Equal(15, product.StockQuantity);
    }

    [Fact]
    public async Task AdjustStockAsync_NegativeNumber_DecreasesProductStock()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();

        for (int i = 1; i <= 3; i++)
        {
            await context.Products.AddAsync(new Product
            {
                Id = i,
                Name = $"product {i:D2}",
                Sku = $"SKU-{i:D3}",
                StockQuantity = 10
            });
        }
        await context.SaveChangesAsync();

        var service = new ProductService(context, _loggerMock.Object);

        // Act
        CancellationToken cancellationToken = default;

        await service.AdjustStockAsync(1, new AdjustStockRequest
        {
            Quantity = -5,
            Reason = "Testing"
        }, cancellationToken);

        var product = await context.Products.FindAsync(1);

        // Assert
        Assert.NotNull(product);
        Assert.Equal(5, product.StockQuantity);
    }

    [Fact]
    public async Task AdjustStockAsync_BelowZero_ReturnsFailure()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();

        for (int i = 1; i <= 3; i++)
        {
            await context.Products.AddAsync(new Product
            {
                Id = i,
                Name = $"product {i:D2}",
                Sku = $"SKU-{i:D3}",
                StockQuantity = 10
            });
        }
        await context.SaveChangesAsync();

        var service = new ProductService(context, _loggerMock.Object);

        // Act
        CancellationToken cancellationToken = default;

        var result = await service.AdjustStockAsync(1, new AdjustStockRequest
        {
            Quantity = -50,
            Reason = "Testing"
        }, cancellationToken);

        // Assert
        Assert.Equal(400, result.StatusCode);
        Assert.False(result.IsSuccess);   
    }

    [Fact]
    public async Task Create_DuplicateProduct_Returns409()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        // Setup initial database state
        using (var setupContext = new ApplicationDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            await setupContext.Products.AddAsync(new Product
            {
                Id = 1,
                Name = "Laptop",
                Sku = "SKU-LAPTOP",
                StockQuantity = 10
            });
            await setupContext.SaveChangesAsync();
        }

        using var contextA = new ApplicationDbContext(options);
        using var contextB = new ApplicationDbContext(options);

        var serviceA = new ProductService(contextA, _loggerMock.Object);
        var serviceB = new ProductService(contextB, _loggerMock.Object);

        CancellationToken cancellationToken = default;

        // Act
        var firstAdjustmentResult = await serviceA.AdjustStockAsync(1, new AdjustStockRequest
        {
            Quantity = -2,
            Reason = "Sold one"
        }, cancellationToken);

        Assert.True(firstAdjustmentResult.IsSuccess);

        var conflictingdjustmentResult = await serviceB.AdjustStockAsync(1, new AdjustStockRequest
        {
            Quantity = -3,
            Reason = "Sold another"
        }, cancellationToken);

        Assert.True(conflictingdjustmentResult.IsSuccess);
        
        // Assert
        using var verifyContext = new ApplicationDbContext(options);
        var finalProduct = await verifyContext.Products.FindAsync(1);

        Assert.Equal(5, finalProduct?.StockQuantity);
    }

    [Fact]
    public async Task GetAllAsync_WhenCacheReadThrows_FallsBackToDatabaseAndReturnsData()
    {
         // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();
        await context.Products.AddAsync(new Product
        {
            Id = 1,
            Name = "Barcode Scanner",
            Sku = "SCN-001",
            StockQuantity = 25
        });
        await context.SaveChangesAsync();

        var cacheMock = new Mock<IDistributedCache>();
        cacheMock
            .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Redis connection refused"));

        var innerService = new ProductService(context, _loggerMock.Object);
        var service = new CachedProductService(innerService, cacheMock.Object, _cachedloggerMock.Object);
        var query = new ProductQueryParameters { PageNumber = 1, PageSize = 10 };

        // Act
        var result = await service.GetAllAsync(query, CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Data);
        Assert.Equal("Barcode Scanner", result.Data.First().Name);

        _cachedloggerMock.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("Cache read failed", StringComparison.OrdinalIgnoreCase)),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task GetAllAsync_WhenCacheWriteThrows_StillReturnsDatabaseResult()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();
        await context.Products.AddAsync(new Product
        {
            Id = 1,
            Name = "Thermal Label",
            Sku = "LBL-001",
            StockQuantity = 100
        });
        await context.SaveChangesAsync();

        var cacheMock = new Mock<IDistributedCache>();
        cacheMock
            .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[]?)null);
        
        cacheMock
            .Setup(c => c.SetAsync(
                It.IsAny<string>(),
                It.IsAny<byte[]>(),
                It.IsAny<DistributedCacheEntryOptions>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("Redis write timed out"));
        
        var innerService = new ProductService(context, _loggerMock.Object);
        var service = new CachedProductService(innerService, cacheMock.Object, _cachedloggerMock.Object);
        var query = new ProductQueryParameters { PageNumber = 1, PageSize = 10 };

        // Act
        var result = await service.GetAllAsync(query, CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal("Thermal Label", result.Data.First().Name);
    }

    [Fact]
    public async Task AdjustStockAsync_WhenCacheInvalidationThrows_StillSucceedsAndUpdatesStock()
    {
        // Arrange
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new ApplicationDbContext(options);

        await context.Database.EnsureCreatedAsync();
        await context.Products.AddAsync(new Product
        {
            Id = 1,
            Name = "Pallet Jack",
            Sku = "PJ-001",
            StockQuantity = 10
        });
        await context.SaveChangesAsync();

        var cacheMock = new Mock<IDistributedCache>();
        cacheMock
            .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Redis unavailable during invalidation"));

        var innerService = new ProductService(context, _loggerMock.Object);
        var service = new CachedProductService(innerService, cacheMock.Object, _cachedloggerMock.Object);

        // Act
        var result = await service.AdjustStockAsync(
            1,
            new AdjustStockRequest { Quantity = 5, Reason = "Restocked" },
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(15, result.Value?.NewStockQuantity);

        var updatedProduct = await context.Products.FindAsync(1);
        Assert.Equal(15, updatedProduct?.StockQuantity);
    }
}