using System.Text;
using AirbnbClone.Api.Data;
using AirbnbClone.Api.GraphQL.Mutations;
using AirbnbClone.Api.GraphQL.Queries;
using AirbnbClone.Api.GraphQL.Types;
using AirbnbClone.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Enable legacy timestamp behavior for Npgsql to seamlessly handle DateTime across PostgreSQL & SQL Server
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

// 1. Database Configuration (SQL Server for Local Dev vs PostgreSQL for Production / Cloud)
var (databaseProvider, connectionString) = ResolveDatabaseConfig(builder.Configuration);

builder.Services.AddPooledDbContextFactory<AppDbContext>(options =>
{
    if (databaseProvider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
    {
        options.UseNpgsql(connectionString, npgsqlOptions =>
        {
            npgsqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorCodesToAdd: null);
        });
    }
    else
    {
        options.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorNumbersToAdd: null);
        });
    }
});

builder.Services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

// 2. Custom Business Services
builder.Services.AddSingleton<IAuthService, AuthService>();
builder.Services.AddSingleton<IRedisCacheService, RedisCacheService>();
builder.Services.AddSingleton<ICloudinaryService, CloudinaryService>();
builder.Services.AddSingleton<IStripeService, StripeService>();

// 3. JWT Authentication & Authorization
var jwtKey = builder.Configuration["Jwt:Key"] ?? "StayCozySuperSecretKeyThatMustBeAtLeast32BytesLong!";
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

// 4. CORS Policy (Production origins from config / Vercel + Local dev fallback)
var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? builder.Configuration["CORS_ORIGINS"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (configuredOrigins.Length > 0)
        {
            policy.WithOrigins(configuredOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
        else
        {
            policy.SetIsOriginAllowed(_ => true)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

// 5. Hot Chocolate GraphQL Configuration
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
    .ModifyRequestOptions(opt => opt.IncludeExceptionDetails = builder.Environment.IsDevelopment());

var app = builder.Build();

// 6. Forwarded Headers for Reverse Proxy (Nginx, OCI Load Balancer, Traefik, Cloudflare)
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

// 7. HTTP Pipeline Middleware
app.UseCors("AllowFrontend");

app.UseWebSockets();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGraphQL("/graphql");

// Health check endpoint (for Oracle Cloud health monitoring, Docker healthcheck, and Uptime monitors)
app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    app = "StayCozy API",
    databaseProvider,
    timestamp = DateTime.UtcNow
}));

// Fallback status endpoint
app.MapGet("/", () => Results.Ok(new
{
    status = "Online",
    name = "StayCozy GraphQL API",
    version = "1.0.0",
    databaseProvider,
    graphql = "/graphql",
    health = "/health",
    timestamp = DateTime.UtcNow
}));

// 8. Initialize and Seed Database
try
{
    await DbInitializer.InitializeAsync(app.Services);
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "An error occurred during database initialization / seeding.");
}

app.Run();

// Helper method to resolve Database Provider and Connection String
static (string Provider, string ConnectionString) ResolveDatabaseConfig(IConfiguration config)
{
    // 1. Check explicit provider setting
    var provider = config["DatabaseProvider"]?.Trim();

    // 2. Resolve raw connection string from DefaultConnection, DATABASE_URL or fallback
    var rawConnection = config.GetConnectionString("DefaultConnection")
        ?? config["DATABASE_URL"]
        ?? "Server=(localdb)\\mssqllocaldb;Database=AirbnbCloneDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;";

    // 3. Support standard PostgreSQL URI format (postgres://user:password@host:port/database)
    if (rawConnection.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
        rawConnection.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        var uri = new Uri(rawConnection);
        var userInfo = uri.UserInfo.Split(':');
        var username = userInfo.Length > 0 ? userInfo[0] : "postgres";
        var password = userInfo.Length > 1 ? userInfo[1] : "";
        var host = uri.Host;
        var port = uri.Port > 0 ? uri.Port : 5432;
        var database = uri.AbsolutePath.TrimStart('/');
        var npgsqlConn = $"Host={host};Port={port};Database={database};Username={username};Password={password};SSL Mode=Prefer;Trust Server Certificate=true;";
        return ("PostgreSQL", npgsqlConn);
    }

    // 4. Auto-detect if provider not explicitly set
    if (string.IsNullOrEmpty(provider))
    {
        if (rawConnection.Contains("Host=", StringComparison.OrdinalIgnoreCase) ||
            rawConnection.Contains("Username=", StringComparison.OrdinalIgnoreCase))
        {
            provider = "PostgreSQL";
        }
        else
        {
            provider = "SqlServer";
        }
    }

    return (provider, rawConnection);
}
