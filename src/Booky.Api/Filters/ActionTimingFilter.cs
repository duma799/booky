using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Booky.Api.Filters;

public sealed class ActionTimingFilter(
    IOptions<ActionTimingOptions> options,
    ILogger<ActionTimingFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var startedAt = Stopwatch.GetTimestamp();
        await next();
        var elapsedMs = (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

        var action = context.ActionDescriptor.DisplayName;
        var thresholdMs = options.Value.SlowActionMs;
        if (elapsedMs >= thresholdMs)
        {
            logger.LogWarning("Slow action {Action} took {ElapsedMs} ms (threshold {ThresholdMs} ms)",
                action, elapsedMs, thresholdMs);
        }
        else
        {
            logger.LogDebug("Action {Action} took {ElapsedMs} ms", action, elapsedMs);
        }
    }
}
