namespace ProductManagement.Common.Middleware;

public class CorrelationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationMiddleware> _logger;

    public CorrelationMiddleware(RequestDelegate next, ILogger<CorrelationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        const string correlationIdHeader = "X-Correlation-ID";
        
        // Get or generate correlation ID
        string correlationId;
        if (context.Request.Headers.TryGetValue(correlationIdHeader, out var headerValue))
        {
            correlationId = headerValue.FirstOrDefault() ?? GenerateCorrelationId();
        }
        else
        {
            correlationId = GenerateCorrelationId();
        }

        // Add to response headers
        context.Response.Headers.TryAdd(correlationIdHeader, correlationId);

        // Add to logging scope
        using var scope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId
        });

        await _next(context);
    }

    private static string GenerateCorrelationId()
    {
        return Guid.NewGuid().ToString("N")[..8];
    }
}
