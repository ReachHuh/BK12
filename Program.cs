using _bk12;
using _bk12.Data;
using _bk12.Models;
using _bk12.Services;
using _bk12.Services.Payment;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.HttpOverrides;

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddDistributedMemoryCache();
    builder.Services.AddSession();

    builder.Services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options => options.SignIn.RequireConfirmedAccount = false)
        .AddDefaultUI()
        .AddUserStore<AdoIdentityUserStore>()
        .AddRoleStore<AdoIdentityRoleStore>()
        .AddDefaultTokenProviders();

    builder.Services.AddScoped<EmailService>();
    builder.Services.AddScoped<IEmailSender>(serviceProvider =>
        serviceProvider.GetRequiredService<EmailService>());
    builder.Services.AddScoped<RoleService>();
    builder.Services.AddScoped<OtpHelperService>();
    builder.Services.AddScoped<RoleSessionService>();
    builder.Services.AddScoped<Connection>();
    builder.Services.AddScoped<KHQRService>();
    builder.Services.AddHttpClient<BakongService>();
    builder.Services.AddScoped<PaymentVerificationService>();
    builder.Services.AddSingleton<PaymentVerificationQueue>();
    builder.Services.AddHostedService<PaymentVerificationBackgroundService>();
    builder.Services.AddMemoryCache();
    builder.Services.AddSingleton<KhqrRateLimiter>();

    builder.Services.ConfigureApplicationCookie(options =>
    {
        options.Cookie.Name = "BK12.Auth";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(15);
        options.SlidingExpiration = true;
        options.LoginPath = "/Identity/Account/Login";
        options.AccessDeniedPath = "/Identity/Account/AccessDenied";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        };
    });

    builder.Services.AddAuthentication()
        .AddGoogle(options =>
        {
            options.ClientId = builder.Configuration["Authentication:Google:ClientId"];
            options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];

            options.ClaimActions.MapJsonKey("urn:google:picture", "picture", "url");
        });

    builder.Services.AddControllersWithViews();
    var app = builder.Build();

    if (string.Equals(Environment.GetEnvironmentVariable("CLOUDFLARE_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase))
    {
        var forwardedHeaders = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedHost
        };
        forwardedHeaders.KnownIPNetworks.Clear();
        forwardedHeaders.KnownProxies.Clear();
        app.UseForwardedHeaders(forwardedHeaders);
    }

    using (var scope = app.Services.CreateScope())
    {
        var services = scope.ServiceProvider;
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        await RoleSeeder.RoleSeederAsync(roleManager);
    }
    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }
    app.UseStaticFiles();
    app.UseHttpsRedirection();
    app.UseRouting();
    app.UseAuthentication();
    app.UseSession();
    app.UseAuthorization();

    app.Use(async (context, next) =>
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            context.Response.Headers.Pragma = "no-cache";
            context.Response.Headers.Expires = "0";
        }

        await next();
    });

    app.MapStaticAssets();

    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
        .WithStaticAssets();

    app.MapRazorPages()
       .WithStaticAssets();

    app.MapControllers();
    await app.RunAsync();
}
catch (Exception ex)
{
    await WriteStartupFailureLogAsync(ex);
    throw;
}

static async Task WriteStartupFailureLogAsync(Exception exception)
{
    string? configuredPath = Environment.GetEnvironmentVariable("BK12_STARTUP_LOG_PATH");
    string logPath = Path.Combine(AppContext.BaseDirectory, "logs", "startup-errors.txt");

    try
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            logPath = Path.GetFullPath(configuredPath);
        }

        string? logDirectory = Path.GetDirectoryName(logPath);
        if (!string.IsNullOrEmpty(logDirectory))
        {
            Directory.CreateDirectory(logDirectory);
        }

        string entry = $"[{DateTimeOffset.UtcNow:O}] Application launch/runtime failure{Environment.NewLine}{exception}{Environment.NewLine}{new string('-', 80)}{Environment.NewLine}";
        await File.AppendAllTextAsync(logPath, entry);
    }
    catch (Exception logException)
    {
        Console.Error.WriteLine($"Could not write the application failure log to '{logPath}'.");
        Console.Error.WriteLine(logException);
        Console.Error.WriteLine(exception);
    }
}
