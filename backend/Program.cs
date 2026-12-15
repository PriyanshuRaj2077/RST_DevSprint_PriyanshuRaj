using System.Security.Claims;
using System.Text;
using ExamSphere.Api.BackgroundServices;
using ExamSphere.Api.Data;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var portEnv = FirstNonEmpty(Environment.GetEnvironmentVariable("PORT"));
if (!string.IsNullOrWhiteSpace(portEnv))
{
    builder.WebHost.UseUrls($"http://+:{portEnv}");
}

var rawConnectionString = FirstNonEmpty(
        Environment.GetEnvironmentVariable("DATABASE_CONNECTION_STRING"),
        Environment.GetEnvironmentVariable("DATABASE_URL"),
        builder.Configuration.GetConnectionString("DefaultConnection"))
    ?? throw new InvalidOperationException("Database connection string is not configured.");

var connectionString = NormalizePostgresConnectionString(rawConnectionString);

var jwtSecret = FirstNonEmpty(
        Environment.GetEnvironmentVariable("JWT_SECRET"),
        builder.Configuration["Jwt:Secret"])
    ?? throw new InvalidOperationException("JWT secret is not configured.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "ExamSphere.Api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "ExamSphere.Client";

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<SubjectService>();
builder.Services.AddScoped<QuestionService>();
builder.Services.AddScoped<ExamService>();
builder.Services.AddScoped<EvaluationService>();
builder.Services.AddScoped<AttemptService>();
builder.Services.AddScoped<ResultService>();
builder.Services.AddScoped<MonitoringService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddHostedService<ExamAutoFinalizerService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userIdClaim = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!Guid.TryParse(userIdClaim, out var userId))
                {
                    context.Fail("Invalid user identifier claim.");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var isActiveUser = await db.Users
                    .AsNoTracking()
                    .AnyAsync(u => u.Id == userId && u.IsActive, context.HttpContext.RequestAborted);

                if (!isActiveUser)
                {
                    context.Fail("User account is inactive.");
                }
            }
        };
    });

builder.Services.AddAuthorization();

var allowedOriginsRaw = Environment.GetEnvironmentVariable("ALLOWED_ORIGINS")
    ?? builder.Configuration["Cors:AllowedOrigins"];

var configuredOrigins = (allowedOriginsRaw ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Select(o => o.TrimEnd('/'))
    .Where(o => !string.IsNullOrWhiteSpace(o))
    .ToList();

var defaultLocalOrigins = new[] { "http://localhost:5173", "http://localhost:3000" };
var effectiveOrigins = configuredOrigins
    .Concat(builder.Environment.IsDevelopment() || configuredOrigins.Count == 0 ? defaultLocalOrigins : [])
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (effectiveOrigins.Contains("*"))
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            policy.WithOrigins(effectiveOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ExamSphere API",
        Version = "v1",
        Description = "Online Examination and Proctoring Platform API"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT Bearer token."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

var enableSwagger = app.Environment.IsDevelopment()
    || string.Equals(Environment.GetEnvironmentVariable("ENABLE_SWAGGER"), "true", StringComparison.OrdinalIgnoreCase);

if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

var runningInContainer = string.Equals(
    Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"),
    "true",
    StringComparison.OrdinalIgnoreCase);

if (!app.Environment.IsDevelopment() && !runningInContainer)
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok", utc = DateTime.UtcNow })).AllowAnonymous();
app.MapControllers();

app.Run();

static string? FirstNonEmpty(params string?[] candidates) =>
    candidates.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();

static string NormalizePostgresConnectionString(string raw)
{
    var cleaned = raw.Trim();

    // Handle accidental wrapping quotes or trailing quotes/semicolon from copy-pasted snippets
    if (cleaned.StartsWith("psql ", StringComparison.OrdinalIgnoreCase))
    {
        cleaned = cleaned[5..].Trim();
    }

    cleaned = cleaned.Trim().Trim('"', '\'').Trim();

    var uriStart = cleaned.IndexOf("postgresql://", StringComparison.OrdinalIgnoreCase);
    if (uriStart < 0)
    {
        uriStart = cleaned.IndexOf("postgres://", StringComparison.OrdinalIgnoreCase);
    }

    if (uriStart >= 0)
    {
        var uriPart = cleaned[uriStart..].Trim().TrimEnd('"', '\'', ';', ')');
        var uri = new Uri(uriPart);
        var userInfoParts = uri.UserInfo.Split(':', 2);
        var username = Uri.UnescapeDataString(userInfoParts[0]);
        var password = userInfoParts.Length > 1 ? Uri.UnescapeDataString(userInfoParts[1]) : string.Empty;

        var csb = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = username,
            Password = password
        };

        if (!string.IsNullOrWhiteSpace(uri.Query))
        {
            var pairs = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var pair in pairs)
            {
                var kv = pair.Split('=', 2);
                if (kv.Length != 2) continue;
                var key = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                var value = Uri.UnescapeDataString(kv[1]).Replace("-", string.Empty, StringComparison.Ordinal);

                if (key == "sslmode" && Enum.TryParse<SslMode>(value, ignoreCase: true, out var sslMode))
                {
                    csb.SslMode = sslMode;
                }
                else if (key == "channel_binding" && Enum.TryParse<ChannelBinding>(value, ignoreCase: true, out var cb))
                {
                    csb.ChannelBinding = cb;
                }
            }
        }

        return csb.ConnectionString;
    }

    // Key=Value format: drop any blank segments or non-key=value trailing artifacts (e.g., stray quotes or code tokens)
    var validPairs = cleaned
        .Replace("\r", string.Empty, StringComparison.Ordinal)
        .Replace("\n", ";", StringComparison.Ordinal)
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(seg => seg.Trim().TrimEnd('"', '\''))
        .Where(seg => seg.Contains('=', StringComparison.Ordinal))
        .ToList();

    var rebuilt = string.Join(';', validPairs);
    try
    {
        var validated = new NpgsqlConnectionStringBuilder(rebuilt);
        return validated.ConnectionString;
    }
    catch (ArgumentException ex)
    {
        var keysOnly = string.Join(", ", validPairs.Select(p => p.Split('=', 2)[0].Trim()));
        throw new InvalidOperationException(
            $"Invalid PostgreSQL connection string format ({ex.Message}). Detected keys: [{keysOnly}]. " +
            "Please paste only the raw Neon connection string (Host=... or postgresql://...) into DATABASE_CONNECTION_STRING.",
            ex);
    }
}
