using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DobreLapki.Domain.Repositories;
using DobreLapki.Domain.Security;
using DobreLapki.Domain.Services;
using DobreLapki.Domain.Storage;
using DobreLapki.Infrastructure.Options;
using DobreLapki.Infrastructure.Postgres;
using DobreLapki.Infrastructure.Repositories;
using DobreLapki.Infrastructure.Security;
using DobreLapki.Infrastructure.Storage;
using DobreLapki.Presentation.Contracts.Common;
using DobreLapki.Presentation.Middleware;
using DobreLapki.Presentation.Options;
using DobreLapki.Presentation.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Секреты не хранятся в git: шаблон — appsettings.Secrets.example.json.
builder.Configuration.AddJsonFile(
    "appsettings.Secrets.json", optional: true, reloadOnChange: true);

// В Development сразу падаем на captive dependency (DbContext в singleton и т. п.).
if (builder.Environment.IsDevelopment())
{
    builder.Host.UseDefaultServiceProvider(options =>
    {
        options.ValidateScopes = true;
        options.ValidateOnBuild = true;
    });
}

builder.Services
    .AddOptions<AppOptions>()
    .Bind(builder.Configuration.GetSection(AppOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<PersistenceOptions>()
    .Bind(builder.Configuration.GetSection(PersistenceOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<PaginationOptions>()
    .Bind(builder.Configuration.GetSection(PaginationOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton<IValidateOptions<PaginationOptions>, PaginationOptionsValidator>();

builder.Services
    .AddOptions<AuthOptions>()
    .Bind(builder.Configuration.GetSection(AuthOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var messages = context.ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => error.ErrorMessage)
            .Where(message => !string.IsNullOrWhiteSpace(message))
            .Distinct()
            .ToArray();

        var message = messages.Length > 0
            ? string.Join(" ", messages)
            : "Некорректные входные данные.";

        return new BadRequestObjectResult(
            new ErrorResponse("validation_error", message, context.HttpContext.TraceIdentifier));
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Добрые лапки API",
        Version = "v1",
        Description = "REST API приюта животных «Добрые лапки»."
    });

    var presentationXml = Path.Combine(
        AppContext.BaseDirectory,
        $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(presentationXml))
    {
        options.IncludeXmlComments(presentationXml);
    }

    var domainXml = Path.Combine(AppContext.BaseDirectory, "DobreLapki.Domain.xml");
    if (File.Exists(domainXml))
    {
        options.IncludeXmlComments(domainXml);
    }
});

builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();

var persistence = builder.Configuration
    .GetSection(PersistenceOptions.SectionName)
    .Get<PersistenceOptions>() ?? new PersistenceOptions();

if (string.Equals(persistence.Provider, "Postgres", StringComparison.OrdinalIgnoreCase))
{
    // PostgreSQL: SQL (Npgsql) — животные и заявки, EF Core — пользователи и избранное.
    builder.Services.AddPostgresPersistence(builder.Configuration);
}
else if (string.Equals(persistence.Provider, "InMemory", StringComparison.OrdinalIgnoreCase))
{
    // Заглушка для интеграционных тестов и запуска без базы данных.
    builder.Services.AddSingleton<IAnimalRepository, InMemoryAnimalRepository>();
    builder.Services.AddSingleton<IApplicationRepository, InMemoryApplicationRepository>();
    builder.Services.AddSingleton<IUserRepository, InMemoryUserRepository>();
    builder.Services.AddSingleton<IFavoritesRepository, InMemoryFavoritesRepository>();
}
else
{
    throw new InvalidOperationException(
        $"Persistence:Provider='{persistence.Provider}' не поддерживается. " +
        "Допустимые значения — 'Postgres' (реальная БД) и 'InMemory' (заглушка для тестов).");
}

builder.Services.AddSingleton<IFileStorage, MockFileStorage>();

var authOptions = builder.Configuration
    .GetSection(AuthOptions.SectionName)
    .Get<AuthOptions>() ?? new AuthOptions();

if (authOptions.Key.Length < 32)
{
    throw new InvalidOperationException(
        "Не задан ключ Auth:Jwt:Key (минимум 32 символа). " +
        "Добавьте его в appsettings.Secrets.json.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = authOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = authOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(authOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                // Токен передаётся в httpOnly-cookie, а не в заголовке Authorization.
                if (context.Request.Cookies.TryGetValue(AuthCookie.Name, out var token))
                {
                    context.Token = token;
                }

                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var value = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(value, out var userId))
                {
                    context.Fail("В токене нет идентификатора пользователя.");
                    return;
                }

                var repository = context.HttpContext.RequestServices
                    .GetRequiredService<IUserRepository>();
                var user = await repository.GetByIdAsync(
                    userId, context.HttpContext.RequestAborted);

                if (user is null)
                {
                    context.Fail("Пользователь не найден.");
                }
                else if (user.IsBlocked)
                {
                    // JWT отозвать нельзя, поэтому блокировку проверяем по БД на каждом запросе.
                    context.Fail("Аккаунт заблокирован.");
                }
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsJsonAsync(
                    new ErrorResponse(
                        "unauthorized", "Не авторизован", context.HttpContext.TraceIdentifier));
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsJsonAsync(
                    new ErrorResponse(
                        "forbidden", "Доступ запрещён", context.HttpContext.TraceIdentifier));
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddSingleton<AuthCookie>();

builder.Services.AddScoped<IAnimalService, AnimalService>();
builder.Services.AddScoped<IApplicationService, ApplicationService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUserAdminService, UserAdminService>();
builder.Services.AddScoped<IFavoriteService, FavoriteService>();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Добрые лапки API v1");
        options.RoutePrefix = "swagger";
    });
}

app.MapControllers();
app.Run();

/// <summary>Точка входа приложения, открытая для интеграционных тестов.</summary>
public partial class Program
{
}
