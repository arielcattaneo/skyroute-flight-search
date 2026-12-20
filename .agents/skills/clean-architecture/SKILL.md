---
name: clean-architecture
description: The backend's four layers, the dependency rule between them, and where each kind of code belongs. Use it before adding or moving backend code (an airline provider, a use case, an endpoint, a repository, a validation rule, a mock dataset), before adding a project reference or a NuGet package to a backend project, and when reviewing backend changes for layering mistakes.
---

# Clean architecture in the backend

The backend follows the **Dependency Rule** from Robert C. Martin's *Clean
Architecture*: source code dependencies point inwards, towards the domain. An
outer layer may know an inner one; an inner layer never knows an outer one.

This is a deliberately small version of it: four projects, plain classes, no
framework and no mediator. The conventional .NET layouts of the same idea
(Jason Taylor's and Steve Smith's Clean Architecture templates) are much larger;
this project takes their layer names and the dependency rule, and none of their
machinery. Every rule below is enforced, either by the compiler or by the
architecture tests in `backend/SkyRoute.Tests/Architecture/`.

## The layers

```
                    ┌──────────────────────┐
                    │     SkyRoute.Api     │  HTTP and composition root
                    └───┬──────────────┬───┘
                        │              │
                        ▼              ▼
┌────────────────────────┐        ┌─────────────────────────┐
│ SkyRoute.Infrastructure│───────►│  SkyRoute.Application   │  use cases and ports
│ adapters behind ports  │        └────────────┬────────────┘
└────────────────────────┘                     │
                                               ▼
                                  ┌─────────────────────────┐
                                  │     SkyRoute.Domain     │  our concepts and rules
                                  └─────────────────────────┘
```

| Project | Holds | May depend on | Must never depend on |
|---|---|---|---|
| `SkyRoute.Domain` | Entities and value objects with their rules: `Airport`, `Route`, `FlightOffer`, `FlightSearchCriteria`, `OfferPrice`, `MoneyRounding`, `TravelDocument`, `Traveller`, `Booking`, `BookingReference` | The .NET base class library only | Any other project, any NuGet package, `Microsoft.Extensions.*`, ASP.NET Core |
| `SkyRoute.Application` | Use cases (`FlightSearchService`, `BookingService`) and the ports they need from the outside world (`IFlightProvider`, `IAirportCatalog`, `IBookingRepository`) | Domain; the `Microsoft.Extensions` abstractions for logging, options and DI registration | Infrastructure, Api, ASP.NET Core |
| `SkyRoute.Infrastructure` | Adapters that implement the ports: airline providers with their simulated data, the airport catalogue, the in-memory booking store | Application and Domain; the DI abstractions | Api, ASP.NET Core |
| `SkyRoute.Api` | Controllers, request and response contracts, request validation, OpenAPI, configuration, the composition root (`Program.cs`) | Everything | Nothing is forbidden, but controllers use only Application and Domain types |

Outside the four layers, two hosting projects:

| Project | Holds | May depend on | Must never depend on |
|---|---|---|---|
| `SkyRoute.ServiceDefaults` | OpenTelemetry (logs, metrics, traces, the OTLP exporter) and the health checks, from Aspire's service defaults template | ASP.NET Core, the OpenTelemetry packages | Any SkyRoute project: it stays generic, and only the Api references it |
| `SkyRoute.AppHost` | Optional local orchestration with Aspire: runs the Api by its project path, the frontend dev server and the dashboard | The Aspire hosting packages | Every SkyRoute project: it starts the Api as a process and references nothing |

The AppHost is **not in `SkyRoute.slnx`**: building an Aspire AppHost
downloads and prepares the Aspire CLI bundle, and `dotnet build` and
`dotnet test` from the root must stay as they are. Nothing may depend on it.

**Infrastructure is sealed.** Everything in it is `internal` except
`DependencyInjection.AddInfrastructure()`. The Api can compose it but cannot
call an adapter directly, so the only way to reach an airline is through a
port. Tests see the internals through `InternalsVisibleTo`.

## Where a piece of code goes

Ask these in order and stop at the first yes:

1. **Is it a rule about one of our own concepts?** How money is rounded,
   per-passenger versus total, domestic versus international, which document a
   route requires. → **Domain.**
