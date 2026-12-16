using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Errors;
using Booky.Api.OpenApi;
using Booky.Api.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(options => options.Filters.Add<RequestValidationFilter>());
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddValidatorsFromAssemblyContaining<CredentialsRequestValidator>();
builder.Services.AddDbContext<BookyDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Booky")));

builder.Services.AddAuthentication(IdentityConstants.BearerScheme)
    .AddBearerToken(IdentityConstants.BearerScheme);
builder.Services.AddIdentityCore<IdentityUser>(options => options.User.RequireUniqueEmail = true)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<BookyDbContext>()
    .AddSignInManager();
builder.Services.AddAuthorization();

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer(BearerOpenApi.AddSchemeAsync);
    options.AddOperationTransformer(BearerOpenApi.RequireBearerAsync);
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Booky API v1"));
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

if (app.Configuration.GetValue<bool>("Database:ApplyMigrations"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<BookyDbContext>();
    await dbContext.Database.MigrateAsync();
}

await IdentityBootstrap.InitializeAsync(app.Services, app.Configuration);
await app.RunAsync();
