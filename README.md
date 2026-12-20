# SignSakay — Location-Aware Jeepney Signboard Verification

ASP.NET Core MVC (C#) · Entity Framework Core · ASP.NET Core Identity · SQLite.
A mobile web app for Manila commuters: pick where you are and where you're going, type the jeepney's signboard,
and get GREEN (board) or RED (don't), with the stops, fare and a map. Built with the Model–View–Controller pattern,
as described in the Functional Specification Document.
Group 8, BSCS 3-1N: Bolo, Canabal, Co, Valencia.

The app is built for a **phone browser**: commuters standing at the roadside.

---

## 1. Install once
1. Install the **.NET 8 SDK**: https://dotnet.microsoft.com/download/dotnet/8.0 (choose "SDK", Windows x64).
2. In VS Code, install the **C# Dev Kit** extension (optional, but it gives you colors and error hints).
3. Check that it worked by opening a terminal and typing `dotnet --version`. It should print `8.0.something`.

## 2. Run it
1. Unzip, then in VS Code use **File → Open Folder** and pick the `SignSakay` folder (the one with `SignSakay.csproj`).
2. **Terminal → New Terminal**, then type:
   ```
   dotnet run
   ```
   Or just double-click **run.bat**. The first run downloads the NuGet packages and creates `signsakay.db` with all 17 routes.
3. The terminal prints:
   ```
   On this computer:  http://localhost:5000
   On your phone:     http://192.168.x.x:5000   (same Wi-Fi)
   ```
4. To stop it, press **Ctrl + C** in the terminal.

## 3. Open it on your Android phone
- Connect the phone to the **same Wi-Fi** as the laptop, then open the "On your phone" address in Chrome.
- If Windows asks whether "dotnet" can use the network, click **Allow** (Private networks).
- On school Wi-Fi that blocks devices from reaching each other, turn on your **phone's hotspot**, connect the laptop to it, and run the app again.
- Chrome ⋮ → **Add to Home screen** makes it open like an app.

**GPS ("Use my location")** works on `http://localhost`, but Chrome only shares location with other addresses over **https**. For the demo on your phone, choose one:
- In Chrome on the phone, open `chrome://flags/#unsafely-treat-insecure-origin-as-secure`, type `http://192.168.x.x:5000` (your address), set it to **Enabled**, and relaunch Chrome. or
- Just use the stop list. When GPS isn't available, the app says so and shows the list (FSD fallback).

### Install it like an app (full screen, own icon)
SignSakay is built only for Android phones: one phone-wide column with a bottom tab bar (Home · Check · Routes · About). On a computer it shows as a phone in the middle of the screen.
- In Chrome on the phone, open the menu (⋮) → **Add to Home screen**.
- Over plain `http://` on Wi-Fi this adds a shortcut that opens in Chrome. To open it **full screen like a native app** (no address bar), Chrome needs an `https` address, for example a free tunnel (`ngrok http 5000`, then open the https link it prints on the phone) and choose **Install app**. The manifest (`wwwroot/manifest.webmanifest`), icons and service worker (`wwwroot/sw.js`) are already set up.

## 4. Admin sign-in
Open the **Admin** link at the bottom of any page, or go to `/Admin`.

| Email | Password |
|---|---|
| `admin@signsakay.local` | `SignSakay#2026` |

Change it after the first login (Admin → Admins → Change my password). Commuters never sign in.

To start over with fresh data, stop the app, delete `signsakay.db`, and run it again.

---

## How to use it
1. **Home**: what SignSakay does, the three answers, and the map of all routes. The loading screen shows once per visit (tap **Skip** to close it).
2. **Check** (one page):
   - Pick your **starting point** and **destination**, or tap "Use my location".
   - **Look for these signboards** lists the jeepneys that take you there. Faded boards are shown by other jeepneys too.
   - Type what the signboard says (or tap a board) and press **Check**: GREEN or RED, your trip (stops, landmarks, "Get off here", fare) and the map.
   - "Example signboards to try" has an example for every answer.
3. **Routes**: every route; tap one for its signboards, stops, map and the sources it was checked against.
4. **About**: how to use the app, fares, where the data comes from, the team.
5. **Admin** (sign-in): routes and their stops, signboard texts (FWD / BWD / BOTH), places (map position, GPS, landmarks) and admin accounts.

## The three answers
| Answer | Meaning |
|---|---|
| **GREEN** · Board this jeepney | Every jeepney here that could show this signboard takes you to your destination (if there are several, any of them works) |
| RED · Wrong side of the road | The jeepneys with this signboard are going the other way |
| RED · Doesn't reach your destination | The jeepney ends, turns off or skips your stop first. If only **some** jeepneys with this signboard go there, it is also RED, and the app shows which one does so you can read the whole signboard |

If nothing is recognised, or a word looks misspelled, it answers RED with **Did you mean** suggestions. A suggestion is never GREEN by itself: tapping it checks again.

## MVC in SignSakay

### How one request flows
```
Phone  GET /Check?from=20&to=17&text=PUNTA
  │
  ▼  Routing ({controller=Home}/{action=Index}/{id?}; areas for Admin)
CheckController.Index([FromQuery] CheckRequest request)        ← Controller: bind + validate, nothing else
  │   ModelState holds the validation result (data annotations + IValidatableObject)
  ▼
ICheckPageService.Build(request, ModelState.IsValid)           ← Model (service layer)
  ├─ ITripChecker.Guide / Check      business rules: signboard matching, the three answers, trip, fare
  ├─ IRouteNetwork.Current           route data, loaded from the database by EF Core
  └─ MapBuilder                      the map for this trip
  │   returns CheckViewModel                                    ← View model: exactly what the page shows
  ▼
Views/Check/Index.cshtml  (+ _Trip, _Map partials, _Layout)    ← View: Razor + tag helpers, no business logic
```

### Where each layer is
| Layer | Where | What is in it |
|---|---|---|
| **Model** – data | `Models/Entities.cs`, `Data/AppDbContext.cs` | EF Core entities: Stop, Landmark, JeepneyRoute, RouteStop, RouteSegment, SignboardAlias; keys, indexes and relations; ASP.NET Core Identity tables for admins |
| **Model** – input | `Models/Requests/CheckRequest.cs` | what the commuter sends; validation with `[Range]`, `[StringLength]` and `IValidatableObject` (destination ≠ starting point) |
| **Model** – view models | `Models/ViewModels/ViewModels.cs` | `CheckViewModel`, `HomeViewModel`, `RoutesIndexViewModel`, `RouteDetailsViewModel`, admin form models |
| **Model** – business logic | `Services/` | `Contracts.cs` (the interfaces), `CheckPageService`, `RouteCatalog`, `Signboards/TripChecker` (rules), `Signboards/SignboardMatcher` (finds signboard texts in what was typed), `Signboards/Network` (route network in memory), `FareEstimator`, `MapBuilder` |
| **View** | `Views/`, `Areas/Admin/Views/` | Razor views, `_Layout` (phone shell + bottom tabs), partial views `_Map` and `_Trip`, tag helpers (`asp-controller`, `asp-action`, `asp-for`, `asp-validation-for`) |
| **Controller** – commuters | `Controllers/` | `HomeController` (Home, About, errors), `CheckController` (Check, Locate → JSON), `RoutesController` (Index, Details), `AccountController` (admin sign-in) |
| **Controller** – admin | `Areas/Admin/Controllers/` | `[Area("Admin")]`, `[Authorize]`, `[AutoValidateAntiforgeryToken]`: Dashboard, Routes, Aliases (signboard texts), Stops, Accounts — full create / read / update / delete |

### MVC principles used
- **Separation of concerns:** controllers never touch the database or the rules for commuters; they bind, validate and pick a view. Views only display a view model.
- **Thin controllers, services for the work:** `CheckController.Index` is three lines; the work is in `CheckPageService` and `TripChecker`.
- **Dependency Injection with interfaces:** `IRouteNetwork`, `ITripChecker`, `IFareEstimator`, `ICheckPageService`, `IRouteCatalog` are registered in `Program.cs`; controllers receive them through their constructors. This is what makes the controllers testable with stand-ins (`Tests/MvcTests.cs`).
- **Model binding and validation:** `[FromQuery] CheckRequest`; errors go through `ModelState` and are shown with `Html.ValidationMessage` / `asp-validation-for`. Admin forms use the same pattern (data annotations + `ModelState.AddModelError`).
- **View models:** each page gets one strongly-typed model (`@model CheckViewModel`), never entities straight from the database.
- **Layouts and partial views:** one `_Layout` for every commuter page; `_Map` is reused on Home, Check, Routes and Route details; `_Trip` for each jeepney in a result.
- **Areas and authorization:** the admin part is its own area, protected by `[Authorize]` and ASP.NET Core Identity (cookie sign-in, lockout after 5 tries).
- **Post/Redirect/Get + anti-forgery:** every admin form posts, then redirects with a message in `TempData`; anti-forgery tokens on every form.
- **Conventional routing and friendly errors:** `/{controller}/{action}/{id?}`, `/Routes/Details/R12`, and `UseStatusCodePagesWithReExecute` for 404 pages.
- **Configuration:** fare rules, matching limits and the first admin come from `appsettings.json` through the Options pattern (`IOptions<FareOptions>`).

### Tests
`cd Tests` then `dotnet test` — 24 xUnit tests:
- `MvcTests.cs`: request validation (same place twice, signboard too long), `CheckController` returns the view with its model and skips the check when input is invalid, `Locate` rejects bad coordinates, `RoutesController` returns 404 for an unknown route — all with stand-in services.
- `MatchingTests.cs`: text clean-up, signboard matching, all three answers (including "only some go there"), suggestions, signboards to look for, landmark texts.

## Notes
- **Database:** SQLite (one file, nothing to install). To use SQL Server, add `Microsoft.EntityFrameworkCore.SqlServer` and change `UseSqlite` to `UseSqlServer` in `Program.cs`.
- **Coordinates:** map positions and approximate GPS coordinates are in `Data/corridor.json`; correct them in Admin → Stops.
- **Fonts:** Anton, Archivo and JetBrains Mono are bundled in `wwwroot/fonts` (SIL Open Font License), so the app works offline.
- **GPS on a phone:** Chrome only shares location over https. See section 3, or just pick the starting point from the list.

## The route data (validated, Dec 2026)
`Data/corridor.json`: **34 places and 31 routes** around LRT-1 (Monumento – Baclaran), Tondo (Divisoria, Pritil, Velasquez, Navotas), Sampaloc/España (UST, Morayta, Welcome Rotonda), Sta. Mesa (Legarda, Stop n Shop, V. Mapa, Bacood, Punta, San Juan), Malanday, Cubao, Pasig and the Port Area.
Each route lists its LTFRB code and what it was checked against (open a route on the **Routes** tab):
- the LTFRB route name and code (OpenStreetMap wiki list, LTFRB memorandum circulars, Manila LGU route lists);
- a stop list (Sakay.ph Route Explorer, Moovit, Rome2Rio);
- commuter guides, and the group's own field notes on where each jeepney loads (Divisoria, Stop n Shop, Pritil, SM City Hall, Tayuman, Recto) and the LRT-1 stations guide.

**Corrected routes:** MCU – Libertad now follows Taft (T3220); "North Harbor – Sta. Mesa", "Quiapo – Stop n Shop", "Recto – Stop n Shop" and "Divisoria – Recto" had no LTFRB route, so they were replaced by T3229 Divisoria – Sta. Mesa, T3175 Bacood – Quiapo and the Divisoria – Quiapo jeepney.

**Landmark texts** (for example LAWTON, CITY HALL, SM SAN LAZARO, PRITIL) count only until the jeepney reaches that place, so a jeepney that has passed City Hall is not matched by "CITY HALL".
