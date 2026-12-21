# Dotnet Examples

> **Discontinued.** This repository is archived and no longer maintained. It will be deleted eventually.

Portfolio of .NET applications showcasing key tech stacks and patterns.

The apps share one made-up domain: a baggage handling system (BHS) at an airport, with flights, carriers (airlines) and piers (sort destinations). Each one is small and runs on its own, with no external database or setup. The apps that store data use a local SQLite file that is created and seeded with sample data on first run.

| Project | Folder | What it is |
| --- | --- | --- |
| WPF | [WPF/](WPF/) | MEC, a kiosk-style desktop app for manually encoding and dispatching bags |
| Service | [SERVICE/](SERVICE/) | WFS, a background worker that polls a weather API |
| ASP.NET MVC | [MVC/](MVC/) | FMS, a server-rendered website for flight, carrier and pier data |
| ASP.NET Web API | [WEB API/](WEB%20API/) | FMS-API, a REST API for flight, carrier and pier data |

## Requirements
- .NET 9 SDK
- Windows for the WPF app. The others should run anywhere .NET 9 does.

Run the commands below from the repository root.

## WPF: Manual Encoding Console (MEC)
A mock of an industrial operator station. A bag arrives at the station, the operator picks a destination by flight, carrier or pier number, and dispatches it. A built-in simulator stands in for the PLC, so the app runs without any hardware.

![MEC dispatch screen](docs/screenshots/wpf-mec.png)

What it shows:
- MVVM with view models, relay commands and async commands.
- A small custom app host (service locator) instead of the generic host.
- Large touch-friendly UI with an on-screen numberpad, using the .NET 9 Fluent theme.
- Flight, carrier, pier, dispatch history, log and trouble screens.
- SQLite with EF Core, Serilog file logging, and JSON settings created on first run.

Tech: WPF, .NET 9, EF Core, SQLite, Serilog.

```
dotnet run --project WPF/MEC
```

Click Enable to start the simulator. After a few seconds a bag arrives. See [WPF/README.md](WPF/README.md) for the architecture and the PLC tag design.

## Service: Weather Fetch Service (WFS)
A worker service that fetches a forecast from [Open-Meteo](https://open-meteo.com/) every 30 seconds and logs the result. The location and query are hardcoded; the point is the hosted background worker, not a full Open-Meteo client.

What it shows:
- `BackgroundService` with cancellation and a polling loop.
- `IHttpClientFactory` and JSON deserialization with `System.Text.Json`.
- Serilog logging to the console and a rolling log file.

Tech: .NET 9 Worker Service, Serilog.

```
dotnet run --project SERVICE/WFS
```

Sample output:

```
[23:43:28 INF] ForcastWorker started at 12/20/2026 23:43:28 -05:00
[23:43:28 INF] HttpClient BaseAddress: https://api.open-meteo.com/v1/
[23:43:28 INF] Application started. Press Ctrl+C to shut down.
[23:43:29 INF] Received HTTP response headers after 317.9881ms - 200
[23:43:29 INF] ForcastWorker fetched api data 12/20/2026 23:43:29 -05:00
```

Press Ctrl+C to stop. It runs as a console app; it is not set up to install as a Windows service.

## ASP.NET MVC: Flight Management System (FMS)
A fully server-rendered website. No client-side code beyond what ASP.NET includes by default (form validation).

![FMS carrier page](docs/screenshots/mvc-fms.png)

What it shows:
- Controllers, view models and Razor views with Bootstrap.
- A layered design: controllers call services, services call repositories, repositories use EF Core.
- Dependency injection, SQLite with EF Core and seed data, Serilog logging.

Carriers and piers can be listed, created and deleted. Flights are list only for now; editing is planned.

Tech: ASP.NET Core MVC, .NET 9, EF Core, SQLite, Serilog.

```
dotnet run --project MVC/FMS
```

The site opens at http://localhost:5167.

## ASP.NET Web API: Flight Management System API (FMS-API)
A REST API over the same flight, carrier and pier data, with GET, POST, PUT and DELETE for each. API docs and a test client are served by [Scalar](https://scalar.com/).

![FMS-API Scalar page](docs/screenshots/web-api-scalar.png)

What it shows:
- API controllers with standard REST routes (`/api/Flight`, `/api/Carrier`, `/api/Pier`).
- OpenAPI document generation with Scalar as the UI.
- The same service and repository layers as the MVC app.

Tech: ASP.NET Core Web API, .NET 9, OpenAPI, Scalar, EF Core, SQLite, Serilog.

```
dotnet run --project "WEB API/FMS-API"
```

Open http://localhost:5126/scalar to browse and try the API. Scalar is only enabled in the Development environment, which is the default for `dotnet run`.

## Data and logs
In Debug builds, the MVC app and Web API write their SQLite database and logs next to the built app (under `bin/`), and the service writes its logs there. Their Release builds use `C:\ProgramData\RoyalPizza\<product>` instead. The WPF app writes `mec.db`, `appsettings.json` and `logs/` to its working directory.

## Planned
- MAUI: mobile app for cross-platform flight data viewing
- Unit tests for core logic using xUnit or MSTest
- GitHub Actions: CI pipeline for automated builds
- Authentication and security (JWT and Microsoft Identity)
- Localization
- Packaging (NuGet or GitHub)

*Under consideration*
- TCP (an app with TCP server/client comms, byte parsing, etc.)
- Azure (live deploy, Azure Functions, identity, etc.)
- WinForms (with .NET Framework as an example of legacy support)
- SQL Server (SQLite is easier to run, but full SQL Server allows me to showcase proper stored procedures, indexing, etc.)
- ASP.NET Blazor WASM (web app for flight, carrier and pier CRUD with an ASP.NET backend)
- WinUI 3
