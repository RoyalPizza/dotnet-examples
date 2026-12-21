# MEC (WPF) — Working Notes

Notes gathered from a full read of every file under `WPF/`, a build, and the runtime artifacts in
`MEC/bin/Debug/net9.0-windows` (settings, db, logs). Purpose: understand **what was intended** before
doing a code review.

---

## 1. What this application is

**MEC = Manual Encoding Console**, a station in an airport **Baggage Handling System (BHS)**.
Bags end up at a MEC when the automatic tag reader (ATR) could not read the bag tag. An operator
stands at the station, figures out where the bag should go, and dispatches it. The PLC then moves the bag
to its sort destination and brings the next one.

Domain vocabulary used throughout the code:

| Term | Meaning in this app |
|---|---|
| **Pseudo** | Tracking ID the PLC assigns to the bag physically at the station. Read from the PLC. `""` or `"0"` means *no bag*. |
| **IATA** | The 10-digit IATA bag tag license plate. Typed in on the numberpad. `""` means the bag is dispatched without a tag (flight/carrier/pier/trouble). |
| **Destination** | Integer sort code the PLC understands (makeup / pier ID). `0` means *not chosen yet*. |
| **Dispatch** | Write destination (+ IATA) to the PLC and pulse the Dispatch tag. |
| **Trouble** | Bag that can't be sorted (no tag, destination unknown); goes to a trouble destination. |
| **Sorter** | The logic that maps IATA / flight / carrier / pier to a destination. Currently stubbed. |
| **Provider** | The PLC communication layer. Only a simulator exists today. |

Design principles, from `WPF/README.md`:
- Runs isolated (no internet), **nonstop for years**. Leaks, unbounded growth, and log spam matter more than usual.
- Large, bulky UI for low-resolution, not-very-touch-sensitive screens. Big buttons, big fonts.
- Must work with and without external servers.
- Kiosk-style app. The main window is currently a normal 1024x768 window, not fullscreen/borderless.

## 2. Repo context

- `dotnet-examples` is a **portfolio** repo: WPF (this), SERVICE, MVC (`FMS`), WEB API (`FMS-API`).
- MVC and WEB API share a *Flight / Carrier / Pier* domain (with an `IRepositoryEntity` base). WPF/MEC has its
  **own separate copy** of those entities (`MEC/Db`) with no shared library ("move configurable objects to shared library" is a v3 task).
- WPF was added in commit `5f1f16f` (squashed, single commit). Stack traces in old logs point to
  `C:\Git\kitchen-sink\MEC\...`, so it was developed elsewhere and copied in.
- `WPF/.gitignore` and `WPF/MEC/.gitignore` are byte-identical duplicates.
- `tasks.taskp` is the author's task tracker. Its `[ISSUES]` section is auto-scraped `TODO`/`FIXME`/`BUG` comments
  with **0-based** line numbers (`AppSettings.cs::2` is line 3). XAML TODOs are not scraped.

## 3. Build / run facts

- `net9.0-windows`, WPF, nullable + implicit usings on. Solution: `WPF/MEC.sln` (single project).
- Packages: `Microsoft.EntityFrameworkCore.Sqlite` 9.0.9, `Microsoft.Extensions.Logging` 9.0.9,
  `Serilog.Extensions.Logging.File` 3.0.0 (only used for its transitive `AddSerilog`), `Serilog.Sinks.File` 7.0.0.
- Builds clean with installed SDK 10.0.400. **15 distinct warnings**: CS8618 x5 (`_services`, `_selectedCarrier/Flight/Pier`, `_fileData`),
  CS8602 x3 (`_cts.Token` in SimulatorProvider), CS8603 x1, CS0168 x1 (SorterService debug leftover), CS0618 x5 (`[Obsolete] DispatchMode` used anyway).
- Runtime files are created **relative to the current working directory** (not the exe dir, not ProgramData):
  `appsettings.json`, `mec.db`, `logs/logYYYYMMDD.txt`. Moving to ProgramData is a v4 task.
- Theme: .NET 9 **Fluent** theme is ON (`App.xaml`). Comment it out to use classic WPF styling. Author notes Fluent
  breaks ListView/GridView and some styling.

## 4. Scope: what is v1 vs deliberately deferred

`tasks.taskp` defines the roadmap. **The current code is v1.** Items listed for v2+ are *known and intentionally
not done*. A review should not report them as defects, though it can note where v1 code makes them harder.

