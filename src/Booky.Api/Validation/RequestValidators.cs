using Booky.Api.DTO;
using Booky.Api.DTO.Auth;
using Booky.Api.DTO.Authors;
using Booky.Api.DTO.BookPrices;
using Booky.Api.DTO.Books;
using Booky.Api.DTO.Common;
using Booky.Api.DTO.Reports;
using Booky.Api.DTO.Sales;
using Booky.Api.DTO.Sellers;
using Booky.Api.DTO.Stores;
using FluentValidation;

namespace Booky.Api.Validation;

public sealed class CredentialsRequestValidator : AbstractValidator<CredentialsRequest>
{
    public CredentialsRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(request => request.Password).NotEmpty();
    }
}

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty();
    }
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty();
    }
}

public sealed class CreateAuthorRequestValidator : AbstractValidator<CreateAuthorRequest>
{
    public CreateAuthorRequestValidator()
    {
        RuleFor(request => request.FirstName).NotEmpty();
        RuleFor(request => request.LastName).NotEmpty();
        RuleFor(request => request.Bio).NotEmpty();
    }
}

public sealed class UpdateAuthorRequestValidator : AbstractValidator<UpdateAuthorRequest>
{
    public UpdateAuthorRequestValidator()
    {
        RuleFor(request => request.FirstName).NotEmpty();
        RuleFor(request => request.LastName).NotEmpty();
        RuleFor(request => request.Bio).NotEmpty();
    }
}

public sealed class CreateStoreRequestValidator : AbstractValidator<CreateStoreRequest>
{
    public CreateStoreRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty();
        RuleFor(request => request.Address).NotEmpty();
    }
}

public sealed class UpdateStoreRequestValidator : AbstractValidator<UpdateStoreRequest>
{
    public UpdateStoreRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty();
        RuleFor(request => request.Address).NotEmpty();
    }
}

public sealed class CreateBookRequestValidator : AbstractValidator<CreateBookRequest>
{
    public CreateBookRequestValidator()
    {
        RuleFor(request => request.Title).NotEmpty();
        RuleFor(request => request.Description).NotEmpty();
        RuleFor(request => request.ISBN).NotEmpty();
        RuleFor(request => request.CategoryId).GreaterThan(0);
        RuleFor(request => request.AuthorIds).NotNull();
        RuleForEach(request => request.AuthorIds).GreaterThan(0);
    }
}

public sealed class UpdateBookRequestValidator : AbstractValidator<UpdateBookRequest>
{
    public UpdateBookRequestValidator()
    {
        RuleFor(request => request.Title).NotEmpty();
        RuleFor(request => request.Description).NotEmpty();
        RuleFor(request => request.ISBN).NotEmpty();
        RuleFor(request => request.CategoryId).GreaterThan(0);
        RuleFor(request => request.AuthorIds).NotNull();
        RuleForEach(request => request.AuthorIds).GreaterThan(0);
    }
}

public sealed class CreateBookPriceRequestValidator : AbstractValidator<CreateBookPriceRequest>
{
    public CreateBookPriceRequestValidator()
    {
        RuleFor(request => request.BookId).GreaterThan(0);
        RuleFor(request => request.StoreId).GreaterThan(0);
        RuleFor(request => request.Price).GreaterThanOrEqualTo(0).WithMessage("The price cannot be negative.");
    }
}

public sealed class UpdateBookPriceRequestValidator : AbstractValidator<UpdateBookPriceRequest>
{
    public UpdateBookPriceRequestValidator()
    {
        RuleFor(request => request.Price).GreaterThanOrEqualTo(0).WithMessage("The price cannot be negative.");
    }
}

public sealed class CreateSellerRequestValidator : AbstractValidator<CreateSellerRequest>
{
    public CreateSellerRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(request => request.Password).NotEmpty();
        RuleFor(request => request.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.LastName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.StoreId).GreaterThan(0);
    }
}

public sealed class UpdateSellerRequestValidator : AbstractValidator<UpdateSellerRequest>
{
    public UpdateSellerRequestValidator()
    {
        RuleFor(request => request.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.LastName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.StoreId).GreaterThan(0);
    }
}

public sealed class CreateSaleRequestValidator : AbstractValidator<CreateSaleRequest>
{
    public CreateSaleRequestValidator()
    {
        RuleFor(request => request.BookId).GreaterThan(0);
        RuleFor(request => request.Quantity).InclusiveBetween(1, 1000)
            .WithMessage("Quantity must be between 1 and 1000.");
    }
}

public sealed class ReportQueryValidator : AbstractValidator<ReportQuery>
{
    public ReportQueryValidator()
    {
        RuleFor(query => ReportPeriod.Resolve(query))
            .Must(period => period.From <= period.To)
            .WithMessage("'from' must be on or before 'to'.")
            .DependentRules(() => RuleFor(query => ReportPeriod.Resolve(query))
                .Must(period => period.Days <= ReportPeriod.MaxDays)
                .WithMessage("The period cannot be longer than one year.")
                .OverridePropertyName(nameof(ReportQuery.From)))
            .OverridePropertyName(nameof(ReportQuery.From));
        RuleFor(query => query.StoreId).GreaterThan(0);
        RuleFor(query => query.Limit).InclusiveBetween(1, 100)
            .WithMessage("Limit must be between 1 and 100.");
    }
}

public sealed class PageQueryValidator : AbstractValidator<PageQuery>
{
    public PageQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(100);
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageQuery.MaxPageSize)
            .WithMessage($"PageSize must be between 1 and {PageQuery.MaxPageSize}.");
    }
}

public sealed class BookQueryValidator : AbstractValidator<BookQuery>
{
    private static readonly string[] SortFields = [BookQuery.SortById, BookQuery.SortByTitle];

    public BookQueryValidator()
    {
        Include(new PageQueryValidator());
        RuleFor(query => query.CategoryId).GreaterThan(0);
        RuleFor(query => query.AuthorId).GreaterThan(0);
        RuleFor(query => query.StoreId).GreaterThan(0);
        RuleFor(query => query.MinPrice).GreaterThanOrEqualTo(0);
        RuleFor(query => query.MaxPrice).GreaterThanOrEqualTo(0);
        RuleFor(query => query.MinPrice)
            .LessThanOrEqualTo(query => query.MaxPrice!.Value)
            .When(query => query.MinPrice is not null && query.MaxPrice is not null)
            .WithMessage("MinPrice must be less than or equal to MaxPrice.");
        RuleFor(query => query.SortBy)
            .Must(sortBy => SortFields.Contains(sortBy, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"SortBy must be one of: {string.Join(", ", SortFields)}.");
    }
}
