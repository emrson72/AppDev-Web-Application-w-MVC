using Microsoft.AspNetCore.Mvc;
using SignSakay.Services;

namespace SignSakay.Controllers;

/// <summary>Public, read-only route pages: the list of jeepney routes and one route's details.</summary>
public class RoutesController : Controller
{
    private readonly IRouteCatalog _catalog;
    public RoutesController(IRouteCatalog catalog) => _catalog = catalog;

    // GET /Routes
    public IActionResult Index() => View(_catalog.Index());

    // GET /Routes/Details/R12
    public IActionResult Details(string id)
    {
        var model = _catalog.Details(id ?? "");
        return model == null ? NotFound() : View(model);
    }
}