**Deferred to v2:** CanDispatch system · PLC enable/disable getting out of sync · sorter interface layer (`ISorter`) ·
numberpad quick-dispatch for non-IATA · user login (`AppState.User` is `[Obsolete]` placeholder) · comm-failure lockout ·
custom error popup (MessageBox used for now) · list filtering in popups · fat scrollbars · log-spam prevention ·
handling unexpected pseudo change · more logging · dispatch animation · better history formatting · color-coded logs.

**Deferred to v3:** mocked flight schedule (all `SorterService.Get*Destination` stubs depend on it) · shared library ·
remote config syncer · real sorter logic · **libplctag provider** · "place bag on belt" delays.

**Deferred to v4:** logs/db to ProgramData · installer · run as app user.

**Intentional stubs in v1:**
- `SorterService.GetSortDestination/GetFlightDestination/GetCarrierDestination/GetTroubleDestination` return `1` (Pier A).
  `GetPierDestination` returns `pier.Code`.
- `SorterService.IsValidIATA` checks length == 10 only. By design it does not validate against the DB.
- `SimulatorProvider` tag reads/writes are `Task.Delay(100)`. `CanDispatch` value is a hardcoded `true`.
- `ProviderSettings.Route`, `Name`, `PollRate`, `HBRate` exist for the future real provider.
- `[Obsolete("not implemented yet")]` is used as a "WIP" marker, not a deprecation. Note that `DispatchMode` IS used.

## 5. Architecture map

```
MEC/
  App.xaml(.cs)          OnStartup: AppHost.shared.Startup() -> new MainView().Show(); OnExit: AppHost.shared.Shutdown()
  MainView.xaml(.cs)     Window. ContentControl swaps Disabled/Enabled view; StatusBar = station name + clock
  MainViewModel.cs       Listens to AppState.Enabled; clock DispatcherTimer (5s)
  Core/
    AppHost.cs           Static singleton "mock host": logger factory + service locator + IService start/stop
    AppState.cs          Singleton shared mutable state (INPC): Enabled, Pseudo, IATA, Destination, DispatchMode, DispatchHistories
    IService.cs          Start() / StopAsync() for background services
    RelayCommand.cs, AsyncRelayCommand.cs   Hand-rolled ICommand (no CommunityToolkit)
    DispatchHistory.cs, DispatchMode.cs     History row (ToString is the UI) + mode enum (IATA/Flight/Carrier/Pier)
    LogParser.cs, LogItem.cs, LogFilename.cs  Reads Serilog files back for the in-app Logs viewer
  Db/                    EF Core DbContext + Flight/Carrier/Pier entities + HasData seed (200 random flights)
  Provider/              IProvider (Enable/Disable/Dispatch), ProviderFailedException, SimulatorProvider (also IService)
  Settings/              AppSettings{General, Provider}, ISetting.IsValid, SettingsLoader (JSON load-or-create)
  Sorters/SorterService  IService: EnsureCreated, caches flights/carriers/piers from DB every 15 min; destination stubs
  Views/                 UserControls (Disabled, Enabled, Dispatch, History, Numberpad) + modal Windows (Flight, Carrier, Pier, Trouble, Logs)
```

### AppHost (service locator), a deliberate choice
- README explains it: Generic Host / real DI is intentionally **not** used with WPF. A lightweight service locator
  is the chosen compromise. Views create their ViewModels in XAML (`<X.DataContext><vm/></X.DataContext>`) with
  parameterless ctors, and VMs pull services from `AppHost.shared`. **Do not flag the service locator itself as a
  defect.** That is the stated design.
- `AppHost.shared` is created on first access (static readonly field). The ctor builds Serilog
  (`logs/log.txt`, daily rolling, `shared: true`), then registers in this order:
  `AppSettings`, `AppState`, `AppDbContext("Data Source=mec.db")`, `SimulatorProvider`, `SorterService`.
- `GetService<T>()` **iterates all values and returns the first `obj is T`**. The dictionary key type does not matter.
  This is how `GetService<IProvider>()` resolves to `SimulatorProvider` even though it is registered under the concrete type.
- `Startup()` calls `Start()` on every `IService` in registration order: SimulatorProvider, then SorterService.
- `Shutdown()` calls `StopAsync()` on each (not awaited), then `Dispose()`: the logger factory first, then IDisposable services.
- Design-time: the XAML designer instantiates VMs, which touches `AppHost`. `SettingsLoader` has a `#if DEBUG` design-mode guard so
  the designer does not write `appsettings.json` into the solution dir. It is an acknowledged TODO.

