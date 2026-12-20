using Microsoft.AspNetCore.Mvc;
using SignSakay.Models.ViewModels;
using SignSakay.Services;

namespace SignSakay.Controllers;

public class HomeController : Controller
{
    private readonly IRouteNetwork _network;
    public HomeController(IRouteNetwork network) => _network = network;

    // GET /  — what SignSakay does, the three answers, and the map of all routes
    public IActionResult Index()
    {
        var net = _network.Current;
        return View(new HomeViewModel
        {
            Map = MapBuilder.Build(net, caption: "Every jeepney route in SignSakay. Open Routes to see one."),
            PlaceCount = net.ActiveStops.Count(),
            RouteCount = net.ActiveRoutes.Count(),
        });
    }

    // GET /Home/About  — how to use the app, where the route data comes from, and the team
    public IActionResult About() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();

    // Friendly pages for 404 and other status codes (UseStatusCodePagesWithReExecute)
    public IActionResult Status(int code)
    {
        ViewBag.Code = code;
        return View();
    }
}
