using System.Text.Json.Serialization;
using DotNet8.WebApi.Data;
using DotNet8.WebApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql.EntityFrameworkCore.PostgreSQL;
using Scalar.AspNetCore;
using System.Text;
using System.Threading.RateLimiting;
using DotNet8.WebApi.Controllers;
using DotNet8.WebApi.Extensions;
using DotNet8.WebApi.Services.Admin;

var builder = WebApplication.CreateBuilder(args);

// MVC / Swagger / Tools
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();
var configuredCorsOrigins = Environment
    .GetEnvironmentVariable("CORS_ALLOWED_ORIGINS")
    ?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

// CORS_ALLOWED_ORIGINS ergÃ¤nzt die Liste aus appsettings.json (z. B. um die Admin-Domain),
// statt sie zu ersetzen. So kann eine neue Domain per Railway-Variable dazukommen.
var appsettingsCorsOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();
configuredCorsOrigins = (configuredCorsOrigins ?? Array.Empty<string>())
    .Concat(appsettingsCorsOrigins)
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

const string CorsPolicyName = "ConfiguredCorsPolicy";

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy =>
    {
        if (configuredCorsOrigins is { Length: > 0 })
        {
            policy.WithOrigins(configuredCorsOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
        else
        {
            policy.AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

// ---------------------------------------------------------
// Datenbank
// ---------------------------------------------------------
var connectionString =
    $"Host={Environment.GetEnvironmentVariable("PGHOST")};" +
    $"Port={Environment.GetEnvironmentVariable("PGPORT")};" +
    $"Database={Environment.GetEnvironmentVariable("PGDATABASE")};" +
    $"Username={Environment.GetEnvironmentVariable("PGUSER")};" +
    $"Password={Environment.GetEnvironmentVariable("POSTGRES_PASSWORD")};" +
    $"Trust Server Certificate=true";

if (builder.Environment.IsDevelopment())
{
    // Dev: InMemory – keine Migration nötig / möglich
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseInMemoryDatabase("BmsDevelopmentDb"));
}
else
{
    // Prod/Stage: PostgreSQL – hier arbeiten wir mit Migrationen
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(connectionString));
}

// ---------------------------------------------------------
// Authentifizierung / Autorisierung 
// ---------------------------------------------------------
// Signing key comes only from the environment (AppSettings__Token), never from appsettings.json.
// Fails fast outside Development if it is missing or too short.
using (var startupLoggerFactory = LoggerFactory.Create(b => b.AddConsole()))
{
    var jwtKey = JwtSigningKey.Resolve(
        builder.Configuration,
        builder.Environment,
        startupLoggerFactory.CreateLogger("JwtSigningKey"));
    // Normalize so token creation (AuthService) and validation read the same value.
    builder.Configuration[JwtSigningKey.ConfigKey] = jwtKey;
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["AppSettings:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["AppSettings:Audience"],
            ValidateLifetime = true,
            IssuerSigningKey = new SymmetricSecurityKey(JwtSigningKey.GetBytes(builder.Configuration)),
            ValidateIssuerSigningKey = true
        };
        options.Events = new JwtBearerEvents
        {
            // Gesperrte Nutzer werden sofort abgewiesen, auch mit noch gÃ¼ltigem Token.
            OnTokenValidated = async context =>
            {
                if (context.Principal.TryGetUserId(out var userId))
                {
                    var access = context.HttpContext.RequestServices.GetRequiredService<UserAccessCache>();
                    if (await access.IsSuspendedAsync(userId))
                    {
                        context.Fail("Account suspended.");
                    }
                }
            }
        };
    });

// Admin: role-Claim im Token UND aktuelle Rolle in der Datenbank.
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AdminPolicy.Name, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(Roles.Admin)
        .AddRequirements(new CurrentAdminRequirement()));
});
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, CurrentAdminHandler>();

// ---------------------------------------------------------
// DI-Services
// ---------------------------------------------------------
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IGreenAreaService, GreenAreaService>();
builder.Services.AddScoped<ITreeService, TreeService>();
builder.Services.AddScoped<IInspectionService, InspectionService>();
builder.Services.AddScoped<IImageService, ImageService>();
builder.Services.AddScoped<IArboriculturalMeasuresService, ArboriculturalMeasuresService>();
builder.Services.AddScoped<IShareLinkService, ShareLinkService>();

