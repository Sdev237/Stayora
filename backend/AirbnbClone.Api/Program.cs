using System.Text;
using AirbnbClone.Api.Data;
using AirbnbClone.Api.GraphQL.Mutations;
using AirbnbClone.Api.GraphQL.Queries;
using AirbnbClone.Api.GraphQL.Types;
using AirbnbClone.Api.Services;
using HotChocolate.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Configure Kestrel to listen on 0.0.0.0 and the dynamic PORT injected by Google Cloud Run (default 8080)
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// 1. PostgreSQL (Npgsql) Database Configuration with Pooled Factory for Hot Chocolate concurrency
var postgresConnectionString = DatabaseConfigHelper.ResolvePostgresConnectionString(builder.Configuration);

builder.Services.AddPooledDbContextFactory<AppDbContext>(options =>
{
    options.UseNpgsql(postgresConnectionString, npgsqlOptions =>
    {
        npgsqlOptions.CommandTimeout(30);
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorCodesToAdd: null);
    });
});

builder.Services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

// 2. Custom Business Services
builder.Services.AddSingleton<IAuthService, AuthService>();
builder.Services.AddSingleton<IRedisCacheService, RedisCacheService>();
builder.Services.AddSingleton<ICloudinaryService, CloudinaryService>();
builder.Services.AddSingleton<IStripeService, StripeService>();

// 3. JWT Authentication & Authorization (no hardcoded secrets)
var jwtKey = AuthService.ResolveJwtSecretKey(builder.Configuration);
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "StayCozyApi";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "StayCozyClient";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();
builder.Services.AddControllers();

// 4. CORS Policy for Vercel Frontend & Local Development (never '*' with credentials)
var allowedOrigins = ResolveAllowedOrigins(builder.Configuration, builder.Environment.IsDevelopment());

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.SetIsOriginAllowed(origin => IsOriginAllowed(origin, allowedOrigins))
              .WithHeaders("Authorization", "Content-Type", "Accept", "Origin", "X-Requested-With", "Apollo-Require-Preflight")
              .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
              .AllowCredentials();
    });
});

// 5. Hot Chocolate GraphQL Configuration with depth limit against recursive DoS
builder.Services
    .AddGraphQLServer()
    .RegisterDbContext<AppDbContext>(DbContextKind.Resolver)
    .AddQueryType<Query>()
    .AddMutationType<Mutation>()
    .AddSubscriptionType<AirbnbClone.Api.GraphQL.Subscriptions.Subscription>()
    .AddType<ListingType>()
    .AddType<UserType>()
    .AddType<BookingType>()
    .AddProjections()
    .AddFiltering()
    .AddSorting()
    .AddAuthorization()
    .AddInMemorySubscriptions()
    .AddMaxExecutionDepthRule(10)
    .ModifyRequestOptions(opt => opt.IncludeExceptionDetails = builder.Environment.IsDevelopment());

var app = builder.Build();

// 6. Global Exception Handler for REST endpoints (prevents stack trace exposure in Production)
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(exceptionApp =>
    {
        exceptionApp.Run(async context =>
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Une erreur interne est survenue. Veuillez réessayer ultérieurement."
            });
        });
    });
}

// 7. Forwarded Headers for Google Cloud Run / Reverse Proxy TLS termination
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

// 8. HTTP Pipeline Middleware
app.UseCors("AllowFrontend");

if (app.Environment.IsProduction() && allowedOrigins.Count == 0)
{
    app.Logger.LogWarning("CORS: No FrontendUrl or CORS_ORIGINS configured in Production. Browser requests from external origins will be blocked.");
}

app.UseWebSockets();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGraphQL("/graphql").WithOptions(new GraphQLServerOptions
{
    Tool = { Enable = true }
});

// Health check endpoint for Google Cloud Run / container liveness probes
app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    app = "StayCozy API",
    databaseProvider = "PostgreSQL",
    timestamp = DateTime.UtcNow
}));

// Fallback status endpoint
app.MapGet("/", () => Results.Ok(new
{
    status = "Online",
    name = "StayCozy GraphQL API",
    version = "1.0.0",
    databaseProvider = "PostgreSQL",
    graphql = "/graphql",
    health = "/health",
    timestamp = DateTime.UtcNow
}));

// 9. Apply EF Core Migrations and Seed Database
try
{
    await DbInitializer.InitializeAsync(app.Services);
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "An error occurred during database migration or seeding.");
}

app.Run();

static HashSet<string> ResolveAllowedOrigins(IConfiguration configuration, bool isDevelopment)
{
    var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    if (isDevelopment)
    {
        origins.Add("http://localhost:5173");
        origins.Add("http://localhost:5174");
        origins.Add("http://localhost:3000");
        origins.Add("http://127.0.0.1:5173");
        origins.Add("http://127.0.0.1:5174");
    }

    void AddSplit(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;
        foreach (var item in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = item.TrimEnd('/');
            if (!string.IsNullOrWhiteSpace(normalized) && normalized != "*")
            {
                origins.Add(normalized);
            }
        }
    }

    AddSplit(configuration["FrontendUrl"]);
    AddSplit(configuration["FRONTEND_URL"]);
    AddSplit(configuration["CORS_ORIGINS"]);

    var sectionOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
    if (sectionOrigins != null)
    {
        foreach (var item in sectionOrigins)
        {
            AddSplit(item);
        }
    }

    return origins;
}

static bool IsOriginAllowed(string origin, HashSet<string> allowedOrigins)
{
    if (string.IsNullOrWhiteSpace(origin)) return false;

    var normalizedOrigin = origin.TrimEnd('/');
    if (allowedOrigins.Contains(normalizedOrigin))
    {
        return true;
    }

    // Support wildcard patterns such as https://*.vercel.app
    foreach (var pattern in allowedOrigins)
    {
        if (pattern.StartsWith("https://*.", StringComparison.OrdinalIgnoreCase))
        {
            var suffix = pattern["https://*".Length..]; // e.g. ".vercel.app"
            if (normalizedOrigin.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                normalizedOrigin.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
    }

    return false;
}
