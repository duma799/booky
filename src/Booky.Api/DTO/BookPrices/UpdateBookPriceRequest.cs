using System.Text.Json.Serialization;

namespace Booky.Api.DTO.BookPrices;

public record UpdateBookPriceRequest([property: JsonRequired] decimal Price);