### UI composition

```
MainView (Window, DataContext=MainViewModel)
 ├─ CurrentView: DisabledView            [Enable] button -> IProvider.EnableStationAsync
 │            or EnabledView (recreated on each enable)
 │   ├─ Left column
 │   │   ├─ DispatchView    message + big pseudo label + [DISPATCH]
 │   │   ├─ [Logs] [Trouble]
 │   │   └─ HistoryView     ListBox bound to AppState.DispatchHistories (newest first, ToString w/ tabs)
 │   └─ Right column
 │       ├─ [Disable]
 │       ├─ [Flight] [Carrier] [Pier]   -> modal list dialogs
 │       └─ NumberpadView   read-only display + 0-9 + Del (4x3 grid, one empty cell)
 └─ StatusBar: StationName (from settings) | clock (MM/dd/yyyy HH:mm)
```

Each UserControl has its own ViewModel instance. They do not talk to each other directly. **All coordination goes
through the `AppState` singleton's `PropertyChanged`.**

## 6. Intended operator workflow (the core use case)

Per README "PLC Interface" plus the code:

1. App starts **Disabled** (`MainViewModel.Loaded` forces `AppState.Enabled = false`).
2. Operator presses **Enable**. The provider writes `MEC.Enabled=true`, sets `AppState.Enabled=true`, and MainView swaps to EnabledView.
3. PLC puts a bag at the station and sets **Pseudo**. The app polls it and sets `AppState.Pseudo`.
   - The `AppState.Pseudo` setter **silently resets `IATA=""` and `Destination=0`**, so a new bag always starts clean. (No change notifications are raised for those two.)
   - Numberpad clears and enables. DispatchView shows "Bag at station. Please choose a destination."
4. Operator chooses a destination in **one** of these ways:

   | Method | Sets | DispatchMode | Destination source |
   |---|---|---|---|
   | Type 10 digits on numberpad | `IATA=digits` | `IATA` (set by NumberpadVM) | `GetSortDestination(iata)` (stub: 1) |
   | Flight dialog -> Confirm | `IATA=""` | `Flight` (set before dialog opens) | `GetFlightDestination` (stub: 1) |
   | Carrier dialog -> Confirm | `IATA=""` | `Carrier` (set before dialog opens) | `GetCarrierDestination` (stub: 1) |
   | Pier dialog -> Confirm | `IATA=""` | `Pier` (set before dialog opens) | `pier.Code` (1..6) |
   | Trouble dialog -> Confirm | `IATA=""` | *(not set; no enum value)* | `GetTroubleDestination` (stub: 1) |

   Numberpad at 10 digits locks further digit entry (`EditEnabled=false`). **Del** is always available to correct it.
5. `Destination != 0` enables **DISPATCH**. The message becomes "Bag ready to dispatch to {pier name}". The name comes from
   `SorterService.GetDestinationName`, which looks destinations up **as pier codes**.
6. **DISPATCH** calls `IProvider.DispatchAsync(pseudo, iata, destination)`, then inserts a `DispatchHistory` at index 0.
   `DispatchAsync` takes explicit args (not AppState) *on purpose*, so it is clear the values must be set first.
7. PLC clears the pseudo and brings the next bag. (Simulator: clear after ~200 ms, new pseudo after 3 s.)
8. **Disable** calls `DisableStationAsync`. The provider writes `MEC.Enabled=false`, sets `AppState.Enabled=false`, and the view swaps to DisabledView.

Error handling intent: provider methods wrap comm failures in `ProviderFailedException` (documented on `IProvider`).
VMs catch **only** that type and show a `MessageBox` (a custom popup is v2).

## 7. PLC tag contract vs simulator

| Tag | Dir | Intended behavior (README) | SimulatorProvider today |
|---|---|---|---|
| `MEC.HB` | W | App toggles every 3 s (`HBRate`) | `SendHeartbeatAsync` exists, hardcoded 3 s. See §10 (it never fires). |
| `MEC.Enabled` | W | Written on enable/disable | Simulated write, then sets `AppState.Enabled` |
| `MEC.Pseudo` | R | Polled every x ms (`PollRate`); a change **always** forces the app to update | Loop polls roughly every 200 ms (hardcoded 100 ms delay + 100 ms read). Random 6-digit value. |
| `MEC.CanDispatch` | R | PLC says bag is in position to dispatch | Not read. Getter returns constant `true`. **v2.** |
| `MEC.IATA` | W | Written on dispatch if scanned | Not written |
| `MEC.Destination` | W | Written on dispatch | Not written |
| `MEC.Dispatch` | W | App sets; PLC sets low when done | Simulated write of `true` |

