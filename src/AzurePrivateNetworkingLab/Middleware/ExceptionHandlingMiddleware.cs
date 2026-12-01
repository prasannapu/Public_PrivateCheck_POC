using Azure;
using Microsoft.AspNetCore.Mvc;

namespace AzurePrivateNetworkingLab.Middleware;

/// <summary>Logs unhandled exceptions and returns a safe Problem Details response.</summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    /// <summary>Runs the request through the exception boundary.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
            if (context.Response.HasStarted) throw;

            var status = exception is RequestFailedException { Status: 404 } ? StatusCodes.Status404NotFound : StatusCodes.Status500InternalServerError;
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = status == 404 ? "The requested Azure resource was not found." : "The request could not be completed.",
                Detail = "Check application logs and Azure resource configuration for more information."
            });
        }
    }
}
