using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.ComponentModel;
using System.Security.Claims;
using System.Reflection;
using Microsoft.IdentityModel.Tokens;
using WebApi.Configure.Swagger;
using WebApi.infrastructure;
using WebApi.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var configuredWebAppBaseUrl = builder.Configuration["WebApp:BaseUrl"]
    ?? throw new InvalidOperationException("WebApp:BaseUrl is not configured.");
if (!Uri.TryCreate(configuredWebAppBaseUrl, UriKind.Absolute, out var webAppBaseUri)
    || webAppBaseUri is null
    || (webAppBaseUri.Scheme != Uri.UriSchemeHttp && webAppBaseUri.Scheme != Uri.UriSchemeHttps)
    || !string.IsNullOrEmpty(webAppBaseUri.UserInfo))
{
    throw new InvalidOperationException("WebApp:BaseUrl must be an absolute HTTP or HTTPS URL without embedded credentials.");
}

if (!builder.Environment.IsDevelopment() && webAppBaseUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException("WebApp:BaseUrl must use HTTPS outside Development.");
}

if (!webAppBaseUri.AbsoluteUri.EndsWith("/", StringComparison.Ordinal))
{
    webAppBaseUri = new Uri(webAppBaseUri.AbsoluteUri + "/", UriKind.Absolute);
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("Jwt:Issuer is not configured.");
var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("Jwt:Audience is not configured.");
var configuredJwtKey = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException(
        "Configure Jwt:SigningKey using User Secrets or an environment variable.");

byte[] jwtKeyBytes;
try
{
    jwtKeyBytes = Convert.FromBase64String(configuredJwtKey);
}
catch (FormatException ex)
{
    throw new InvalidOperationException("Jwt:SigningKey must be a Base64-encoded key.", ex);
}

if (jwtKeyBytes.Length < 32)
{
    throw new InvalidOperationException("Jwt:SigningKey must contain at least 256 bits.");
}

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddProblemDetails();

builder.Services.AddApiVersioning(options =>
{
    options.ReportApiVersions = true;
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
})
.AddMvc() 
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});


builder.Services.AddSwaggerGen(c =>
{
    c.OperationFilter<SwaggerDefaultValues>();
    c.OperationFilter<SwaggerAuthorizationOperationFilter>();
    c.CustomSchemaIds(x => x.GetCustomAttribute<DisplayNameAttribute>(false)?.DisplayName ?? x.Name);
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Enter only the JWT access token returned by POST /api/v1/auth/login. Swagger adds the Bearer prefix.",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
});

builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerGenOptions>();
builder.Services.AddHttpClient("WebAppIdentity", client =>
{
    client.BaseAddress = webAppBaseUri;
    client.Timeout = TimeSpan.FromSeconds(15);
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtKeyBytes),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
builder.Services.AddAuthorization();

var localConnectionString = builder.Configuration.GetConnectionString("LocalDatabase")
    ?? throw new InvalidOperationException("Connection string 'LocalDatabase' was not found.");
var localConnection = new SqliteConnectionStringBuilder(localConnectionString);
localConnection.DataSource = Path.Combine(builder.Environment.ContentRootPath, localConnection.DataSource);

// The SQLite context keeps the API's business database isolated from Identity data.
builder.Services.AddDbContext<SqliteContext>(options =>
{
    options.UseSqlite(localConnection.ToString());
});
builder.Services.AddScoped<Context>(services => services.GetRequiredService<SqliteContext>());


var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<Context>();
    if (context is not SqliteContext sqliteContext)
    {
        throw new InvalidOperationException("The business database must use SQLite.");
    }

    SqliteMigrationBootstrapper.Apply(sqliteContext);
    var seedDemoData = app.Environment.IsDevelopment()
        || app.Configuration.GetValue<bool>("Database:SeedDemoData");
    if (seedDemoData)
    {
        DatabaseSeeder.Seed(context);
    }
}

var versionDescriptionProvider = app.Services.GetRequiredService<IApiVersionDescriptionProvider>();

if (app.Environment.IsDevelopment() || app.Environment.IsProduction())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        foreach (var description in versionDescriptionProvider.ApiVersionDescriptions)
        {
            options.SwaggerEndpoint($"/swagger/{description.GroupName}/swagger.json",
                $"API de Gestão de Vendas - {description.GroupName.ToUpper()}");
        }
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseExceptionHandler();

app.MapControllers();

app.Run();
