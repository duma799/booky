using System.ComponentModel.DataAnnotations;

namespace Booky.Api.Filters;

public sealed class ActionTimingOptions
{
    public const string SectionName = "Filters";

    [Range(1, 60000)]
    public int SlowActionMs { get; init; } = 500;
}
