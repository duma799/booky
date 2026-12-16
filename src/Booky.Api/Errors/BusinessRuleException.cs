namespace Booky.Api.Errors;

public sealed class BusinessRuleException(string message)
    : AppException(message, StatusCodes.Status400BadRequest, "Business rule violated");
