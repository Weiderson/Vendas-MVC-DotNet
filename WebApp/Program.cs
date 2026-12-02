using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.FileProviders;
using RazorClassLibrary;
using WebApp.Data;
using WebApp.Models;
using WebApp.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();
builder.Services.AddHttpClient();
builder.Services.UrlRout("/About");

var localUsersConnectionString = builder.Configuration.GetConnectionString("LocalUsersDatabase")
    ?? throw new InvalidOperationException("Connection string 'LocalUsersDatabase' was not found.");
var localUsersConnection = new SqliteConnectionStringBuilder(localUsersConnectionString);
localUsersConnection.DataSource = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, localUsersConnection.DataSource));

// SQLite uses a separate context so the existing SQL Server Identity migrations remain isolated.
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
        // options.UseSqlServer(builder.Configuration.GetConnectionString("VendedorConnection"));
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
            options.SignIn.RequireConfirmedAccount = false;
            options.SignIn.RequireConfirmedEmail = true;
            options.SignIn.RequireConfirmedPhoneNumber = false;
        })
    .AddEntityFrameworkStores<UserContext>()
    .AddDefaultTokenProviders();
builder.Services.AddTransient<IAccountEmailSender, SmtpAccountEmailSender>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();

var app = builder.Build();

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