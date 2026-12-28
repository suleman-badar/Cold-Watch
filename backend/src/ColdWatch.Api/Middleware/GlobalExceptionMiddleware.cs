using System.Text.Json;
using ColdWatch.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Middleware;

public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, title, detail) = exception switch
        {
            ValidationException ve => (StatusCodes.Status400BadRequest, "Validation Failed", ve.Message),
            ForbiddenScopeException fe => (StatusCodes.Status403Forbidden, "Forbidden", fe.Message),
            NotFoundException nf => (StatusCodes.Status404NotFound, "Not Found", nf.Message),
            ConflictException cf => (StatusCodes.Status409Conflict, "Conflict", cf.Message),
            DomainRuleViolationException dv => (StatusCodes.Status422UnprocessableEntity, "Business Rule Violation", dv.Message),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error", "An unexpected error occurred.")
        };

        var traceId = context.TraceIdentifier;

        if (statusCode >= StatusCodes.Status500InternalServerError)
            _logger.LogError(exception, "Unhandled exception for trace {TraceId}", traceId);
        else
            _logger.LogWarning(exception, "Handled {StatusCode} exception for trace {TraceId}", statusCode, traceId);

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = traceId;

        if (exception is ValidationException { Errors: not null } validationEx)
            problem.Extensions["errors"] = validationEx.Errors;

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}