// Demo-Konto: gemeinsamer Zugang mit Beispieldaten, wird regelmaessig zurueckgesetzt.
builder.Services.AddScoped<DemoAccountService>();
builder.Services.AddHostedService<DemoResetBackgroundService>();

// Admin-Dashboard
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<UserAccessCache>();
builder.Services.AddScoped<AdminAuditService>();
builder.Services.AddScoped<AiUsageRecorder>();
builder.Services.AddScoped<SystemSettingsService>();
builder.Services.AddScoped<PlanResolver>();
builder.Services.AddScoped<AdminUserQuery>();
builder.Services.AddHttpClient<AiServiceHealthClient>(client => client.Timeout = TimeSpan.FromSeconds(8));

// KI-VorschlÃ¤ge: Aufruf des Python-Dienstes (ai-service) Ã¼ber Railways privates Netz.
builder.Services.AddHttpClient<IInspectionAiClient, InspectionAiClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(90);
});

// Oeffentliche Kunden-Links: Anfragen pro Client begrenzen, damit niemand Tokens durchprobieren kann.
// Hinter dem Railway-Proxy steht die echte Client-IP in X-Forwarded-For.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(PublicShareController.RateLimitPolicy, context =>
    {
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].ToString();
        var clientKey = !string.IsNullOrWhiteSpace(forwardedFor)
            ? forwardedFor.Split(',')[0].Trim()
            : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(clientKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 300,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });

    // Kontoanfragen und Demo-Login sind ohne Anmeldung erreichbar: pro Client-IP begrenzen.
    options.AddPolicy(AuthController.AccountRequestRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromHours(1),
            QueueLimit = 0
        }));
    options.AddPolicy(AuthController.DemoRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0
        }));

    // KI-VorschlÃ¤ge: schont das kostenlose Gemini-Kontingent (pro Nutzer).
    options.AddPolicy(AiSuggestionControllerBase.RateLimitPolicy, context =>
    {
        var userKey = context.User.TryGetUserId(out var userId)
            ? $"user-{userId}"
            : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(userKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

var app = builder.Build();

// ---------------------------------------------------------
// DB-Migrationen automatisch anwenden (nur bei echter DB)
// ---------------------------------------------------------
if (!app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // WICHTIG: wendet ALLE bestehenden Migrationen an,
    // erstellt aber KEINE neuen Migrationen.
    db.Database.Migrate();
}

using (var seedScope = app.Services.CreateScope())
{
    var seedDb = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
    await AdminSeeder.SeedAsync(seedDb);
    await AdminBootstrap.RunAsync(seedDb, app.Configuration, app.Logger);
}

// ---------------------------------------------------------
// Pipeline
// ---------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    app.UseSwagger(opt => opt.RouteTemplate = "openapi/{documentName}.json");
    app.MapScalarApiReference(opt =>
    {
        opt.Title = "WebApi with Scalar Example";
        opt.Theme = ScalarTheme.BluePlanet;
        opt.DefaultHttpClient = new(ScalarTarget.Http, ScalarClient.Http11);
    });
}

// Middleware order is important for auth
app.UseRouting();
app.Use(async (context, next) =>
{
    await next();

    if (context.Response.StatusCode == StatusCodes.Status405MethodNotAllowed)
    {
        var allowedMethods = context.Response.Headers.Allow;
        var allowedDescription = allowedMethods.Count > 0
            ? string.Join(", ", allowedMethods.ToArray())
            : "(no Allow header was set)";

        app.Logger.LogWarning(
            "Request {Method} {Path} was rejected with 405. Allowed methods: {AllowedMethods}",
            context.Request.Method,
            context.Request.Path,
            allowedDescription);
    }
});
app.UseCors(CorsPolicyName);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Map endpoints
app.MapControllers();
app.MapGet("/", () => "BMS Backend API is running!");

app.Run();

static string ClientKey(HttpContext context)
{
    var forwardedFor = context.Request.Headers["X-Forwarded-For"].ToString();
    return !string.IsNullOrWhiteSpace(forwardedFor)
        ? forwardedFor.Split(',')[0].Trim()
        : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

public partial class Program;


