// SignSakay - Location-Aware Jeepney Signboard Verification (ASP.NET Core MVC)
//
//   Models/        entities (Stops, Routes, RouteStops, SignboardAliases, Landmarks)
//   Services/      the Model layer's logic: signboard matching, the three answers, map, fares
//   Views/         Razor views (mobile-first)
//   Controllers/   commuter pages: Home, Check, Routes, About (no login)
//   Areas/Admin/   route data maintenance (administrators only, ASP.NET Core Identity)
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SignSakay.Data;
using SignSakay.Services;
using SignSakay.Services.Signboards;
using SignSakay.Services.Matching;

var builder = WebApplication.CreateBuilder(args);

// Listen on the Wi-Fi network too, so a phone on the same Wi-Fi can open the app.
builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? "http://0.0.0.0:5000");

builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default")));

// Administrators only. Commuters never log in.
builder.Services
    .AddIdentity<IdentityUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.ExpireTimeSpan = TimeSpan.FromHours(2);       // admin sessions expire
    o.SlidingExpiration = true;
    o.Cookie.HttpOnly = true;
});

builder.Services.Configure<MatchingOptions>(builder.Configuration.GetSection("Matching"));
builder.Services.Configure<FareOptions>(builder.Configuration.GetSection("Fare"));

// The route network and the per-stop signboard matchers live in memory (one copy for the whole app)
// and are rebuilt after every change to the route data.
// Dependency Injection: controllers ask for an interface, the container supplies the class.
builder.Services.AddSingleton<IRouteNetwork, NetworkIndex>();
builder.Services.AddScoped<IFareEstimator, FareEstimator>();
builder.Services.AddScoped<ITripChecker, TripChecker>();
builder.Services.AddScoped<ICheckPageService, CheckPageService>();
builder.Services.AddScoped<IRouteCatalog, RouteCatalog>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    await SeedData.RunAsync(scope.ServiceProvider);
    await scope.ServiceProvider.GetRequiredService<IRouteNetwork>().RefreshAsync(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}");

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute("admin", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

app.Lifetime.ApplicationStarted.Register(() =>
{
    var ip = LanAddress();
    Console.WriteLine();
    Console.WriteLine("  SignSakay is running.");
    Console.WriteLine("  On this computer:  http://localhost:5000");
    if (ip != null) Console.WriteLine($"  On your phone:     http://{ip}:5000   (same Wi-Fi)");
    Console.WriteLine("  Stop it with Ctrl + C");
    Console.WriteLine();
});

app.Run();

static string? LanAddress()
{
    try
    {
        using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        s.Connect("8.8.8.8", 80);        // nothing is sent; this only picks the Wi-Fi network card
        return (s.LocalEndPoint as IPEndPoint)?.Address.ToString();
    }
    catch { return null; }
}

public partial class Program { }
