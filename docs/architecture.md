# Architecture decisions

One section per decision: what was decided, what else was considered, and what it
costs. Written as the code is built, not afterwards.

Each section should make sense on its own, without reading the code first.

---

## 1. Provider abstraction: how a new airline is onboarded

**Decision.** Every airline is an adapter behind one port, `IFlightProvider`
(`SkyRoute.Application/Providers/`): a display `Name` and
`SearchAsync(criteria, cancellationToken)`, which returns that airline's offers
already priced. Each airline is an internal class in
`SkyRoute.Infrastructure/Providers/`, with its fare model and pricing rule
inside. `AddInfrastructure()` registers each one with one line, and
`FlightSearchService` receives every registered `IFlightProvider` without
knowing any of them by name.

Onboarding an airline is therefore:

1. One class in `SkyRoute.Infrastructure/Providers/` that implements
   `IFlightProvider`, with its pricing rule inside.
2. One line in `AddInfrastructure()` (`SkyRoute.Infrastructure/DependencyInjection.cs`):
   `services.AddSingleton<IFlightProvider, NewAirlineProvider>();`
3. Its tests: a class deriving from `FlightProviderContractTests`, which runs the
   shared contract against it (flights for every route and cabin, local times,
   determinism, cancellation), plus exact-number tests for its pricing rule.

Nothing else changes: not the search service, the controller, the contracts or
the frontend. No code outside a provider's own class compares a provider's name
or type.

**Providers are treated as remote calls.** Both airlines are in-memory
simulations, but the seam is shaped for real ones. The search is async and
cancellable, and `FlightSearchService`:

- asks every provider in parallel (`Task.WhenAll`);
- gives each one its own deadline, `FlightSearch:ProviderTimeout` in
  `appsettings.json` (3 seconds). `Task.WaitAsync` enforces it even for a
  provider that ignores its cancellation token; the token is then cancelled, so
  a cooperative provider stops working;
- isolates failures: an exception or a timeout is logged and recorded for that
  provider, and the other providers' offers are still returned;
- reports `Succeeded`, `Failed` or `TimedOut` for each provider, with the number
  of offers it contributed;
- normalises the results: departures that have already left (a search for
  today) are dropped, using an injected `TimeProvider`;
- does not sort and does not touch prices.

If the caller cancels, for example because the HTTP request was aborted, the
cancellation propagates and is not counted against any provider.

**The simulated airlines share building blocks, not a base class.**
`SimulatedTimetable` generates an airline's daily flights for any route
(departure times, durations, flight numbers) from figures the airline passes
in, and knows no airline. Each provider still builds and prices its own offers.
A real HTTP-backed provider would implement the interface without using it.

**Alternatives considered.**

- *An abstract base provider with a template method.* Less repetition between
  the two simulations, but it would tie every provider to the simulation, and a
  real airline would not fit it.
- *A shared pricing service that knows each airline's rule.* That is the
  coupling the seam exists to avoid: every new airline would edit it.
- *Discovering providers by assembly scanning.* No registration line at all,
  but the list of airlines becomes implicit. One explicit line is easier to read
  and to review.
- *Sequential calls, or no timeout.* Simpler, but one slow airline would make
  every search slow.

**Cost.**

- The two simulated providers repeat a few lines of offer-building code, so
  that each one reads on its own.
- A provider that ignores its token keeps running after it times out; its
  answer is discarded.
- The timeout is the same for every provider. A per-provider value would be an
  addition to `FlightSearchOptions`.

---

## 2. Where pricing lives, and how money is rounded

**Decision.** Each provider owns its pricing rule, as a pure static method in
its own class: `GlobalAirProvider.PricePerPassenger(baseFare)` and
`BudgetWingsProvider.PricePerPassenger(baseFare)`. Nothing else in the system
computes a price. The providers are infrastructure adapters, so the rules live
in that layer; section 9 explains why.

Money is `decimal` everywhere. Rounding happens in one place,
`MoneyRounding.ToCents` (`SkyRoute.Domain/Pricing/`): two decimals, with half a
cent rounded **away from zero** (0.125 becomes 0.13). That is the commercial
convention. .NET's default, banker's rounding, would turn 0.125 into 0.12, which
is a surprise on a price. Every rounding of a currency amount goes through that
method, including the simulated base fares.

The pricing rules:

| Provider | Rule |
|---|---|
| GlobalAir | base fare plus 15% fuel surcharge, final price rounded to 2 decimals |
| BudgetWings | base fare minus 10% promotional discount, applied to the base fare only, with a floor of USD 29.99 |

Where the rules leave room for interpretation, this is how they are read:

