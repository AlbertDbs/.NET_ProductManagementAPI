using AutoMapper;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using ProductManagement.Common.Mapping;
using ProductManagement.Data;
using ProductManagement.Features.Products;
using ProductManagement.Features.Products.DTOs;
using ProductManagement.Validators;
using ProductManagement.Common.Logging;
using Xunit;

namespace ProductManagement.Tests;

public class CreateProductHandlerIntegrationTests : IDisposable
{
    private readonly ApplicationContext _context;
    private readonly IMapper _mapper;
    private readonly IMemoryCache _cache;
    private readonly Mock<ILogger<CreateProductHandler>> _mockLogger;
    private readonly Mock<ILogger<CreateProductProfileValidator>> _mockValidatorLogger;
    private readonly CreateProductHandler _handler;

    public CreateProductHandlerIntegrationTests()
    {
        // Setup in-memory database with unique name
        var options = new DbContextOptionsBuilder<ApplicationContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new ApplicationContext(options);

        // Setup AutoMapper with both product profiles
        var config = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<AdvancedProductMappingProfile>();
        });
        _mapper = config.CreateMapper();

        // Setup memory cache
        _cache = new MemoryCache(new MemoryCacheOptions());

        // Setup mocked loggers
        _mockLogger = new Mock<ILogger<CreateProductHandler>>();
        _mockValidatorLogger = new Mock<ILogger<CreateProductProfileValidator>>();

        // Create validator with mocked logger
        var validator = new CreateProductProfileValidator(_context, _mockValidatorLogger.Object);

        // Create handler instance with all dependencies
        _handler = new CreateProductHandler(_context, _mapper, validator, _cache, _mockLogger.Object);
    }

    [Fact]
    public async Task Handle_ValidElectronicsProductRequest_CreatesProductWithCorrectMappings()
    {
        // Arrange: Create valid Electronics product request with all properties
        var request = new CreateProductProfileRequest
        {
            Name = "Smart Wireless Headphones",
            Brand = "Tech Innovations Inc",
            SKU = "TI-WH-2023-001",
            Category = ProductCategory.Electronics,
            Price = 199.99m,
            ReleaseDate = DateTime.UtcNow.AddMonths(-2),
            ImageUrl = "https://example.com/image.jpg",
            StockQuantity = 15
        };

        // Act: Call handler
        var result = await _handler.HandleAsync(request);

        // Assert: Verify Created result type
        Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Created<ProductProfileDto>>(result);

        var createdResult = (Microsoft.AspNetCore.Http.HttpResults.Created<ProductProfileDto>)result;
        var response = createdResult.Value!;

        // Assert: Check CategoryDisplayName = "Electronics & Technology"
        Assert.Equal("Electronics & Technology", response.CategoryDisplayName);

        // Assert: Check BrandInitials for two-word brand ("Tech Innovations Inc" -> "TI")
        Assert.Equal("TI", response.BrandInitials);

        // Assert: Check ProductAge calculation (should be "2 months old" for 2 months)
        Assert.Equal("2 months old", response.ProductAge);

        // Assert: Check FormattedPrice starts with currency symbol
        Assert.StartsWith("$", response.FormattedPrice);

        // Assert: Check AvailabilityStatus based on stock (15 > 5, so "In Stock")
        Assert.Equal("In Stock", response.AvailabilityStatus);

        // Assert: Verify ProductCreationStarted log called once
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                LogEvents.ProductCreationStarted,
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Starting product creation")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_DuplicateSKU_ThrowsValidationExceptionWithLogging()
    {
        // Arrange: Create existing product in database with specific SKU
        var existingProduct = new Product
        {
            Id = Guid.NewGuid(),
            Name = "Existing Product",
            Brand = "Test Brand",
            SKU = "DUPLICATE-SKU-001",
            Category = ProductCategory.Electronics,
            Price = 100m,
            ReleaseDate = DateTime.UtcNow.AddDays(-30),
            StockQuantity = 5,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Products.Add(existingProduct);
        await _context.SaveChangesAsync();

        // Arrange: Create request with same SKU
        var request = new CreateProductProfileRequest
        {
            Name = "New Product",
            Brand = "Another Brand",
            SKU = "DUPLICATE-SKU-001", // Same SKU
            Category = ProductCategory.Books,
            Price = 50m,
            ReleaseDate = DateTime.UtcNow.AddDays(-10),
            StockQuantity = 3
        };

        // Act & Assert: Verify ValidationException thrown
        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _handler.HandleAsync(request));

        // Assert: Check exception message contains "already exists"
        Assert.Contains("already exists", exception.Message);

        // Assert: Verify ProductValidationFailed log called once
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Warning,
                LogEvents.ProductValidationFailed,
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Product validation failed")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_HomeProductRequest_AppliesDiscountAndConditionalMapping()
    {
        // Arrange: Create valid Home product request
        var request = new CreateProductProfileRequest
        {
            Name = "Modern Coffee Table",
            Brand = "Home Decor",
            SKU = "HD-CT-2023-001",
            Category = ProductCategory.Home,
            Price = 150m, // Will be discounted to 135m (10% off)
            ReleaseDate = DateTime.UtcNow.AddDays(-45),
            ImageUrl = "https://example.com/table.jpg", // Will be filtered to null
            StockQuantity = 8
        };

        // Act: Call handler
        var result = await _handler.HandleAsync(request);

        // Assert: Verify result type
        Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Created<ProductProfileDto>>(result);

        var createdResult = (Microsoft.AspNetCore.Http.HttpResults.Created<ProductProfileDto>)result;
        var response = createdResult.Value!;

        // Assert: Check CategoryDisplayName = "Home & Garden"
        Assert.Equal("Home & Garden", response.CategoryDisplayName);

        // Assert: Check Price has 10% discount applied (150 * 0.9 = 135)
        Assert.Equal(135m, response.Price);

        // Assert: Check ImageUrl is null (content filtering for Home category)
        Assert.Null(response.ImageUrl);
    }

    public void Dispose()
    {
        _context?.Dispose();
        _cache?.Dispose();
    }
}