2. **Does it coordinate several things to fulfil one request?** Fan-out to the
   providers, deadlines, merging, dropping departed flights. → **Application**,
   as a use case.
3. **Is it something the application needs from the outside world?** An
   airline, a data source, storage. → A **port** (interface) in Application,
   shaped by what the use case needs, and an **adapter** in Infrastructure.
   Mock and simulated data live in the adapter that serves it.
4. **Is it about HTTP?** Routes, status codes, contracts, problem details,
   OpenAPI, query parameter names. → **Api.**

Specific decisions, so nobody has to re-derive them:

- **Request validation is in the Api.** The shape (required, ranges, formats)
  is checked by data annotations on the contract; the meaning (both airports
  exist, the date is bookable) by `FlightSearchRequestValidator`, which uses the
  `IAirportCatalog` port and `TimeProvider`. `BookingRequestValidator` reuses
  it for the search part of a booking, with its keys under `search.`, and
  checks each document with the domain's `TravelDocument` against
  `Route.RequiredDocument`. The limits themselves (1 to 9
  passengers, 365 days ahead) are constants in the Domain's
  `FlightSearchCriteria`, which also guards its own invariants.
- **Configuration binding is in the Api** (`Program.cs`). An options class lives
  next to the code that reads it (`FlightSearchOptions` in Application).
- **Contract mapping is in the Api**, as explicit static `From` methods on the
  response records.
- **Outcomes reach HTTP without a result type.** A use case answers questions
  (`BookingService.FindOfferAsync` returns the offer or null) and the
  controller turns each answer into its status code. The use case and the
  domain still guard their rules with exceptions, which fire only when a
  caller skipped a check.
- **Tracing uses the base class library.** A use case that records spans
  takes them from `SkyRouteTelemetry.Source` (Application), an
  `ActivitySource`, which needs no package. The Api subscribes to it by name
  through `AddServiceDefaults(SkyRouteTelemetry.SourceName)`; whether anything
  listens, and where spans go, is the host's decision.
- **Logs never carry personal data.** Names, document numbers and email
  addresses stay out of every log entry, at every level. Log the booking
  reference, the offer and the flight instead.
- **`TimeProvider`** is the clock everywhere. It is part of the base class
  library, so every layer may take it; the Api registers `TimeProvider.System`
  and tests replace it. No code reads `DateTime.Now`, `DateTime.UtcNow`,
  `DateTime.Today`, `DateTimeOffset.Now` or `DateTimeOffset.UtcNow`.

## The provider seam

An airline is an adapter: **one internal class** in
`SkyRoute.Infrastructure/Providers/` that implements `IFlightProvider`, plus
**one line** in `AddInfrastructure()`. Nothing else changes: not the use case,
not the controller, not the contracts, not the frontend.

**The airline's pricing rule lives in its adapter.** A price is the airline's
business, and a real integration would receive it in the airline's response.
What the domain owns is how money behaves once there is a price: whole cents,
the midpoint rule, per-passenger versus total (`MoneyRounding`, `OfferPrice`).
Adapters must build prices with those types, so no adapter can produce a price
that breaks them.

Outside a provider's own class, no code compares a provider's name or type.
`ProviderSeamTests` checks the type half: only the registration depends on a
provider's class, so no adapter can reuse another airline's pricing. A name is
a string, which leaves nothing to check in the IL, so comparisons on names are
left to review.

## What is deliberately left out

| Not used | Why |
|---|---|
| A mediator (MediatR or similar) | One use case per endpoint. A direct call is easier to follow, debug and explain |
| CQRS | Reads and writes do not need different models here |
| AutoMapper | A few explicit `From` methods are visible and checked by the compiler |
| Generic repository, unit of work | Ports are shaped by what a use case needs, not by CRUD |
| `Result<T>` or similar | Validation errors travel through model state; exceptions mean programming errors |
| FluentValidation | Data annotations plus one validator class cover the rules |
| Specification pattern | There is no query language to abstract |
| One test project per layer | One test project with a folder per layer is enough |

Adding any of these needs a reason written in `docs/architecture.md`, not a
template's default.

## Checklists

