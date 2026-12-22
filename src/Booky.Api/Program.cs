using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Errors;
using Booky.Api.Filters;
using Booky.Api.Middleware;
using Booky.Api.OpenApi;
using Booky.Api.Services;
using Booky.Api.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, configuration) => configuration
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.Services.AddOptions<ActionTimingOptions>()
        .BindConfiguration(ActionTimingOptions.SectionName)
        .ValidateDataAnnotations()
        .ValidateOnStart();
    builder.Services.AddControllers(options =>
    {
        options.Filters.Add<ActionTimingFilter>();
        options.Filters.Add<RequestValidationFilter>();
    });
    builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    {
        if (CorrelationIdMiddleware.Get(context.HttpContext) is { } correlationId)
        {
            context.ProblemDetails.Extensions["correlationId"] = correlationId;
        }
    });
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddValidatorsFromAssemblyContaining<CredentialsRequestValidator>();
    builder.Services.AddDbContext<BookyDbContext>(options => options
        .UseNpgsql(builder.Configuration.GetConnectionString("Booky"))
        .ConfigureWarnings(warnings => warnings.Log(
            (RelationalEventId.CommandError, LogLevel.Debug),
            (CoreEventId.SaveChangesFailed, LogLevel.Debug),
            (CoreEventId.QueryIterationFailed, LogLevel.Debug))));

    builder.Services.AddOptions<JwtOptions>()
        .BindConfiguration(JwtOptions.SectionName)
        .ValidateDataAnnotations()
        .ValidateOnStart();
    builder.Services.AddSingleton<JwtTokenService>();
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
    builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
        .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
        {
            var jwt = jwtOptions.Value;
            bearer.MapInboundClaims = false;
            bearer.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = jwt.Issuer,
                ValidAudience = jwt.Audience,
                IssuerSigningKey = JwtTokenService.CreateSigningKey(jwt),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = BookyClaims.Email,
                RoleClaimType = BookyClaims.Role
            };
        });
    builder.Services.AddIdentityCore<IdentityUser>(options => options.User.RequireUniqueEmail = true)
        .AddRoles<IdentityRole>()
        .AddEntityFrameworkStores<BookyDbContext>()
        .AddSignInManager();
    builder.Services.AddAuthorizationBuilder().AddBookyPolicies();
    builder.Services.AddSingleton<IAuthorizationHandler, StoreAccessHandler>();
    builder.Services.AddScoped<ReportService>();

    builder.Services.AddOpenApi(options =>
    {
        options.AddDocumentTransformer(BearerOpenApi.AddSchemeAsync);
        options.AddOperationTransformer(BearerOpenApi.RequireBearerAsync);
    });

    var app = builder.Build();

    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseSerilogRequestLogging(options => options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
    {
        diagnostics.Set("UserId", httpContext.User.FindFirst(BookyClaims.UserId)?.Value);
    });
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
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Booky API failed to start");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
