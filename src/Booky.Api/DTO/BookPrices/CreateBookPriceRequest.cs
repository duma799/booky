using System.Text.Json.Serialization;

namespace Booky.Api.DTO.BookPrices;

public record CreateBookPriceRequest(
    [property: JsonRequired] int BookId,
    [property: JsonRequired] int StoreId,
    [property: JsonRequired] decimal Price);
