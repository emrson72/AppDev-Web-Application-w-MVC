using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using SignSakay.Controllers;
using SignSakay.Models.Requests;
using SignSakay.Models.ViewModels;
using SignSakay.Services;
using SignSakay.Services.Signboards;
using Xunit;

namespace SignSakay.Tests;

/// <summary>Tests for the MVC parts: the request model's validation and the controllers, using stand-in services.</summary>
public class MvcTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void CheckRequest_SamePlaceTwice_IsInvalid()
    {
        var errors = Validate(new CheckRequest { From = 3, To = 3 });
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CheckRequest.To)));
    }

    [Fact]
    public void CheckRequest_TooLongSignboard_IsInvalid()
    {
        var errors = Validate(new CheckRequest { From = 1, To = 2, Text = new string('A', 121) });
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CheckRequest.Text)));
    }

    [Fact]
    public void CheckRequest_NormalTrip_IsValid() =>
        Assert.Empty(Validate(new CheckRequest { From = 1, To = 2, Text = "PUNTA" }));

    private class FakePage : ICheckPageService
    {
        public bool? LastValid;
        public CheckViewModel Build(CheckRequest request, bool inputIsValid)
        {
            LastValid = inputIsValid;
            return new CheckViewModel { From = request.From, To = request.To, Text = request.Text, Map = new MapModel() };
        }
    }

    private class FakeChecker : ITripChecker
    {
        public CheckResult Check(int from, int to, string? text) => new();
        public List<GuideRoute> Guide(int from, int to) => new();
        public StopInfo? Nearest(double lat, double lng) =>
            new(7, "quiapo", "Quiapo", "Line", 0, 0, lat, lng, true, new());
    }

    [Fact]
    public void CheckController_Index_ReturnsViewWithModel()
    {
        var page = new FakePage();
        var result = new CheckController(page, new FakeChecker()).Index(new CheckRequest { From = 1, To = 2, Text = "PUNTA" });
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<CheckViewModel>(view.Model);
        Assert.Equal("PUNTA", model.Text);
        Assert.True(page.LastValid);
    }

    [Fact]
    public void CheckController_Index_PassesInvalidStateToService()
    {
        var page = new FakePage();
        var controller = new CheckController(page, new FakeChecker());
        controller.ModelState.AddModelError("Text", "too long");
        controller.Index(new CheckRequest { From = 1, To = 2, Text = "X" });
        Assert.False(page.LastValid);   // the signboard is not checked when the input is invalid
    }

    [Fact]
    public void CheckController_Locate_RejectsBadCoordinates() =>
        Assert.IsType<BadRequestResult>(new CheckController(new FakePage(), new FakeChecker()).Locate(new(200, 0)));

    private class FakeCatalog : IRouteCatalog
    {
        public RoutesIndexViewModel Index() => new() { Map = new MapModel() };
        public RouteDetailsViewModel? Details(string code) => null;
    }

    [Fact]
    public void RoutesController_UnknownRoute_Returns404() =>
        Assert.IsType<NotFoundResult>(new RoutesController(new FakeCatalog()).Details("R99"));
}
