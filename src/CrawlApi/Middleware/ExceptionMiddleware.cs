using CrawlApi.Contracts;

namespace CrawlApi.Middleware;

/// <summary>
/// Catches any unhandled exception from the pipeline and returns a consistent
/// <c>{ error, detail }</c> JSON body with status 500, instead of leaking a stack trace.
/// Validation (400) and not-found (404) are handled at the endpoints; this is the safety net.
/// </summary>
public sealed class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception processing {Method} {Path}",
                context.Request.Method, context.Request.Path);

            if (context.Response.HasStarted)
            {
                throw; // Headers already sent — can't rewrite the response.
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            // In Development, surface the message to ease debugging; in Production, keep it generic.
            var detail = _env.IsDevelopment() ? ex.Message : null;
            await context.Response.WriteAsJsonAsync(
                new ErrorResponse("An unexpected error occurred.", detail));
        }
    }
}
