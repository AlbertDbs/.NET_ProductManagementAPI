using AutoMapper;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ProductManagement.Data;
using ProductManagement.Features.Products;
using ProductManagement.Features.Products.DTOs;
using ProductManagement.Common.Logging;
using System.Diagnostics;

namespace ProductManagement.Features.Products;

public class CreateProductHandler
{
    private readonly ApplicationContext _context;
    private readonly IMapper _mapper;
    private readonly IValidator<CreateProductProfileRequest> _validator;
    private readonly IMemoryCache _cache;
    private readonly ILogger<CreateProductHandler> _logger;

    public CreateProductHandler(
        ApplicationContext context,
        IMapper mapper,
        IValidator<CreateProductProfileRequest> validator,
        IMemoryCache cache,
        ILogger<CreateProductHandler> logger)
    {
        _context = context;
        _mapper = mapper;
        _validator = validator;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IResult> HandleAsync(CreateProductProfileRequest request, CancellationToken cancellationToken = default)
    {
        var operationStartTime = Stopwatch.StartNew();
        var operationId = Guid.NewGuid().ToString("N")[..8];

        using var scope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["OperationId"] = operationId,
            ["Operation"] = "CreateProduct"
        });

        _logger.LogInformation(LogEvents.ProductCreationStarted,
            "Starting product creation. OperationId: {OperationId}, Name: {Name}, Brand: {Brand}, SKU: {SKU}, Category: {Category}",
            operationId, request.Name, request.Brand, request.SKU, request.Category);

        var validationStopwatch = Stopwatch.StartNew();
        ProductCreationMetrics? errorMetrics = null;

        try
        {
            // SKU validation logging
            _logger.LogInformation(LogEvents.SKUValidationPerformed,
                "Performing SKU validation for: {SKU}", request.SKU);

            // Stock validation logging
            _logger.LogInformation(LogEvents.StockValidationPerformed,
                "Performing stock validation. StockQuantity: {StockQuantity}", request.StockQuantity);

            // Validate request
            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            validationStopwatch.Stop();

            if (!validationResult.IsValid)
            {
                var errors = string.Join("; ", validationResult.Errors.Select(e => e.ErrorMessage));
                
                _logger.LogWarning(LogEvents.ProductValidationFailed,
                    "Product validation failed. OperationId: {OperationId}, Errors: {Errors}",
                    operationId, errors);

                errorMetrics = new ProductCreationMetrics(
                    operationId,
                    request.Name,
                    request.SKU,
                    request.Category,
                    validationStopwatch.Elapsed,
                    TimeSpan.Zero,
                    operationStartTime.Elapsed,
                    false,
                    errors
                );

                _logger.LogProductCreationMetrics(errorMetrics);

                throw new ValidationException(validationResult.Errors);
            }

            // Database operations
            var databaseStopwatch = Stopwatch.StartNew();
            
            _logger.LogInformation(LogEvents.DatabaseOperationStarted,
                "Starting database operation for product creation. OperationId: {OperationId}",
                operationId);

            // Map and save product
            var product = _mapper.Map<Product>(request);
            _context.Products.Add(product);
            await _context.SaveChangesAsync(cancellationToken);

            databaseStopwatch.Stop();

            _logger.LogInformation(LogEvents.DatabaseOperationCompleted,
                "Database operation completed. ProductId: {ProductId}, OperationId: {OperationId}",
                product.Id, operationId);

            // Cache operations
            _logger.LogInformation(LogEvents.CacheOperationPerformed,
                "Invalidating cache with key: all_products");

            _cache.Remove("all_products");

            // Map to response DTO
            var response = _mapper.Map<ProductProfileDto>(product);

            operationStartTime.Stop();

            // Log success metrics
            var successMetrics = new ProductCreationMetrics(
                operationId,
                request.Name,
                request.SKU,
                request.Category,
                validationStopwatch.Elapsed,
                databaseStopwatch.Elapsed,
                operationStartTime.Elapsed,
                true
            );

            _logger.LogProductCreationMetrics(successMetrics);

            return Results.Created($"/products/{product.Id}", response);
        }
        catch (Exception ex) when (ex is not ValidationException)
        {
            operationStartTime.Stop();

            errorMetrics = new ProductCreationMetrics(
                operationId,
                request.Name,
                request.SKU,
                request.Category,
                validationStopwatch.Elapsed,
                TimeSpan.Zero,
                operationStartTime.Elapsed,
                false,
                ex.Message
            );

            _logger.LogProductCreationMetrics(errorMetrics);

            _logger.LogError(ex, "Error during product creation. OperationId: {OperationId}", operationId);
            throw;
        }
    }
}
