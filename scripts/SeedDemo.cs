#:property PublishAot=false

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

var address = args.FirstOrDefault() ?? "http://localhost:5080";
if (!Uri.TryCreate(address, UriKind.Absolute, out var baseAddress) || !baseAddress.IsLoopback ||
    (baseAddress.Scheme != Uri.UriSchemeHttp && baseAddress.Scheme != Uri.UriSchemeHttps))
{
    Console.Error.WriteLine("Enter a local HTTP(S) address for Booky.");
    return 1;
}

var email = Environment.GetEnvironmentVariable("BOOKY_DEMO_EMAIL");
if (string.IsNullOrWhiteSpace(email))
{
    Console.Write("Admin email: ");
    email = Console.ReadLine();
}

var password = Environment.GetEnvironmentVariable("BOOKY_DEMO_PASSWORD");
if (string.IsNullOrWhiteSpace(password) && !Console.IsInputRedirected)
{
    password = ReadPassword();
}

if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
{
    Console.Error.WriteLine("Enter the SuperUser email and password.");
    return 1;
}

using var api = new HttpClient { BaseAddress = baseAddress, Timeout = TimeSpan.FromSeconds(10) };
try
{
    var login = await PostAsync<LoginResponse>("/api/auth/login", new { email, password }, HttpStatusCode.OK);
    api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

    const string categoryName = "Science Fiction";
    var category = await GetOrCreateAsync<Category>("/api/categories", new { name = categoryName },
        item => item.Name == categoryName, categoryName);

    const string firstName = "Anna";
    const string lastName = "Orlova";
    const string bio = "Author of science fiction novels.";
    var author = await GetOrCreateAsync<Author>("/api/authors", new { firstName, lastName, bio },
        item => item.FirstName == firstName && item.LastName == lastName && item.Bio == bio, lastName);

    const string title = "City in Orbit";
    const string isbn = "9780000000002";
    var book = await GetOrCreateAsync<Book>("/api/books", new
    {
        title,
        description = "A novel about life on an orbital station.",
        isbn,
        categoryId = category.Id,
        authorIds = new[] { author.Id }
    }, item => item.Title == title && item.Isbn == isbn && item.CategoryId == category.Id && item.AuthorIds.Contains(author.Id), isbn);

    Console.WriteLine($"Book \"{book.Title}\", ID {book.Id}");
    var stores = new[]
    {
        (Name: "Booky — Kentron", Address: "Yerevan, Kentron", Price: 2500m),
        (Name: "Booky — Arabkir", Address: "Yerevan, Arabkir", Price: 3000m)
    };

    var seededStores = new List<Store>();
    foreach (var entry in stores)
    {
        var store = await GetOrCreateAsync<Store>("/api/stores", new { entry.Name, entry.Address },
            item => item.Name == entry.Name && item.Address == entry.Address, entry.Name);
        var path = $"/api/book-prices/{book.Id}/{store.Id}";
        using var response = await api.GetAsync(path);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            await PostAsync<BookPrice>("/api/book-prices", new BookPrice(book.Id, store.Id, entry.Price), HttpStatusCode.Created);
        }
        else
        {
            response.EnsureSuccessStatusCode();
        }

        var savedPrice = await api.GetFromJsonAsync<BookPrice>(path)
            ?? throw new InvalidOperationException($"Empty response from {path}.");
        Console.WriteLine($"{store.Name}, ID {store.Id}, price {savedPrice.Price} — GET {path}");
        seededStores.Add(store);
    }

    var sellerPassword = Environment.GetEnvironmentVariable("BOOKY_DEMO_SELLER_PASSWORD") ?? "Seller123!";
    var sellers = new[]
    {
        (Email: "seller.kentron@booky.local", FirstName: "Aram", LastName: "Petrosyan", Quantities: new[] { 1, 2, 3 }),
        (Email: "seller.arabkir@booky.local", FirstName: "Lilit", LastName: "Sargsyan", Quantities: new[] { 2 })
    };

    var adminAuthorization = api.DefaultRequestHeaders.Authorization;
    for (var index = 0; index < sellers.Length; index++)
    {
        var plan = sellers[index];
        var store = seededStores[index];
        var seller = await GetOrCreateAsync<Seller>("/api/sellers", new
        {
            email = plan.Email,
            password = sellerPassword,
            firstName = plan.FirstName,
            lastName = plan.LastName,
            storeId = store.Id
        }, item => item.Email == plan.Email);

        if (!seller.IsActive || seller.StoreId != store.Id)
        {
            Console.WriteLine($"Seller {plan.Email} is inactive or works in another store, so sales were skipped.");
            continue;
        }

        var sellerLogin = await PostAsync<LoginResponse>("/api/auth/login",
            new { email = plan.Email, password = sellerPassword }, HttpStatusCode.OK);
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sellerLogin.AccessToken);
        try
        {
            var existingSales = await api.GetFromJsonAsync<Sale[]>("/api/sales")
                ?? throw new InvalidOperationException("Empty response from /api/sales.");
            if (!existingSales.Any(sale => sale.SellerId == seller.Id))
            {
                foreach (var quantity in plan.Quantities)
                {
                    await PostAsync<Sale>("/api/sales", new { bookId = book.Id, quantity }, HttpStatusCode.Created);
                }
            }

            var sales = await api.GetFromJsonAsync<Sale[]>("/api/sales")
                ?? throw new InvalidOperationException("Empty response from /api/sales.");
            var own = sales.Where(sale => sale.SellerId == seller.Id).ToArray();
            Console.WriteLine($"Seller {plan.Email} ({store.Name}): {own.Length} sales, revenue {own.Sum(sale => sale.TotalPrice)}");
        }
        finally
        {
            api.DefaultRequestHeaders.Authorization = adminAuthorization;
        }
    }

    Console.WriteLine("Reports: GET /api/reports/sales-by-store, top-books, sales-by-seller, revenue-by-day");
}
catch (Exception error) when (error is HttpRequestException or InvalidOperationException or TaskCanceledException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

return 0;

async Task<T> GetOrCreateAsync<T>(string path, object body, Func<T, bool> matches, string? search = null) where T : class
{
    T[] items;
    if (search is null)
    {
        items = await api.GetFromJsonAsync<T[]>(path)
            ?? throw new InvalidOperationException($"Empty response from {path}.");
    }
    else
    {
        var page = await api.GetFromJsonAsync<Page<T>>($"{path}?search={Uri.EscapeDataString(search)}&pageSize=100")
            ?? throw new InvalidOperationException($"Empty response from {path}.");
        items = page.Items;
    }

    return items.FirstOrDefault(matches) ?? await PostAsync<T>(path, body, HttpStatusCode.Created);
}

async Task<T> PostAsync<T>(string path, object body, HttpStatusCode expectedStatus) where T : class
{
    using var response = await api.PostAsJsonAsync(path, body);
    if (response.StatusCode != expectedStatus)
    {
        throw new InvalidOperationException($"POST {path} returned {(int)response.StatusCode}, expected {(int)expectedStatus}.");
    }

    return await response.Content.ReadFromJsonAsync<T>()
        ?? throw new InvalidOperationException($"Empty response from POST {path}.");
}

static string ReadPassword()
{
    Console.Write("Admin password: ");
    var password = new StringBuilder();
    for (var key = Console.ReadKey(intercept: true); key.Key != ConsoleKey.Enter; key = Console.ReadKey(intercept: true))
    {
        if (key.Key == ConsoleKey.Backspace && password.Length > 0)
        {
            password.Length--;
        }
        else if (!char.IsControl(key.KeyChar))
        {
            password.Append(key.KeyChar);
        }
    }

    Console.WriteLine();
    return password.ToString();
}

record LoginResponse(string AccessToken);
record Page<T>(T[] Items, int TotalCount);
record Category(int Id, string Name);
record Author(int Id, string FirstName, string LastName, string Bio);
record Book(int Id, string Title, string Isbn, int CategoryId, int[] AuthorIds);
record Store(int Id, string Name, string Address);
record BookPrice(int BookId, int StoreId, decimal Price);
record Seller(int Id, string Email, int StoreId, bool IsActive);
record Sale(int Id, int SellerId, int StoreId, decimal TotalPrice);
