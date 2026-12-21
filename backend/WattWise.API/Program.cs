using System.Text;
using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using WattWise.API;
using WattWise.Application;
using WattWise.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Services.AddScoped<FluentValidationActionFilter>();
builder.Services.AddControllers(options => options.Filters.AddService<FluentValidationActionFilter>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddValidatorsFromAssemblyContaining<SimulationRequestValidator>();

var connectionString = builder.Configuration.GetConnectionString("WattWise")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? throw new InvalidOperationException("DATABASE_URL is required.");
if (connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase))
    connectionString = "postgresql://" + connectionString["postgres://".Length..];
if (connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
{
    var uri = new Uri(connectionString);
    var credentials = uri.UserInfo.Split(':', 2);
    var parsed = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort ? 5432 : uri.Port,
        Database = uri.AbsolutePath.Trim('/'),
        Username = Uri.UnescapeDataString(credentials[0]),
        Password = credentials.Length == 2 ? Uri.UnescapeDataString(credentials[1]) : string.Empty,
        SslMode = SslMode.Require,
        Timeout = 5
    };
    connectionString = parsed.ConnectionString;
}
builder.Services.AddDbContext<WattWiseDbContext>(options => options.UseNpgsql(connectionString,
    npgsql => npgsql.MigrationsAssembly(typeof(WattWiseDbContext).Assembly.FullName)));
builder.Services.AddIdentityCore<WattWiseUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddRoles<IdentityRole>().AddEntityFrameworkStores<WattWiseDbContext>().AddSignInManager();

var jwtSecret = builder.Configuration["JWT_SECRET_KEY"];
if (string.IsNullOrWhiteSpace(jwtSecret) || Encoding.UTF8.GetByteCount(jwtSecret) < 32)
    throw new InvalidOperationException("JWT_SECRET_KEY must contain at least 32 bytes.");
var mlServiceKey = builder.Configuration["ML_SERVICE_API_KEY"];
if (string.IsNullOrWhiteSpace(mlServiceKey) || Encoding.UTF8.GetByteCount(mlServiceKey) < 32)
    throw new InvalidOperationException("ML_SERVICE_API_KEY must contain at least 32 bytes.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = builder.Configuration["JWT_ISSUER"] ?? "wattwise-api",
        ValidateAudience = true, ValidAudience = builder.Configuration["JWT_AUDIENCE"] ?? "wattwise-web",
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30),
        RoleClaimType = ClaimTypes.Role
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            if (context.Principal?.Identity is not ClaimsIdentity identity ||
                identity.FindFirst(ClaimTypes.NameIdentifier) is not { } subject)
            {
                context.Fail("Missing account identity.");
                return;
            }
            var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<WattWiseUser>>();
            var user = await users.FindByIdAsync(subject.Value);
            if (user is null || await users.IsLockedOutAsync(user))
            {
                context.Fail("Account is unavailable.");
                return;
            }
            foreach (var role in identity.FindAll(ClaimTypes.Role).ToArray()) identity.RemoveClaim(role);
            identity.AddClaims((await users.GetRolesAsync(user)).Select(role => new Claim(ClaimTypes.Role, role)));
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddHttpClient("weather", client =>
{
    client.BaseAddress = new Uri("https://api.open-meteo.com");
    client.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddScoped<CampusWeather>();
builder.Services.AddScoped<CampusDemo>();
builder.Services.AddScoped<CampusEnergy>();
builder.Services.AddScoped<OperatingSchedules>();
builder.Services.AddHostedService<OperatingScheduleWorker>();
builder.Services.AddHttpClient("room-ml", client =>
{
    var address = builder.Configuration["ML_SERVICE_URL"] ?? "http://localhost:8100";
    if (!address.Contains("://", StringComparison.Ordinal))
        address = (builder.Configuration.GetValue<bool>("ML_SERVICE_URL_HTTPS") ? "https://" : "http://") + address;
    client.BaseAddress = new Uri(address);
    client.Timeout = TimeSpan.FromSeconds(90);
    client.DefaultRequestHeaders.Add("X-ML-Service-Key", mlServiceKey);
});
builder.Services.AddHttpClient<ISimulationService, PythonMlClient>(client =>
{
    var address = builder.Configuration["ML_SERVICE_URL"] ?? "http://localhost:8100";
    if (!address.Contains("://", StringComparison.Ordinal)) address = (builder.Configuration.GetValue<bool>("ML_SERVICE_URL_HTTPS") ? "https://" : "http://") + address;
    client.BaseAddress = new Uri(address);
    client.Timeout = TimeSpan.FromSeconds(90);
    client.DefaultRequestHeaders.Add("X-ML-Service-Key", mlServiceKey);
});
builder.Services.AddHttpClient<IMlOperations, PythonMlClient>(client =>
{
    var address = builder.Configuration["ML_SERVICE_URL"] ?? "http://localhost:8100";
    if (!address.Contains("://", StringComparison.Ordinal)) address = (builder.Configuration.GetValue<bool>("ML_SERVICE_URL_HTTPS") ? "https://" : "http://") + address;
    client.BaseAddress = new Uri(address);
    client.Timeout = TimeSpan.FromMinutes(5);
    client.DefaultRequestHeaders.Add("X-ML-Service-Key", mlServiceKey);
});
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins((builder.Configuration["CORS_ORIGINS"] ?? "http://localhost:3000").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    .AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<WattWiseExceptionHandler>();

var app = builder.Build();
app.UseExceptionHandler();
// TLS terminates at Vercel/Render ingress; service-to-service calls use the private network.
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.MapGet("/health", async (WattWiseDbContext db, CancellationToken ct) =>
{
    var ready = await db.Database.CanConnectAsync(ct);
    return ready ? Results.Ok(new { status = "ok", database = "postgresql" }) : Results.StatusCode(503);
});
app.MapControllers();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WattWiseDbContext>();
    await db.Database.MigrateAsync();
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var roleName in new[] { "administrator", "facility_manager", "viewer" })
        if (!await roles.RoleExistsAsync(roleName)) await roles.CreateAsync(new IdentityRole(roleName));
    var email = builder.Configuration["BOOTSTRAP_ADMIN_EMAIL"];
    var password = builder.Configuration["BOOTSTRAP_ADMIN_PASSWORD"];
    if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password))
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WattWiseUser>>();
        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new WattWiseUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = "WattWise Administrator" };
            var created = await users.CreateAsync(admin, password);
            if (!created.Succeeded) throw new InvalidOperationException("Bootstrap administrator creation failed: " + string.Join("; ", created.Errors.Select(x => x.Description)));
        }
        if (!await users.IsInRoleAsync(admin, "administrator")) await users.AddToRoleAsync(admin, "administrator");
    }
}
await app.RunAsync();

public partial class Program;
