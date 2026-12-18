namespace Booky.Api.DTO.Auth;

public record LoginResponse(string AccessToken, string TokenType, int ExpiresIn);
