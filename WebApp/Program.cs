using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.HttpOverrides;
using RazorClassLibrary;
using WebApp.Data;
using WebApp.Models;
using WebApp.Services;

var builder = WebApplication.CreateBuilder(args);

var configuredWebApiBaseUrl = builder.Configuration["WebApi:BaseUrl"]
    ?? throw new InvalidOperationException(
        "WebApi:BaseUrl is not configured for the current environment.");
if (!Uri.TryCreate(configuredWebApiBaseUrl, UriKind.Absolute, out var webApiBaseUri)
    || webApiBaseUri is null
    || (webApiBaseUri.Scheme != Uri.UriSchemeHttp && webApiBaseUri.Scheme != Uri.UriSchemeHttps)
    || !string.IsNullOrEmpty(webApiBaseUri.UserInfo))
{
    throw new InvalidOperationException(
        "WebApi:BaseUrl must be an absolute HTTP or HTTPS URL without embedded credentials.");
}

if (!builder.Environment.IsDevelopment() && webApiBaseUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException("WebApi:BaseUrl must use HTTPS outside Development.");
}

if (!webApiBaseUri.AbsoluteUri.EndsWith("/", StringComparison.Ordinal))
{
    webApiBaseUri = new Uri(webApiBaseUri.AbsoluteUri + "/", UriKind.Absolute);
}

var webApiClientSettings = new WebApiClientSettings(webApiBaseUri);

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(webApiClientSettings);
builder.Services.AddHttpClient(WebApiClientSettings.ClientName, client =>
{
    client.BaseAddress = webApiClientSettings.BaseAddress;
});
builder.Services.UrlRout("/About");

var localUsersConnectionString = builder.Configuration.GetConnectionString("LocalUsersDatabase")
    ?? throw new InvalidOperationException("Connection string 'LocalUsersDatabase' was not found.");
var localUsersConnection = new SqliteConnectionStringBuilder(localUsersConnectionString);
localUsersConnection.DataSource = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, localUsersConnection.DataSource));

// SQLite uses a separate context for Identity data.
builder.Services
    .AddDbContext<SqliteUserContext>(options =>
    {
        options.UseSqlite(localUsersConnection.ToString());
    });
builder.Services.AddScoped<UserContext>(services => services.GetRequiredService<SqliteUserContext>());

var localDatabaseConnectionString = builder.Configuration.GetConnectionString("LocalDatabase")
    ?? throw new InvalidOperationException("Connection string 'LocalDatabase' was not found.");
var localDatabaseConnection = new SqliteConnectionStringBuilder(localDatabaseConnectionString);
localDatabaseConnection.DataSource = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, localDatabaseConnection.DataSource));

builder.Services
    .AddDbContext<WebApp.Data.AppContext>(options =>
    {
        options.UseSqlite(localDatabaseConnection.ToString());
    });

builder.Services
    .AddIdentity<Users, IdentityRole>(
        options =>
        {
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredUniqueChars = 8;
            options.Password.RequireUppercase = false;
            options.Password.RequireLowercase = false;

            options.User.RequireUniqueEmail = true;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.SignIn.RequireConfirmedAccount = false;
            options.SignIn.RequireConfirmedEmail = true;
            options.SignIn.RequireConfirmedPhoneNumber = false;
        })
    .AddEntityFrameworkStores<UserContext>()
    .AddDefaultTokenProviders();
builder.Services.AddTransient<IAccountEmailSender, SmtpAccountEmailSender>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IPainelVendedoresService, PainelVendedoresService>();
builder.Services.AddScoped<ProjecaoApiService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IVendaApiService, VendaApiService>();
builder.Services.AddScoped<VendedorApiService>();

var app = builder.Build();

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    ForwardLimit = 1
});

using (var scope = app.Services.CreateScope())
{
    var userContext = scope.ServiceProvider.GetRequiredService<UserContext>();
    if (userContext is SqliteUserContext sqliteUserContext)
    {
        SqliteUserMigrationBootstrapper.Apply(sqliteUserContext);
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");    
    app.UseHsts();
}
app.UseHttpsRedirection();

var arquivosPath = Path.Combine(builder.Environment.ContentRootPath, "arquivos");
if (!Directory.Exists(arquivosPath))
{
    Directory.CreateDirectory(arquivosPath);
}

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(arquivosPath),
    RequestPath = "/static"
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}").WithStaticAssets();
app.MapRazorPages();
app.Run();