**Adding an airline**

1. `internal sealed class XProvider : IFlightProvider` in
   `SkyRoute.Infrastructure/Providers/`, with its pricing rule as a public
   static method in the class.
2. `services.AddSingleton<IFlightProvider, XProvider>();` in
   `AddInfrastructure()`.
3. `XProviderTests : FlightProviderContractTests` in
   `SkyRoute.Tests/Infrastructure/Providers/`, plus exact-number tests of its
   pricing rule.

If a fourth step seems necessary, the design is wrong: stop and say so.

**Adding a use case** (for example, a booking)

1. Domain types and rules first, with their tests.
2. The use case class in Application, and any port it needs.
3. The adapter in Infrastructure, registered in `AddInfrastructure()`.
4. The endpoint in the Api: contract, controller action, validation.

**Adding storage**

A port in Application (`IBookingRepository`), an in-memory adapter in
Infrastructure. A database later is another adapter behind the same port.

**Adding a NuGet package**

Domain gets none. Application gets abstractions only. ASP.NET Core belongs in
the Api (and in ServiceDefaults, which only the Api references). OpenTelemetry
belongs in ServiceDefaults alone. Anything else is a decision for
`docs/architecture.md`.

## How it is enforced

The tests in `backend/SkyRoute.Tests/Architecture/` use
[ArchUnitNET](https://github.com/TNG/ArchUnitNET). It reads the compiled IL of
every type in the five backend assemblies, loaded once in
`SkyRouteArchitecture`. When a rule fails, the message names each type that
broke it and what that type used.

`DependencyRuleTests` fails when:

- Domain uses anything outside the base class library;
- Application uses anything but Domain, the base class library and the
  `Microsoft.Extensions` abstractions for logging, options and DI;
- Infrastructure uses the Api or ASP.NET Core;
- Domain or Application uses an outer layer;
- two areas of Domain (its namespaces, such as `Flights` and `Bookings`)
  depend on each other, directly or in a longer circle;
- Infrastructure exposes any public type other than its `DependencyInjection`
  class;
- an `IFlightProvider` implementation lives outside Infrastructure;
- Infrastructure uses OpenTelemetry or ServiceDefaults;
- ServiceDefaults uses any SkyRoute project.

`ProviderSeamTests` fails when:

- any type depends on an airline provider's class, other than that provider
  itself and the `DependencyInjection` class of Infrastructure;
- a provider is not an `internal sealed` class named `*Provider` in
  `SkyRoute.Infrastructure.Providers`.

`ClockAndMoneyRuleTests` fails when:

- any type reads the system clock (`DateTime.Now`, `UtcNow` or `Today`;
  `DateTimeOffset.Now` or `UtcNow`) instead of taking a `TimeProvider`;
- any type other than `Airport`, `Route` and `SimulatedTimetable` uses
  `double` or `float`, even as a local inside a method, or converts between
  `decimal` and floating point. Money is `decimal`; floating point is for
  coordinates, distances and flight times.

**Writing a new rule** (ArchUnitNET 0.13):

- **Write an allowed list as a prohibition.** `OnlyDependOn` ignores types
  from assemblies that are not loaded, such as packages and the base class
  library. So "only X" becomes `NotDependOnAny(Types(true).That()...)` over
  everything that is not X. `Types(true)` includes every type the code refers
  to; `Types()` has only the loaded ones.
- **Select by assembly or namespace, not by an outside base type.** Base types
  and interfaces from outside the loaded assemblies match nothing:
  `AreAssignableTo(typeof(ControllerBase))` is always empty.
- **A rule that selects nothing fails**, so it cannot pass by accident. A slice
  rule whose pattern matches nothing passes, so it needs a check of its own
  that the slices exist.
- **Code that leaves no trace in the IL is invisible.** A `const` read is
  inlined. The top-level statements of `Program.cs` compile to a method the
  library skips.
- **Run the tests in Debug**, which is what `dotnet test` does by default.
  Optimised builds can drop dependencies.
- **See a rule fail before trusting it.** Break it on purpose and check that
  the message names the offending type.

Run `dotnet test` after every backend change. If this skill and those tests
disagree, the tests are right: fix the skill in the same change.
