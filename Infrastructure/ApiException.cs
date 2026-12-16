using Microsoft.AspNetCore.Mvc;

namespace AttendanceApi.Infrastructure;

/// <summary>Throw this anywhere to return a clean JSON error with the given HTTP status.</summary>
public class ApiException : Exception
{
    public int StatusCode { get; }
    public ApiException(int statusCode, string message) : base(message) => StatusCode = statusCode;

    public static ApiException BadRequest(string m) => new(StatusCodes.Status400BadRequest, m);
    public static ApiException Unauthorized(string m) => new(StatusCodes.Status401Unauthorized, m);
    public static ApiException Forbidden(string m) => new(StatusCodes.Status403Forbidden, m);
    public static ApiException NotFound(string m) => new(StatusCodes.Status404NotFound, m);
    public static ApiException Conflict(string m) => new(StatusCodes.Status409Conflict, m);
}

public class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _log;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> log)
    {
        _next = next;
        _log = log;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await _next(ctx);
        }
        catch (ApiException ex) when (!ctx.Response.HasStarted)
        {
            await Write(ctx, ex.StatusCode, ex.Message);
        }
        catch (Exception ex) when (!ctx.Response.HasStarted)
        {
            _log.LogError(ex, "Unhandled exception");
            await Write(ctx, StatusCodes.Status500InternalServerError, "Unexpected server error.");
        }
    }

    private static Task Write(HttpContext ctx, int status, string message)
    {
        ctx.Response.StatusCode = status;
        return ctx.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = message });
    }
}
