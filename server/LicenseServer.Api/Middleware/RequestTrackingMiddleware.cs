
namespace LicenseServer.Api.Middleware;

public class RequestTrackingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestTrackingMiddleware> _logger;

    public RequestTrackingMiddleware(
        RequestDelegate next,
        ILogger<RequestTrackingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        string requestId = Guid.NewGuid().ToString();

        context.TraceIdentifier = requestId;

        context.Response.Headers["X-Request-Id"] =
            requestId;

        await _next(context);

        _logger.LogInformation(
            "Request completed. RequestId: {RequestId}, Method: {Method}, Path: {Path}, StatusCode: {StatusCode}",
            requestId,
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode);
    }
}
