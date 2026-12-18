using System.ComponentModel.DataAnnotations;

namespace Booky.Api.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = "";

    [Required]
    public string Audience { get; init; } = "";

    [Required]
    [MinLength(32)]
    public string SigningKey { get; init; } = "";

    [Range(1, 1440)]
    public int LifetimeMinutes { get; init; } = 60;
}
