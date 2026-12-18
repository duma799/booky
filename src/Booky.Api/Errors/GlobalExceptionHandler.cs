using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Booky.Api.Errors;

public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private static readonly Dictionary<string, string> ConstraintMessages = new()
    {
        ["UserNameIndex"] = "An account with this email already exists.",
        ["PK_BookPrices"] = "A price already exists for this book in this store.",
        ["FK_Books_Categories_CategoryId"] = "The category still has books.",
        ["FK_Sellers_Stores_StoreId"] = "The store still has sellers.",
        ["FK_Sales_Stores_StoreId"] = "The store has sales and cannot be deleted.",
        ["FK_Sales_Books_BookId"] = "The book has sales and cannot be deleted.",
    };

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogInformation("Request {Method} {Path} was cancelled by the client",
                httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var (status, title, detail) = Describe(exception);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Request {Method} {Path} failed with {StatusCode}",
                httpContext.Request.Method, httpContext.Request.Path, status);
        }
        else
        {
            logger.LogWarning("Request {Method} {Path} failed with {StatusCode}: {Detail}",
                httpContext.Request.Method, httpContext.Request.Path, status, detail);
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        if (status >= StatusCodes.Status500InternalServerError && environment.IsDevelopment())
        {
            problem.Extensions["exception"] = exception.ToString();
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static (int Status, string Title, string Detail) Describe(Exception exception) => exception switch
    {
        AppException app => (app.StatusCode, app.Title, app.Message),

        DbUpdateConcurrencyException
            => (StatusCodes.Status409Conflict, "Conflict",
                "The record was changed or deleted by another request. Reload it and try again."),

        DbUpdateException { InnerException: PostgresException postgres }
            when postgres.SqlState is PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation
            => (StatusCodes.Status409Conflict, "Conflict", ConstraintMessage(postgres)),

        NpgsqlException { IsTransient: true } or DbUpdateException { InnerException: NpgsqlException { IsTransient: true } }
            => (StatusCodes.Status503ServiceUnavailable, "Service unavailable",
                "The database is temporarily unavailable. Try again later."),

        BadHttpRequestException badRequest
            => (badRequest.StatusCode, "Bad request", badRequest.Message),

        _ => (StatusCodes.Status500InternalServerError, "Server error",
            "An unexpected error occurred. Use traceId when reporting the problem.")
    };

    private static string ConstraintMessage(PostgresException postgres)
    {
        if (postgres.ConstraintName is not null
            && ConstraintMessages.TryGetValue(postgres.ConstraintName, out var message))
        {
            return message;
        }

        return postgres.SqlState == PostgresErrorCodes.UniqueViolation
            ? "A record with the same key already exists."
            : "The record is referenced by other data.";
    }
}