The simulator is explicitly modeled on **libplctag** semantics: async calls that signal failure by throwing,
plus a separate synchronous `GetValue<T>` after a `ReadAsync`.

Simulator loop (`Task.Run`, thread pool): connect (500 ms, once) → [heartbeat?] → read pseudo → delay 100 ms → repeat.
Timers: `_nextSimulatedPseudo` (set +3 s on Enable and on Dispatch), `_nextClearedPseudo` (+200 ms on Dispatch).
`Disonnect()` is unused. There is no reconnect/failure path (comm-failure handling is v2).

## 8. Threading model (important for review)

- **UI thread:** all VM code, dialogs, `Enable`/`Disable`/`Dispatch` provider calls. Their `await Task.Delay` continuations resume on the UI thread.
- **Thread pool:** the `SimulatorProvider.Execute` loop. **`AppState.Pseudo` is assigned from this background thread**, so `PropertyChanged`
  and the handlers in `DispatchViewModel` and `NumberpadViewModel` run off the UI thread. WPF's binding engine marshals scalar INPC updates, which is why it "works".
- **SorterService:** `Start()` calls `_ = ExecuteAsync(...)` directly from the UI thread (no `Task.Run`), so its EF awaits resume on the
  **UI thread**. The `lock` objects in SorterService therefore protect nothing in practice.
- `AppDbContext` is one long-lived singleton instance (not thread-safe; tracking enabled). Only SorterService uses it.

## 9. Data, settings, logs

**DB** (`mec.db`, created by `EnsureCreatedAsync`, **no migrations**):
- `Carriers(Id, Name≤100, Code≤3 unique)`: seeded DL, UA, AA, WN, AS, B6.
- `Piers(Id, Name≤100, Code int unique)`: seeded Pier A..F with codes 1..6. **Pier.Code is the sort destination.**
- `Flights(Id, FlightNumber≤12, CarrierKey→Carriers restrict, AirportCode≤3, PierKey→Piers restrict, DepartTime)`:
  200 rows from `Random(42)`, `DepartTime = DateTime.Today + 0..19h`. Because it goes through `EnsureCreated`, "today" is frozen at DB creation.
- FKs are shadow relationships (`HasOne<Carrier>().WithMany()`); there are no navigation properties.
- `Carrier.Code` doc comment says "IATA code (ex. 006)", which is the *numeric* airline prefix inside a bag tag. The seed uses 2-letter designators.
  This matters later: a 10-digit tag's digits 2–4 are the numeric carrier code, so a real IATA→carrier sorter would need the numeric code.

**SorterService cache:** on start, `EnsureCreated`, then every 15 min reload Flights → Carriers (keyed by Code) → Piers (keyed by Code),
with a 300 ms artificial delay after each. Dialogs read the cache via `GetFlights()` (live list reference), `GetCarriers()`, and `GetPiers()` (copies).

**Settings** (`appsettings.json`, System.Text.Json, case-insensitive, indented, created with defaults if missing):
`GeneralSettings.StationName` (default `MEC-01`, shown in status bar) and `ProviderSettings` (name, route, rates, 7 tag names).
`ISetting.IsValid()` is implemented but **never called**.

**Logs:** Serilog file sink, default template `yyyy-MM-dd HH:mm:ss.fff zzz [LVL] message` + exception lines.
The Logs dialog lists `logs/log*.txt` and parses the date from the name (`log20251015.txt`). It shows parsed rows in a ListBox.
A hidden TextBox with the raw text also exists; the author has not decided which to keep (TODO in XAML).

## 10. Divergences from intent noticed while reading (input for the upcoming review, not the review itself)

Verified by reading the code, the build output, or the existing log files. File:line references are to current `main`.

