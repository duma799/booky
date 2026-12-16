namespace Booky.Api.Errors;

public sealed class NotFoundException(string message)
    : AppException(message, StatusCodes.Status404NotFound, "Resource not found");