- **The USD 29.99 floor is per passenger.** It is a property of the fare, so it
  applies when the per-passenger price is computed, before the passenger count
  is involved. A floor on the booking total would let a group of four pay
  USD 7.50 each.
- **BudgetWings rounds too**, to 2 decimals with the same midpoint rule. A 10%
  discount on a fare with cents gives three decimals (99.99 × 0.9 = 89.991),
  which cannot be charged. The order is discount, then round, then floor.
  Rounding before or after the floor gives the same result, because 29.99
  already has two decimals; the order is fixed and tested anyway.
- **"Applied to the base fare only"** holds by construction: the base fare is
  the only money that goes into the rule. The simulated fares have no taxes or
  fees. If they were added, they would come after the discount, and the floor
  would apply to the final price.
- **Cabin class changes the price**, through each airline's base fare. The
  multipliers are invented (section 10).

Exact cases, each pinned by a test:

| Provider | Base fare | Before rounding | Price |
|---|---|---|---|
| GlobalAir | 100.00 | 115.00 | 115.00 |
| GlobalAir | 139.99 | 160.9885 | 160.99 |
| GlobalAir | 10.30 | 11.845, a midpoint | 11.85 (banker's rounding: 11.84) |
| BudgetWings | 99.99 | 89.991 | 89.99 |
| BudgetWings | 50.05 | 45.045, a midpoint | 45.05 (banker's rounding: 45.04) |
| BudgetWings | 33.33 | 29.997, rounds to 30.00 | 30.00 |
| BudgetWings | 33.31 | 29.979, rounds to 29.98, below the floor | 29.99 |
| BudgetWings | 30.00 | 27.00, below the floor | 29.99 |

**Alternatives considered.**

- *A pricing service with a strategy per airline.* It moves the rule away from
  the airline that owns it, and adding an airline would touch two places.
- *Rounding when displaying.* The API would send amounts nobody can pay, and
  every client would have to round them the same way.
- *`double`.* Binary floating point cannot represent 0.10 exactly, so money in
  `double` drifts.
- *Banker's rounding.* Neutral across many amounts, but it surprises anyone
  checking a single price.

**Cost.** The midpoint rule is a convention. A market that required another one
would change one constant, `MoneyRounding.Midpoint`.

---

## 3. Per-passenger price versus total price

**Decision.** `OfferPrice` (`SkyRoute.Domain/Pricing/`) holds the two values in
two properties, `PerPassenger` and `Total`, next to `Passengers`. `Total` is
derived: `PerPassenger × Passengers`.

The constructor rejects a per-passenger price that is not already in whole
cents. That makes "round the per-passenger price, then multiply" hold by
construction:

- Multiplying the displayed per-passenger price by the passenger count always
  gives the displayed total. Rounding the total on its own would break that:
  three passengers at 160.005 would show 160.01 each and 480.02 in total.
- The total needs no rounding of its own: a whole-cent amount times an integer
  stays in whole cents in `decimal`.
- A provider that forgets to round fails loudly in its tests, instead of showing
  two prices that disagree.

The API sends both values in separate, differently named fields
(`price.perPassenger` and `price.total`), always together. Clients display them
and never compute money. The UI shows the total as the headline and the
per-passenger price as secondary information (section 11).

**Alternatives considered.**

- *Send only the per-passenger price and let the client multiply.* The client
  would do money arithmetic in a JavaScript `number`, and a second client could
  do it differently.
- *Round the total independently.* More precise on paper, inconsistent on
  screen.

**Cost.** None so far. If a fee were charged per booking rather than per
passenger, the total would stop being a plain multiple, and `OfferPrice` would
need a breakdown.

---

## 4. API contract

**Decision.** Controllers, with named and documented request and response types
in `SkyRoute.Api/Contracts/`. The XML comments on the contracts appear in the
OpenAPI document (`/openapi/v1.json`, in development).

Endpoints:

| Method and path | Purpose | Returns |
|---|---|---|
| `GET /api/status` | Liveness check | `StatusResponse` |
| `GET /api/airports` | Airports for the origin and destination lists | `AirportResponse[]` |
| `GET /api/flights/search` | Search every provider | `FlightSearchResponse` |

The search is a `GET`, because it is safe and idempotent. Its query parameters
bind to `FlightSearchRequest`:

- `origin` and `destination`: IATA codes, case ignored;
- `departureDate`: `yyyy-MM-dd`;
- `passengers`: 1 to 9;
- `cabinClass`: `Economy`, `Business` or `FirstClass`.

An abridged response:

```json
{
  "offers": [
    {
      "provider": "GlobalAir",
      "flightNumber": "GA6933",
      "origin": "EZE",
      "destination": "MAD",
      "departureTime": "2026-12-15T21:30:00-03:00",
      "arrivalTime": "2026-12-16T13:50:00+01:00",
      "durationMinutes": 740,
      "cabinClass": "Economy",
      "price": { "perPassenger": 1526.63, "passengers": 3, "total": 4579.89, "currency": "USD" }
    }
  ],
  "providers": [
    { "provider": "GlobalAir", "status": "Succeeded", "offerCount": 4 },
    { "provider": "BudgetWings", "status": "Succeeded", "offerCount": 3 }
  ]
}
```

- **Times** are ISO 8601 with the airport's UTC offset: the departure in the
  origin's local time, the arrival in the destination's. `durationMinutes` is
  computed from the two instants, never from the local clock times.
- **Money** travels as JSON numbers in whole cents: `perPassenger` and `total`
  side by side, `currency` always `"USD"`.
- **Enums** travel by name.
- **A valid search always answers 200**, even if providers failed or timed out.
  `providers` tells "no flights on this route" apart from "an airline did not
  answer". Partial results are normal for an aggregator, and failing the whole
  search because one airline is down would hide the flights that are available.
- **Offers come in no particular order.** Sorting is the client's job
  (section 6).
- **Offers have no identifier yet.** What identifies an offer is decided with
  the booking flow; adding a field will not break the contract.

Validation happens in two stages, and both answer `400` with
`application/problem+json` (`ValidationProblemDetails`), with the errors keyed
by query parameter name:

1. **Shape**, by model binding and the data annotations on
   `FlightSearchRequest`: every parameter present, well formed and in range. The
   value types are nullable and marked `[Required]`, so a missing value is
   reported as missing and a malformed one as malformed, each with a single
   message.
2. **Meaning**, by `FlightSearchRequestValidator`, which has the airport
   catalogue and the clock. Both airports must exist and be different. The
   departure date must not be before today **at the origin airport** (not the
   server's date, not the traveller's), and must be at most 365 days ahead.

The second stage runs only once the first passes. The passenger limits and the
365-day window are constants in `FlightSearchCriteria`, which the validation
uses and which also guards its own invariants. The 365-day window is an
interpretation: airlines publish schedules about a year ahead, and an
open-ended date would accept searches no airline could answer.

Three details keep the OpenAPI document accurate:

- Enums are documented by name because the string converter is registered in
  the general HTTP JSON options as well as in MVC's: the document generator
  reads the former.
- The query parameters carry `[Description]` attributes, because the XML
  comment generator matches parameters by C# property name, and the query names
  are camelCase.
- `RequiredParametersTransformer` marks `[Required]` query parameters as
  required. ApiExplorer only recognises `[BindRequired]`, which would report a
  value like `passengers=two` twice, as invalid and as missing.

**Alternatives considered.**

- *`POST` with a JSON body.* Common for complex searches, but it gives up
  caching and shareable URLs for no gain here.
- *An error status when every provider fails.* Defensible (502), but the client
  would have to handle the same information in two shapes.
- *`[BindRequired]` on non-nullable properties.* It marks the parameters as
  required in OpenAPI for free, but at the cost of the double message above.

**Cost.**

- The query parameter descriptions are written twice: as XML comments for the
  code and as `[Description]` for the document.
- One small OpenAPI transformer exists only to correct the document.

---

## 5. Document type by route: a domain rule that changes the UI

**Decision.** _TODO_

---

## 6. Why sorting happens in the browser

**Decision.** The API returns the offers of a search in no particular order,
and the browser sorts them. Changing the order rearranges the offers already
received and sends no request.

**Why.**

- A search answers with every offer at once: two airlines, a few flights each.
  Nothing is paged, so the browser already holds everything any order needs.
- The order is how the traveller looks at the answer, not part of the question.
  Asking the airlines again to see the same flights in another order would cost
  a round trip and, with real airlines, part of their quota.
- Re-sorting is instant and cannot fail: there is no request that could time
  out between one order and the next.

The orders, in `frontend/src/app/search/flight-sort.ts`, as plain functions:

| Order | Keys, in turn |
|---|---|
| Price, lowest first (the default) | total ↑, departure ↑, airline, flight number |
| Price, highest first | total ↓, departure ↑, airline, flight number |
| Duration, shortest first | duration ↑, total ↑, departure ↑, airline, flight number |
| Departure, earliest first | departure ↑, total ↑, airline, flight number |

Where the requirement names the orders and says nothing more, this is how they
are read:

- **The default is the lowest price.** The contract leaves the API's order
  unspecified, so it is not offered as an order of its own.
- **Price means the total**, the headline figure. Every offer in one answer is
  priced for the same passengers, so the price per passenger would give the
  same order; sorting by the figure shown in bold keeps the two from being
  confused (section 3).
- **Departure time means earliest first, compared as instants.** Each time
  carries its airport's UTC offset (section 10), and on the day a clock changes
  two departures from the same airport carry different offsets, so their text
  would sort wrongly. Reading an instant is not displaying a time, so this does
  not go against section 11.
- **Ties are broken explicitly.** Every flight of one airline on a route takes
  the same time (section 10), so the duration order is mostly ties. Each order
  ends in a key no two offers share, so the result never depends on the order
  the offers arrived in. "Highest first" reverses only the price: at the same
  price, the earlier departure still comes first.
- **Comparisons use `<` and `>`**, never a subtraction, so the client still does
  no arithmetic on money.

*The control and the state.* A "Sort by" list sits above the table, and the
header of the column sorted by carries `aria-sort`. The order is held by
`SearchPage`, not by the results, so it survives a new search: a traveller who
chose the shortest flights and then changes the date still sees the shortest
first. It is not in the URL, so changing it never runs the search again;
reloading the page keeps the search and goes back to the lowest price.

*How it is shown to hold.* `search-page.spec` changes the order four times and
checks that no request is sent and the URL stays the same, on top of the
`HttpTestingController.verify()` that runs after every test. In a browser, the
network tab shows one search request however often the order changes; no
browser test automates that yet (section 7).

**Alternatives considered.**

- *A sort parameter on the API.* Needed once results are paged, because the
  client can only sort the page it has. Until then it is a round trip that
  changes nothing but the order.
- *The order in the URL.* A shared link would keep it, but every change would
  navigate, and the search runs from the URL (section 11): keeping it from
  running again would take a rule that tells a new order from a new search.
- *Sortable column headers.* Usual in a table, but the four orders do not map to
  "ascending or descending per column": that would add orders nobody asked for
  (longest flight, latest departure) and put buttons inside the headers.
- *Resetting the order with each search.* Simpler, all of it inside the results
  component, but it throws the traveller's choice away whenever the date
  changes.

**Cost.**

- With paged results, sorting moves to the API and this decision is reversed.
- Reloading the page or sharing its link loses the order.

---

## 7. What is tested, and what is not

**Decision.** xUnit tests in `backend/SkyRoute.Tests`, in folders that mirror
the projects, and Vitest tests next to the code they test in `frontend/src`.
The weight is on the domain, which is pure code: that is where the correctness
risk is, and where tests are cheap.

| Area | Test classes | What they pin |
|---|---|---|
| Money | `MoneyRoundingTests`, `OfferPriceTests` | Midpoint away from zero; total = per-passenger price × passengers; a per-passenger price with fractions of a cent is rejected |
| Pricing rules | `GlobalAirProviderTests`, `BudgetWingsProviderTests` | The exact cases in section 2, including both midpoints and every side of the floor; one end-to-end example per airline, worked out by hand in the test |
| Provider contract | `FlightProviderContractTests` | For every route, every cabin and two seasons: flights exist, depart on the requested local date, carry the right local offsets and arrive after they depart. The same search returns the same flights; cancellation is honoured |
| Search | `FlightSearchServiceTests` | Results merged; a failing provider isolated; a provider that never answers and ignores cancellation times out; a cooperative one is told to stop; caller cancellation propagates; past departures dropped; providers asked in parallel |
| Airports and routes | `InMemoryAirportCatalogTests`, `AirportTimeTests`, `RouteTests` | Catalogue size and countries; domestic and international routes; great-circle distances; offsets in both seasons, including a skipped and a repeated local time |
| Architecture | `DependencyRuleTests` | The dependency rule between the four backend projects (section 9). Each rule was seen failing on a deliberate violation before it was trusted |
| API | `FlightSearchEndpointTests`, `AirportsEndpointTests`, `OpenApiDocumentTests`, `StatusEndpointTests` | Status codes; JSON with exact money and times; each validation error, with one message under the right parameter; "today" judged at the origin airport; required flags, descriptions and enum names in the OpenAPI document |
| Search screen | `search-page.spec`, `search-form.spec`, `flight-results.spec` | The search runs from the URL, once per submission, and again on a retry; loading, empty, failure and airline-notice states; the total as the headline and the per-passenger price as secondary, with three passengers; airport local times and "+1"; the cheapest first by default, `aria-sort` on the column sorted by; re-sorting sends no request and leaves the URL alone; the chosen order survives a new search; every client-side rule and its message; server errors under the field they name; focus on the first error; no axe violations |
| Display and URL rules | `flight-format.spec`, `flight-sort.spec`, `money-pipe.spec`, `search-criteria.spec`, `clock.spec`, `flights-api.spec` | Local times read from the offset, whatever the machine's zone; each order with its tie-breaks, "highest first" reversing only the price, departures compared as instants when the offsets differ, the offers received left untouched; money with its code and two decimals; URL round trip and malformed values dropped; the local calendar date near midnight; the API's query parameter names |

How the tests are written:

- **Nothing depends on the real date.** Code that needs the current time takes a
  `TimeProvider`. Tests pass a fixed one (`FixedTimeProvider`, a few lines, no
  extra package), and the API tests replace it in the host. A test written
  today still passes next year.
- **Money is asserted as exact `decimal` values**, never with a tolerance.
- **Timeouts are tested on real time** with a short deadline (200 ms) and
  providers that never complete, so no test waits for something that will not
  happen.
- **The time zone tests double as an environment check**: they fail if the
  operating system does not resolve the IANA zones.
- **Frontend tests are zoneless**: act, `await fixture.whenStable()`, assert.
  Routed components are tested through `RouterTestingHarness` with the real
  routes, never a mocked router, and HTTP through `HttpTestingController`.
  The date comes from a fixed `Clock`.
- **Accessibility is tested with axe** (`src/testing/axe.ts`) on the rendered
  form, results and page. jsdom does no painting and a component is not a whole
  page, so the contrast and landmark rules are off there; contrast is measured
  in a browser instead (section 11).

Not tested yet: browser tests, which would cover what only a real browser can
show, such as the network tab staying quiet when the results are re-sorted.

**Cost.** The parallelism test measures elapsed time, so a machine running at
under a third of its normal speed could fail it.

---

## 8. Runtime versions

**Decision.** .NET 10 and Angular 21, both LTS, both pinned.

**Why.** The project has to run on any machine that clones it. Newer releases
of both exist and are installed on the development machine (.NET 11 and Angular
22), but choosing LTS removes a setup failure that would cost whoever runs it
time and would say nothing about the code.

**How they are pinned.**

- `global.json` asks for SDK `10.0.100` with `rollForward: latestFeature`. That
  accepts any .NET 10 SDK and picks the highest one installed, but never rolls
  forward to .NET 11. The floor is the first .NET 10 SDK on purpose: pinning the
  exact SDK used during development would reject machines with an older .NET 10
  feature band, which is the very failure the pin is there to avoid.
- The frontend was created with Angular CLI 21.2.31, pinned in the command
  rather than `@21` so the command reproduces what is in the repository:
  `npx @angular/cli@21.2.31 new skyroute-web --directory frontend --style=css --routing --ssr=false --zoneless --test-runner=vitest --ai-config=none --skip-git --package-manager=npm`.
  `package.json` keeps caret ranges inside 21.x, and `package-lock.json` pins
  the exact versions that `npm ci` installs.
- The globally installed Angular CLI is never used. After scaffolding, every
  `ng` command runs through the project's local CLI via `npm start` and
  `npm test`.

---

## 9. Solution layout and local development

**Decision.** Two applications side by side, with one .NET solution at the
root:

```
global.json                  .NET SDK selection
SkyRoute.slnx                the .NET solution
backend/
  Directory.Build.props      settings shared by every .NET project
  SkyRoute.Domain/           our concepts and their rules; references nothing
  SkyRoute.Application/      use cases and the ports they need
  SkyRoute.Infrastructure/   adapters behind the ports: airline providers, airport catalogue
  SkyRoute.Api/              HTTP: controllers, contracts, validation, composition root
  SkyRoute.Tests/            xUnit: a folder per project, plus architecture tests
frontend/                    Angular application
```

**The backend follows the dependency rule** of Clean Architecture: source code
dependencies point inwards, towards the domain.

| Project | Holds | Depends on |
|---|---|---|
| Domain | `Airport`, `Route`, `FlightOffer`, `FlightSearchCriteria`, `OfferPrice`, `MoneyRounding` | The base class library only: no project, no package |
| Application | `FlightSearchService` and the ports it needs, `IFlightProvider` and `IAirportCatalog` | Domain, and the `Microsoft.Extensions` abstractions for logging, options and DI registration |
| Infrastructure | GlobalAir and BudgetWings with their simulated data, the in-memory airport catalogue | Application and Domain. Everything in it is internal except `AddInfrastructure()`, so the API can compose it but cannot call an adapter directly |
| Api | Controllers, contracts, request validation, OpenAPI, configuration, `Program.cs` | All of the above |

`DependencyRuleTests` enforces the rule from the compiled assemblies: the domain
references only the base class library; the application only the domain and
those abstractions; the infrastructure never the API or ASP.NET Core; the
infrastructure exports nothing but its registration class; and every
`IFlightProvider` lives in the infrastructure. A reference from the application
to the infrastructure cannot even compile, because it would be a cycle.

**Why the layers came when they did.** The backend started with two projects,
Api and Domain, and one rule: a layer is added when something real goes in it.
The airline providers and the airport catalogue were the first real things.
Each stands for a system outside this one (an airline's API, an airport data
source), and the providers were already written as remote calls: async,
cancellable, with deadlines. They are adapters, so they went to Infrastructure
behind ports in Application, and the domain kept only the concepts this system
owns.

**Where an airline's pricing rule lives.** In its adapter. A price is the
airline's business, and a real integration would receive it in the airline's
response. The domain owns how money behaves once there is a price (whole cents,
the midpoint rule, per-passenger versus total), and adapters must build prices
with those types (sections 2 and 3).

**What is deliberately left out:** a mediator, CQRS, AutoMapper, generic
repositories, result types, FluentValidation. One use case per endpoint and a
handful of explicit mappings do not need them, and each would be one more thing
to explain than there is code to organise.

Other choices:

- **One test project**, with folders that mirror the projects (`Domain/`,
  `Application/`, `Infrastructure/`, `Api/`) and an `Architecture/` folder.
- **Controllers rather than minimal APIs**, so every endpoint is a named class
  and its contract types sit in `Contracts/`.
- **The solution file is at the root**, so `dotnet build` and `dotnet test` work
  from there with no arguments. `.slnx` is the default solution format of the
  .NET 10 SDK.
- **Nullable warnings fail the build** (`Directory.Build.props`), so API models
  stay nullable-aware. Other warnings stay warnings, so a NuGet audit advisory
  published after a release cannot break a fresh clone.

Local development:

- The API listens on `http://localhost:5080`, HTTP only. The frontend uses the
  Angular dev server's default, `http://localhost:4200`.
- The dev server proxies `/api` to the API (`frontend/proxy.conf.json`).
  Frontend code only ever uses relative URLs, so it never knows where the
  backend lives. The browser sees a single origin, and the API needs no CORS
  configuration.
- `GET /api/status` returns a `StatusResponse` (service name, environment,
  server time), a liveness check for the API on its own. In the browser, the
  search page's first request, the airport list, proves the whole chain works:
  browser, dev server, proxy, API and back. If it fails, the page says the
  backend is unreachable.
- Generated scaffolding that nothing uses was removed: the template's sample
  endpoint and placeholder classes, the frontend's editor settings and its
  boilerplate README. Angular CLI analytics is disabled in `angular.json`, so
  the first `npm start` on a fresh clone does not stop at a prompt.

**Alternatives considered.**

- *A single backend project with folders.* Smaller, but every boundary would
  only be a convention.
- *Keeping two projects.* Enough while nothing stood for an outside system. With
  the adapters in the domain project, nothing would stop domain code from
  calling an airline directly.
- *A full Clean Architecture template.* The same layers, plus a mediator,
  mapping and validation libraries and more projects: more structure than there
  is code to put in it.
- *Separate services.* They would make onboarding an airline harder, not
  easier: a new service, contract and route instead of a class and a line.
- *CORS instead of a proxy.* It works, but the API would carry an origin
  allow-list that exists only for development.
- *HTTPS in development.* Everyone who runs the project would first have to
  trust a development certificate.

**Cost.**

- Port 5080 is written in two places, `launchSettings.json` and
  `proxy.conf.json`.
- The proxy only exists in the dev server. A deployment would need its own way
  to serve the frontend and the API from one origin. That is out of scope and
  listed under Known limitations in the README.
- Four backend projects to read instead of one. Each has a one-line reason, and
  the architecture tests keep those reasons true.

---

## 10. Airports, routes, time zones and simulated data

**Decision.**

*Airports.* `InMemoryAirportCatalog`, the infrastructure adapter behind the
`IAirportCatalog` port, holds eight airports in five countries: Buenos
Aires (EZE), Córdoba (COR), Mendoza (MDZ) and Ushuaia (USH) in Argentina, São
Paulo (GRU), Santiago (SCL), Madrid (MAD) and New York (JFK). Each one carries
its IATA code, country, coordinates and IANA time zone. Together they give
domestic routes, short international ones (Mendoza to Santiago, 196 km) and
long-haul ones (Buenos Aires to Madrid, 10,085 km). The catalogue belongs to the
server: an airport's country, and so whether a route is domestic, never comes
from the client.

*Routes.* `Route` decides whether a route is domestic or international, and it
is the only place that does: same country, domestic; different countries,
international. It also computes the great-circle distance (haversine formula),
rounded to whole kilometres so that everything derived from it is exactly
reproducible.

*Time zones.* Airports carry an IANA zone such as `America/Santiago`, not a
fixed UTC offset, because offsets change with daylight saving time: Santiago is
UTC-3 in January and UTC-4 in July, Madrid +1 and +2, New York -5 and -4.

- A flight is two instants. The departure is the local time at the origin,
  turned into an instant with the origin's zone. The arrival is the departure
  plus the duration, expressed in the destination's zone.
- The duration comes from the instants.
- A local time skipped when the clocks move forward lands after the jump. One
  shown twice when they move back resolves to the first occurrence.
- The simulated timetables only use times between 06:00 and 22:00, away from
  those changes, but the rule is defined and tested anyway.

*Simulated airlines.* Each provider generates its flights from the route,
without randomness, so the same search always returns the same flights:

- **Timetable:** fixed daily departures in the origin's local time. GlobalAir
  flies four times a day, BudgetWings three.
- **Duration:** the distance at the airline's cruise speed, plus a ground
  allowance, rounded to five minutes like a published timetable.
- **Base fare:** (fixed part + part per km) × cabin multiplier × a factor for
  the time of day, in whole cents.
- **Flight numbers:** a stable hash (FNV-1a) of airline and route.
  `string.GetHashCode` would change the numbers with every process.

All of those figures are invented, and each airline's live in its own class:

| | GlobalAir | BudgetWings |
|---|---|---|
| Departures (local time) | 07:15, 11:40, 16:05, 21:30 | 06:00, 13:20, 19:45 |
| Time-of-day factor | 1.10, 0.95, 1.00, 1.15 | 0.60, 0.85, 1.00 |
| Economy base fare | 45.00 + 0.11 per km | 18.00 + 0.07 per km |
| Business, First Class | × 3.2, × 5.5 | × 2.2, × 3.5 |
| Cruise speed, ground allowance | 850 km/h, 30 min | 800 km/h, 35 min |

The BudgetWings figures are low enough that its USD 29.99 floor shows up on
short routes.

**Why deterministic.** Tests can assert exact prices and times, and a
demonstration shows the same results every time. Random data would rule out
both unless it were seeded, and seeded randomness is harder to explain than a
formula.

**Alternatives considered.**

- *A fixed table of routes and flights.* Realistic for the routes in it, but
  every new airport would need rows for every pair, and some searches would
  return nothing.
- *A fixed UTC offset per airport.* Simpler, and wrong for half the year in
  Santiago, Madrid and New York.
- *Random flights on every request.* Looks lively, cannot be tested exactly,
  and confuses a demonstration.

**Cost.**

- Every flight is direct: there are no connections.
- Every airline flies every route in every cabin, which a real low-cost airline
  would not.
- Time zone rules come from the operating system's time zone data (ICU on
  Windows, tzdata on Linux and macOS). An outdated system could disagree with
  the published rules; the time zone tests would catch it.

---

## 11. The search screen

**Decision.** The root URL shows the search page: a form above the results.
The code is split by responsibility:

| Piece | Responsibility |
|---|---|
| `SearchPage` (`frontend/src/app/search/search-page/`) | Reads the search from the URL, runs it, and holds the state of the screen |
| `SearchForm` | The fields and the client-side checks; emits a valid search |
| `FlightResults` | The table, its sort control, the empty state and the airline notice; formats and orders, never computes |
| `search-criteria.ts` | URL to search and back, the limits mirrored from `FlightSearchCriteria`, and the rules the form and the page share |
| `flight-format.ts`, `shared/money-pipe.ts` | Display rules as plain functions, with pipes that only delegate to them |
| `flight-sort.ts` | The orders the results can be shown in, as plain functions (section 6) |
| `api/` | The HTTP clients, and the contract types mirrored by hand from `SkyRoute.Api/Contracts` |
| `core/clock.ts` | Today's date, replaceable in tests |

*The URL holds the submitted search.* Submitting the form navigates to
`/?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy`,
with the same names as the API's query parameters, and every search runs from
the URL. Reloading the page or coming back to it with the browser's back button
repeats the search, and because the simulated airlines are deterministic, it
shows the same results. Submitting the same search again runs it again, which
is how a failed search is retried. A new search cancels the one still running:
the browser aborts its request, and the API cancels the providers' work through
the request's cancellation token (section 1). The order of the results is not
part of the URL: the page holds it, so changing it runs no search (section 6).

*The client mirrors the rules; the server decides.* The form follows what the
API checks: every field present, and a date from today to 365 days ahead. Two
rules are kept by what the form offers rather than by an error message:

- *Different airports.* Each airport list leaves out the airport chosen in the
  other, so the same airport cannot be picked at both ends. A URL edited by
  hand that names it twice keeps the origin and leaves the destination to
  choose.
- *1 to 9 passengers.* They are offered as a list, so no other value can be
  chosen.

The limits are constants mirrored from `FlightSearchCriteria`. Two things the
client cannot know exactly:

- *Today.* The client uses the browser's calendar; the server uses the origin
  airport's (section 4). Near midnight they can disagree by a day.
- *The airports.* The client only knows the list it was given.

When the server rejects a search, its `400` answer is shown under the field it
names. The error keys are the query parameter names, which are also the names
of the form controls, so each message lands on its field without a translation
table. A URL edited by hand is read value by value: a malformed value is
dropped, and a search the rules reject is not sent, while the form shows why.

*Times are the airports' local times.* The API sends each time as ISO 8601
with the airport's UTC offset. The client reads the clock time from the text
and never builds a `Date` from it, because a `Date` would be shown in the
browser's time zone: a traveller in Madrid would see a Buenos Aires departure
in Madrid time. An arrival on a later local day carries "+1". The searched date
is a calendar date, so it is formatted in UTC, which keeps it from moving to
the previous day west of Greenwich.

*Money is formatted, never computed.* Each row shows the total in bold, labelled
"total", and below it, smaller, the price per passenger and the passenger
count ("USD 1,526.63 per passenger × 3"). Both numbers come from the server
(section 3). One function formats money, `formatMoney`:

- It shows the currency code, not "$", because in Argentina and Chile "$" means
  the local currency.
- It always shows two decimals. The API sends whole cents, so formatting never
  rounds.
- Angular's `CurrencyPipe` can show the code too, but in English it writes it
  against the number ("USD4,579.89"), so it is not used.

*The frontend names no airline.* Airline names come only from the API: the
offers and the list of providers. The loading message says "Searching
flights…". When an airline fails or does not answer in time, a notice names it
as the API does, and it also appears with an empty result, so "there are no
flights" and "an airline did not answer" read differently. A new airline
changes nothing here (section 1).

*Angular choices, for version 21.*

- Standalone components with `OnPush` change detection, set explicitly.
  `angular.json` makes it the default for generated components.
- State in signals (`toSignal`, `computed`), and signal inputs and outputs.
  The order of the results is a `model()` on `FlightResults`, bound two-way
  to a signal in `SearchPage`.
- Reactive Forms with `NonNullableFormBuilder`, and `HttpClient`.
  Signal Forms and `httpResource` exist in version 21 but are marked
  experimental; they are the natural replacement after an upgrade.
- One `effect`, which copies the search from the URL into the reactive form.
  The form is an imperative API, which is what effects are for. No effect
  copies one signal into another.
- Nothing calls `new Date()` directly. `Clock` provides today, and tests replace
  it, as the backend does with `TimeProvider` (section 7).
- The search route is loaded eagerly, because it is the landing page.

*Accessibility, to WCAG AA.*

- Every field has a label. An error is linked to its field with
  `aria-describedby`, and the field is marked `aria-invalid`.
- A submission that fails moves the focus to the first field with an error.
- A polite status region announces "Searching flights…", the number of flights
  found, or the problem.
- The table has a caption and column headers, and the column sorted by
  carries `aria-sort`.
- Colours meet AA contrast: 4.5:1 for text, 3:1 for control borders. The lowest
  pair in use is 5.74:1 for text and 4.30:1 for a border.
- axe runs in the tests on the form, the results and the whole page (section 7).

**Alternatives considered.**

- *Keeping the search only in the component.* Less code, but reloading or going
  back loses the results.
- *Signal Forms and `httpResource`.* The newer APIs, experimental in version 21.
- *Sending each airport's time zone, so the client can compute today at the
  origin.* Exact, but the contract grows, the rule exists in two languages, and
  the server still has the last word.
- *`DatePipe` for the times.* It converts them to the browser's time zone.
- *TypeScript types generated from the OpenAPI document.* No drift, but a code
  generator for eight types. Each hand-written type names the C# record it
  mirrors.
- *Cards instead of a table.* Better on a phone, worse for comparing seven
  columns side by side.

**Cost.**

- The search limits are written twice, in C# and in TypeScript.
- The contract types are written by hand. A field renamed in C# would only show
  up in the running application, not in a test.
- Near midnight, the client's date check can disagree with the server's by a
  day. The server's message is then shown under the date.
- On a narrow screen the table scrolls sideways.
