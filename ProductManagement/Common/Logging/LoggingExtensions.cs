using ProductManagement.Features.Products;

namespace ProductManagement.Common.Logging;

public static class LoggingExtensions
{
    public static void LogProductCreationMetrics(this ILogger logger, ProductCreationMetrics metrics)
    {
        logger.LogInformation(LogEvents.ProductCreationCompleted,
            "Product creation operation completed. " +
            "OperationId: {OperationId}, " +
            "ProductName: {ProductName}, " +
            "SKU: {SKU}, " +
            "Category: {Category}, " +
            "ValidationDuration: {ValidationDurationMs}ms, " +
            "DatabaseSaveDuration: {DatabaseSaveDurationMs}ms, " +
            "TotalDuration: {TotalDurationMs}ms, " +
            "Success: {Success}, " +
            "ErrorReason: {ErrorReason}",
            metrics.OperationId,
            metrics.ProductName,
            metrics.SKU,
            metrics.Category,
            metrics.ValidationDuration.TotalMilliseconds,
            metrics.DatabaseSaveDuration.TotalMilliseconds,
            metrics.TotalDuration.TotalMilliseconds,
            metrics.Success,
            metrics.ErrorReason);
    }
}