**Behavioral bugs vs stated intent**
- Heartbeat never sends: `if (_nextHeatBeat > DateTime.UtcNow)` is inverted (`SimulatorProvider.cs:124`). `HBRate`/`PollRate` settings are ignored.
- Every shutdown logs a false `[ERR] Failed to read pseudo`, because `TaskCanceledException` is caught as a failure (`SimulatorProvider.cs:193`). This is confirmed in `log20251007.txt`.
- DISPATCH can be enabled **with no bag**: Flight/Carrier/Pier/Trouble dialogs work with no pseudo, and `DispatchEnabled = Destination != 0` (`DispatchViewModel.cs:79`).
  `DispatchAsync` then throws `ArgumentNullException` *before* its try (`SimulatorProvider.cs:66`). That is not a `ProviderFailedException`, so it escapes
  `async void` `AsyncRelayCommand.Execute` and there is no `DispatcherUnhandledException` handler, so the **app crashes**.
- Pier dialog Confirm with nothing selected → `GetPierDestination(null)` → NullReferenceException → crash (`PierViewModel.cs:62`).
- Numberpad Del after a full 10-digit IATA does **not** clear `AppState.IATA`/`Destination`, so the bag is still dispatchable to the old destination (`NumberpadViewModel.cs:70-74, 97-101`).
- `DispatchMode` is set **before** Flight/Carrier/Pier dialogs open, even if the operator cancels. Trouble never sets a mode. History can record the wrong dispatch type (`EnabledViewModel.cs:58,65,72`).
- After dispatch there is a ~200–400 ms window where DISPATCH is still enabled for the same pseudo, so a double press can cause a double dispatch and duplicate history.
- On re-enable, the new `DispatchViewModel`/`NumberpadViewModel` don't read current `AppState`. They stay blank/locked until the next property change (`DispatchViewModel.cs:61-69`).
- `MainViewModel.Loaded` sets `AppState.Enabled=false` but does not write the PLC `Enabled` tag (relates to the v2 "out of sync" task).
- `LogItem.FriendlyTimestamp` uses format `"0:HH:mm:s"` and renders like `0:10:43:5` (intent: `HH:mm:ss`) (`LogItem.cs:9`).
- Opening the Logs viewer **writes a WRN into today's log per unparseable line** (every exception stack-trace line). That is self-inflicted log growth, confirmed in `log20251007.txt` (`LogParser.cs:78`).
- Log files aren't sorted, so the dialog opens the **oldest** day, not today (`LogsViewModel.cs:54`). Lines split on `\n` keep a trailing `\r`.
- `AppHost` ctor failure calls `Application.Current.Shutdown()` but continues. `_services` stays null, so the next `GetService` throws NRE (`AppHost.cs:38-42`).
- `SorterService.ExecuteAsync` is fire-and-forget. If `EnsureCreated` or a load throws, it silently stops: dialogs are empty and nothing is logged (`SorterService.cs:41`).
- The singleton tracking `DbContext` means the 15-min refresh won't pick up *changes* to existing rows (EF identity resolution returns the already-tracked instances). That undermines future remote sync.
- Seed uses `random.Next(1, carriers.Last().Id)` (exclusive upper bound), so JetBlue and Pier F are never assigned to a flight (`AppDbContext.cs:86-87`).

**Long-running / kiosk concerns** (the app is meant to run for years)
- `HistoryViewModel` subscribes to the singleton `DispatchHistories.CollectionChanged` and never unsubscribes. One instance leaks per enable cycle, and the handler is redundant anyway.
- `DispatchHistories` grows without bound. `MainView.Unloaded` never fires (acknowledged TODO), and the clock timer is never stopped.
- `Shutdown()` doesn't await `StopAsync` and disposes the logger factory before the services. `SorterService._cts` is never disposed.

**Consistency / hygiene** (low severity)
- Copy-paste logger types: Carrier/Flight/Pier VMs use `ILogger<TroubleViewModel>`; EnabledVM uses `ILogger<DisabledViewModel>`. Most injected loggers are unused.
- `SorterService.LoadFlights` has a leftover debug try/empty-catch that queries twice.
- The `DispatchAsync` message "must be greater than 1" contradicts the `<= 0` check. The "cannot be null or empty" message contradicts the fact that empty is allowed.
- `AppState._user` is a `public` field. `[Obsolete]` on an in-use `DispatchMode` generates 5 warnings.
- Typos: `_provder`, `Disonnect`, `_nextHeatBeat`, `PseudoTagname`. The `DispatchView.xaml.cs` summary still says `StatusView.xaml`.
- Nullable warnings on `SelectedX` / `_fileData` / `_cts`.
