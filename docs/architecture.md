# Architecture decisions

One section per decision: what was decided, what else was considered, and what it
costs. Written as the code is built, not afterwards.

Each section should make sense on its own, without reading the code first.

## Table of contents

1. [Provider abstraction: how a new airline is onboarded](#1-provider-abstraction-how-a-new-airline-is-onboarded)
2. [Where pricing lives, and how money is rounded](#2-where-pricing-lives-and-how-money-is-rounded)
3. [Per-passenger price versus total price](#3-per-passenger-price-versus-total-price)
4. [API contract](#4-api-contract)
5. [Document type by route: a domain rule that changes the UI](#5-document-type-by-route-a-domain-rule-that-changes-the-ui)
6. [Why sorting happens in the browser](#6-why-sorting-happens-in-the-browser)
7. [What is tested, and what is not](#7-what-is-tested-and-what-is-not)
8. [Runtime versions](#8-runtime-versions)
9. [Solution layout and local development](#9-solution-layout-and-local-development)
10. [Airports, routes, time zones and simulated data](#10-airports-routes-time-zones-and-simulated-data)
11. [The search screen](#11-the-search-screen)
12. [The booking screen](#12-the-booking-screen)
13. [Observability, and three ways to run the system](#13-observability-and-three-ways-to-run-the-system)
14. [How this would scale](#14-how-this-would-scale)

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
or type. `ProviderSeamTests` checks the type half on the compiled code: only the
infrastructure's registration depends on a provider's class, so no airline can
reuse another's pricing. Every provider is also an internal sealed class named
`*Provider` in `Providers/`. A name is a string and leaves nothing to check in
the IL, so comparisons on names are left to review.

**Proven on a branch.** `spike/third-provider` adds a third airline, NimbusAir,
and is never merged: it exists to show that the steps above are all there is.
Its pricing rule differs from both airlines here: the base fare plus a fixed
fee per passenger, USD 9.00 on a domestic route and USD 24.00 on an
international one, so it also shows that a rule can read the route without any
change to the port. `git diff --stat main...spike/third-provider` gives:

```
 .../SkyRoute.Infrastructure/DependencyInjection.cs |  1 +
 .../Providers/NimbusAirProvider.cs                 | 92 ++++++++++++++++++++++
 .../Providers/NimbusAirProviderTests.cs            | 69 ++++++++++++++++
 3 files changed, 162 insertions(+)
```

Two new files and one added line. On that branch NimbusAir's flights come back
in every search, sort with the others and can be booked, and the search trace
(section 13) shows a third provider span. The first attempt found one thing to
fix: an API test listed exactly the two airlines and their offer counts, so
registering a third failed it. The test now takes the airlines from the
registrations and checks what the endpoint owns, one outcome per registered
airline; each airline's own tests pin its timetable. The branch leaves the
documentation alone: onboarding a real airline would also add its rule to the
table in section 2 and its figures to section 10.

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
- traces the search as a span, with a child span per provider call, and logs
  how each provider answered (section 13);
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

`ClockAndMoneyRuleTests` checks this on the compiled code. Only `Airport`,
`Route` and the simulated timetable may use `double` or `float`, because they
measure coordinates, distances and flight times. Any other floating-point
value, even a local inside a method, makes the rule fail, and so does a
conversion between `decimal` and floating point inside an expression.
Arithmetic on constants alone is folded by the compiler and leaves nothing to
check.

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
| `POST /api/bookings` | Book an offer that a search returned | `BookingResponse`, 201 |
| `GET /api/bookings/{reference}` | Read a booking back | `BookingResponse` |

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
      "id": "8fda0d66a43e3db0",
      "provider": "GlobalAir",
      "flightNumber": "GA6933",
      "origin": "EZE",
      "destination": "MAD",
      "departureTime": "2026-12-15T21:30:00-03:00",
      "arrivalTime": "2026-12-16T13:50:00+01:00",
      "durationMinutes": 740,
      "cabinClass": "Economy",
      "price": { "perPassenger": 1526.63, "passengers": 3, "total": 4579.89, "currency": "USD" },
      "requiredDocument": "Passport"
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
- **Enums** travel by name, and numbers are refused on the way in: a request
  body with `"cabinClass": 7` is a 400, not a cabin that does not exist.
- **A valid search always answers 200**, even if providers failed or timed out.
  `providers` tells "no flights on this route" apart from "an airline did not
  answer". Partial results are normal for an aggregator, and failing the whole
  search because one airline is down would hide the flights that are available.
- **Offers come in no particular order.** Sorting is the client's job
  (section 6).
- **Each offer has an id**: the first 16 hexadecimal characters of a SHA-256
  hash of the provider, the flight number and the departure in UTC
  (`FlightOffer.Id`). It names a flight, not a price: the same flight has the
  same id in every search and every process, whatever the cabin or the number
  of passengers. A hash is safe in a URL and cannot be taken apart, so no
  client is tempted to build or parse one.
- **Each offer says which document its travellers need**, `requiredDocument`:
  `Passport` or `NationalId`, decided by the server from the route (section 5).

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

*Booking.* `POST /api/bookings` books an offer that a search returned. Its
body names the search and the offer within it:

```json
{
  "search": { "origin": "EZE", "destination": "MAD", "departureDate": "2026-12-15", "passengers": 3, "cabinClass": "Economy" },
  "offerId": "8fda0d66a43e3db0",
  "expectedTotal": 4579.89,
  "travellers": [
    { "fullName": "Passenger One", "documentNumber": "AB100001" },
    { "fullName": "Passenger Two", "documentNumber": "AB100002" },
    { "fullName": "Passenger Three", "documentNumber": "AB100003" }
  ],
  "contactEmail": "traveller@example.com"
}
```

The server keeps nothing between the search and the booking. It runs the
search again (`BookingService.FindOfferAsync`), finds the offer whose id
matches, and books it at the price its provider calculates now. Nothing the
client sends about the flight, its route or its price is used: the client
names an offer and confirms the total it saw. The offer is found by comparing
whole ids, so no code names a provider, and an airline added later can be
booked like the others (section 1).

Each check has its own answer, in this order:

1. **400**, `ValidationProblemDetails`. The request is malformed, the search
   is invalid, there is not one traveller per passenger searched, a name is
   longer than 100 characters, or a document number does not fit the route
   (section 5). Nothing has been asked of any airline yet: the route, and so
   the document, is known as soon as the search part is valid.
2. **409, offer unavailable.** The offer is not in the new search: the flight
   has departed, its airline did not answer this time, or no offer had that
   id.
3. **409, price changed.** The offer now costs something other than
   `expectedTotal`, and nothing is booked; the detail gives both totals.
   `expectedTotal` is the total for every passenger, never the price per
   passenger, and sending the latter is a price change like any other.
4. **201**, with `Location: /api/bookings/{reference}` and the booking: its
   reference, the offer as the search shows it (the same `FlightOfferResponse`,
   so the same two prices), each traveller with the document type and the
   number as normalised, the email, and `bookedAt` in UTC.

The two 409s are `ProblemDetails` told apart by their `type`,
`https://skyroute.example/problems/offer-unavailable` and
`https://skyroute.example/problems/price-changed`
(`BookingProblemTypes`). They are identifiers under the reserved `.example`
domain, not pages.

`GET /api/bookings/{reference}` reads a booking back, in any letter case: 200
with the same body, or 404. A reference is six characters drawn at random from
an alphabet without 0, O, 1 and I, the characters people misread
(`BookingReference`). The store refuses a reference that is already taken, and
a new one is drawn.

Errors in a request body are keyed by the JSON path of the field:
`search.origin`, `travellers[1].documentNumber`, `contactEmail`. By default
ASP.NET Core would use the C# names (`Travellers[1].DocumentNumber`);
`SystemTextJsonValidationMetadataProvider`, registered in `Program.cs`, makes
the keys the names the client sent. The booking screen relies on it to put
each message under its field, as the search screen does with query parameter
names. The search part reuses `FlightSearchRequest` and its validator, with
the keys under `search.`.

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
- *Keeping each search's offers on the server, with an expiry.* A booking would
  send only an id, and the exact price shown would be guaranteed. But every
  search would write state, offers would expire under the traveller, and a
  second API instance would need a shared store. Running the search again
  keeps the API stateless, and the total check covers a price that moved.
- *A signed offer token*, carrying the offer and its price. Stateless too, but
  a real airline would still want a fresh price before booking, and the
  server would have keys to manage.
- *A readable offer id*, such as `GA6933-2026-12-15`. It invites clients to
  build ids or read them apart.
- *A random id per search.* Reloading the booking page would run the search
  again, get new ids and lose the offer.
- *Booking without the total the traveller saw.* Simpler, and a traveller could
  pay a price they never saw if an airline changed it in between.

**Cost.**

- The query parameter descriptions are written twice: as XML comments for the
  code and as `[Description]` for the document.
- One small OpenAPI transformer exists only to correct the document.
- Every booking asks every airline again. With real airlines that is the price
  check they expect before a booking, but it is a call to each of them. Asking
  only the offer's airline would need a way to address one provider by name,
  which the seam deliberately does not offer.
- An airline that does not answer at booking time makes its offer
  unavailable, even though it answered the search.
- A `POST` is not idempotent: two identical requests make two bookings. An
  idempotency key would make a retried request safe.

---

## 5. Document type by route: a domain rule that changes the UI

**Decision.** The route decides which document every traveller needs, and
only the route: `Route.RequiredDocument` (`SkyRoute.Domain/Routes/`) is a
passport when the airports are in different countries and a national ID when
they are in the same one. It is derived from `Route.Kind`, the one place that
tells domestic from international (section 10).

The rule reaches every place that needs it from there:

- **The search sends it** with each offer, as `requiredDocument`. The booking
  screen labels the field from it ("Passport Number" or "National ID") and
  picks the matching format check. The browser never classifies a route.
- **The booking request carries no document type.** The server runs the
  search again (section 4), takes the route from it, and checks every number
  against that route's document. A client cannot pick the easier rule by
  claiming a flight is domestic.
- **`Booking` refuses** a traveller whose document is not the one the route
  requires, so not even a caller that skipped validation can create one.

The formats, in `TravelDocument` (`SkyRoute.Domain/Travellers/`):

| Document | Format | Valid | Invalid |
|---|---|---|---|
| Passport | 6 to 9 letters or digits, at least one letter | `AB123456`, `A12345`, `ABCDEF` | `12345678` (no letter), `A1234` (too short), `ÁB123456` (not ASCII) |
| National ID | 7 or 8 digits | `12345678`, `1234567` | `AB123456`, `123456`, `123456789` |

- Before checking, spaces, dots and hyphens are removed and letters are
  upper-cased, so "12.345.678" and "ab-123456" are read the way people write
  them, and the booking keeps the normalised number. Nothing else is removed:
  a comma or a tab makes the number invalid.
- The two formats never overlap. A passport number has a letter and a national
  ID number has none, so a number valid for one is rejected for the other, and
  the rule can be seen at work from either side.
- Nine characters is the size of the document number in a passport's
  machine-readable zone (ICAO 9303). Seven or eight digits is the shape of the
  Argentine national ID, and Argentina is the only country in the catalogue
  with domestic routes.

Both are simplifications. Real formats vary by issuing country, and neither
check digits nor issuing countries are modelled.

*Errors.* A number that does not fit is a 400 under the field of the traveller
it belongs to, such as `travellers[1].documentNumber`, with the rule in words:
"This route stays in one country, so it needs a national ID number: 7 or 8
digits." The message is built from the constants the check uses.

*The browser mirrors the formats*, in `frontend/src/app/booking/travel-document.ts`,
for instant feedback under the field. As with the search limits (section 11),
the server has the last word.

**Alternatives considered.**

- *The client sends the document type.* Simple, and exactly what the rule must
  not depend on: a client could book an international flight with a national
  ID by calling it domestic.
- *The browser classifies the route from the airports' countries.*
  `/api/airports` sends them, so it could, but that is the rule written a
  second time, and one more thing the server would have to override.
- *The server sends each format as a regular expression.* The browser would
  need no copy of its own, but .NET and JavaScript regular expressions differ
  in small ways, and the messages would still be written on both sides.
- *Formats per issuing country.* Correct, and much more data than this rule
  needs.

**Cost.**

- The formats are written twice, in C# and in TypeScript, with tests on the
  same cases on both sides.
- A passport whose number is all digits, as some countries issue, is rejected.
  A real system would check the format of the issuing country.

---

## 6. Why sorting happens in the browser

**Decision.** The API returns the offers of a search in no particular order,
and the browser sorts them. Changing the order rearranges the offers already
received and sends no request.

**Why.**

- A search answers with every offer at once: two airlines, a few flights each.
  Nothing is paged, so the browser already holds everything any order needs.
  Why a search is not paged, and what would change that, is further down.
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

*Why a search is not paged.* Paging pays off when the server can read only the
part it returns, as a database reads one page of a table. A search cannot:
knowing which twenty offers are the cheapest takes every airline's whole answer
for the day, so the airlines are asked for everything whatever the page size.
Paging a search would mean one of two things:

- *Asking the airlines again for every page.* Each page would cost as much as
  the whole search, spend the airlines' quota, and could disagree with the page
  before it if a price changed in between.
- *Keeping the search on the server.* The first request stores the merged
  offers under an id for a few minutes, and later requests read pages of that
  copy. That is state the API does not have today: a cache with an expiry,
  shared between instances once there is more than one.

At today's volume neither buys anything. If the business grows, the steps are,
in order:

1. *Hundreds of offers per search*, from more airlines or from connections. The
   answer still arrives whole and the browser still sorts it; the page shows the
   first rows with a "show more" button, or renders only the rows on screen.
   The contract does not change.
2. *An answer too large to send at once*, or airlines slow enough that the
   traveller should see the first offers while the rest arrive. Then the search
   becomes something the server keeps: `POST /api/searches` returns an id, and
   `GET /api/searches/{id}/offers` takes the order and a cursor. Sorting moves
   to the API and this section is reversed. A booking could then find its offer
   in the stored search instead of running the search again: the option
   section 4 turns down while the API can stay stateless.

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
| Provider contract | `FlightProviderContractTests` | For every route, every cabin and two seasons: flights exist, depart on the requested local date, carry the right local offsets and arrive after they depart. The same search returns the same flights, with the same offer ids, unique within the search; cancellation is honoured |
| Offers | `FlightOfferTests` | The offer id: its shape, one value worked out with `sha256sum`, the same for the same instant in another offset and for any cabin or passenger count, different for another flight |
| Documents and bookings | `TravelDocumentTests`, `TravellerTests`, `BookingReferenceTests`, `BookingTests` | Both document formats with their normalisation, and no number valid for both; names trimmed and capped at 100; references drawn from the alphabet and read in any case; one traveller per passenger, each with the document the route requires |
| Booking | `BookingServiceTests`, `InMemoryBookingRepositoryTests` | The offer found again by its id, and not once it has departed, its airline failed or the id is unknown; a taken reference drawn again, and a give-up after five; a total the traveller did not agree to stores nothing; one winner among bookings racing for one reference |
| Search | `FlightSearchServiceTests` | Results merged; a failing provider isolated; a provider that never answers and ignores cancellation times out; a cooperative one is told to stop; caller cancellation propagates; past departures dropped; providers asked in parallel |
| Telemetry | `FlightSearchServiceTests`, `BookingEndpointTests`, `HealthEndpointTests` | A span per provider call under the search span, with its provider, status and offer count, marked as an error when it failed or timed out, with the exception recorded; the search logged word for word; a booking logged by its reference with no name, document number or email in any entry, the application's own logs captured at every level; refused bookings logged with the reason; `/health` and `/alive` in Development only |
| Airports and routes | `InMemoryAirportCatalogTests`, `AirportTimeTests`, `RouteTests` | Catalogue size and countries; domestic and international routes, and the document each requires; great-circle distances; offsets in both seasons, including a skipped and a repeated local time |
| Architecture | `DependencyRuleTests`, `ProviderSeamTests`, `ClockAndMoneyRuleTests` | The dependency rule between the four backend projects, and the place of the service defaults beside them, checked type by type on the compiled code with ArchUnitNET, and no cycle between the domain's areas (section 9). The provider seam: only the registration knows an airline's class, and every airline is an internal sealed `*Provider` in `Providers/` (section 1). No code reads the system clock instead of `TimeProvider`, and floating point is used only for coordinates, distances and flight times (section 2). Each rule was seen failing on a deliberate violation, with a message naming the offending type, before it was trusted |
| API | `FlightSearchEndpointTests`, `BookingEndpointTests`, `AirportsEndpointTests`, `OpenApiDocumentTests`, `StatusEndpointTests` | Status codes; one outcome per registered airline, with the offers it returned, whatever airlines are registered; JSON with exact money and times; offer ids and the document each route requires; each validation error, with one message under the right parameter or JSON path; "today" judged at the origin airport. Bookings: 201 with `Location` and exact money, national IDs on a domestic route, read back in any case, 404; a document wrong for the route under its traveller; malformed bodies answered 400, never 500; both 409s, with nothing stored; an offer from an airline registered only in the test booked like any other. Required flags, descriptions, enum names, the booking body and the email pattern in the OpenAPI document |
| Search screen | `search-page.spec`, `search-form.spec`, `flight-results.spec` | The search runs from the URL, once per submission, and again on a retry; each row links to the booking page with the search and the offer id, and the link opens it; loading, empty, failure and airline-notice states; the total as the headline and the per-passenger price as secondary, with three passengers; airport local times and "+1"; the cheapest first by default, `aria-sort` on the column sorted by; re-sorting sends no request and leaves the URL alone; the chosen order survives a new search; every client-side rule and its message; server errors under the field they name; focus on the first error; no axe violations |
| Booking screens | `booking-page.spec`, `booking-form.spec`, `flight-summary.spec`, `booking-confirmation-page.spec` | The offer found again from the URL by its id, or a flight no longer available; the total as the headline, and a total shown as sent even when it is not the per-passenger price times the passengers, so nothing is computed; one block per passenger; the document label and its check switching together with the required document, a number valid for one rejected for the other; the exact request, sent once however often the button is pressed; a server error on a traveller's field under that field, other errors listed apart; both 409s; landing on the confirmation, which reads the booking and never books; no axe violations |
| Display and URL rules | `flight-format.spec`, `flight-sort.spec`, `money-pipe.spec`, `search-criteria.spec`, `travel-document.spec`, `booking-request.spec`, `booking-url.spec`, `clock.spec`, `flights-api.spec`, `bookings-api.spec` | Local times and dates read from the offset, whatever the machine's zone; the document formats on the server's cases; the total sent as `expectedTotal`, and error keys as the server writes them; the booking URL's round trip; each order with its tie-breaks, "highest first" reversing only the price, departures compared as instants when the offsets differ, the offers received left untouched; money with its code and two decimals; URL round trip and malformed values dropped; the local calendar date near midnight; the API's query parameter names |

How the tests are written:

- **Nothing depends on the real date.** Code that needs the current time takes a
  `TimeProvider`. Tests pass a fixed one (`FixedTimeProvider`, a few lines, no
  extra package), and the API tests replace it in the host. A test written
  today still passes next year. `ClockAndMoneyRuleTests` fails if any backend
  type reads the system clock directly (`DateTime.Now` and its siblings); the
  status endpoint did, until that rule found it.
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
SkyRoute.slnx                the .NET solution (every project except the AppHost)
compose.yaml                 the whole system with Docker alone (section 13)
backend/
  Directory.Build.props      settings shared by every .NET project
  SkyRoute.Domain/           our concepts and their rules; references nothing
  SkyRoute.Application/      use cases and the ports they need
  SkyRoute.Infrastructure/   adapters behind the ports: airline providers, airport catalogue, booking store
  SkyRoute.Api/              HTTP: controllers, contracts, validation, composition root; its Dockerfile
  SkyRoute.ServiceDefaults/  OpenTelemetry and health checks, outside the layers (section 13)
  SkyRoute.AppHost/          optional Aspire orchestration, outside the solution (section 13)
  SkyRoute.Tests/            xUnit: a folder per project, plus architecture tests
frontend/                    Angular application; its Dockerfile and nginx configuration
```

**The backend follows the dependency rule** of Clean Architecture: source code
dependencies point inwards, towards the domain.

| Project | Holds | Depends on |
|---|---|---|
| Domain | `Airport`, `Route`, `FlightOffer`, `FlightSearchCriteria`, `OfferPrice`, `MoneyRounding`, `TravelDocument`, `Traveller`, `Booking`, `BookingReference` | The base class library only: no project, no package |
| Application | `FlightSearchService` and `BookingService`, and the ports they need: `IFlightProvider`, `IAirportCatalog`, `IBookingRepository` | Domain, and the `Microsoft.Extensions` abstractions for logging, options and DI registration |
| Infrastructure | GlobalAir and BudgetWings with their simulated data, the in-memory airport catalogue and booking store | Application and Domain. Everything in it is internal except `AddInfrastructure()`, so the API can compose it but cannot call an adapter directly |
| Api | Controllers, contracts, request validation, OpenAPI, configuration, `Program.cs` | All of the above, and ServiceDefaults |

Two hosting projects sit outside the layers (section 13). `ServiceDefaults`
holds OpenTelemetry and the health checks; it references no SkyRoute project,
and only the Api references it. `AppHost` starts the Api as a process and
references nothing; nothing references it either.

`DependencyRuleTests` enforces the rule on the compiled code, type by type:

- the domain uses only the base class library;
- the domain's areas (its namespaces: airports, routes, flights, pricing,
  travellers, bookings) depend on each other one way only, with no cycle;
- the application uses only the domain and those abstractions;
- the infrastructure never uses the API or ASP.NET Core, and exports nothing
  but its registration class;
- every `IFlightProvider` lives in the infrastructure;
- the infrastructure uses neither OpenTelemetry nor the service defaults;
- the service defaults use no SkyRoute project.

A reference from the application to the infrastructure cannot even compile,
because it would be a cycle.

**How the rules are checked.**

**Decision.** With [ArchUnitNET](https://github.com/TNG/ArchUnitNET), test-only
(Apache-2.0). It reads the IL of every type in the five backend assemblies once,
and each rule reads as a sentence, with a reason attached. When a rule fails,
the message names each type that broke it and what that type used. Allowed lists
are written as prohibitions: "uses nothing outside the domain and the base class
library". The library's "only depends on" form ignores types from assemblies
that are not loaded, such as packages and the base class library, so it cannot
express such a list.

**Alternatives considered.**

- *The hand-written checks that came first.* They read each assembly's list of
  references, a dozen lines of reflection. That was enough for the rule between
  projects. But a failure named the package and not the type that used it, and
  nothing inside one assembly could be checked: which classes know a provider,
  which code reads the clock.
- *NetArchTest.* A smaller fluent library over the same kind of IL reading, and
  it would do here. ArchUnitNET was chosen to try the richer of the two on a
  small codebase: it adds cycle checks between namespaces, and its messages name
  each offending dependency.

**Cost.**

- One more test package, with its own dependencies: Mono.Cecil, Newtonsoft.Json
  and a cycle-detection library.
- The rules see only what the IL records. A `const` read is inlined, and the
  top-level statements of `Program.cs` compile to a method the library skips.
  An optimised build can drop a few dependencies, so the rules are meant to run
  in Debug, the default of `dotnet test`.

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

- Port 5080 is written in three places: `launchSettings.json`,
  `proxy.conf.json` and `compose.yaml`.
- The proxy exists in the dev server and, with Docker, in nginx (section 13).
  Neither is a deployment: there is no TLS and no production configuration.
  That is out of scope and listed under Trade-offs and known limitations in
  the README.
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

`GET /api/airports` sends the whole catalogue and the search form lists it in
full, which suits eight airports. With thousands, the list would become a
search: the endpoint would take the text typed and return the first few
matches, and the form would suggest airports as the traveller types. Paging the
list would not help, since nobody looks for an airport page by page.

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
| `FlightResults` | The table, its sort control, the empty state, the airline notice, and a Select link per offer to its booking page (section 12); formats and orders, never computes |
| `search-criteria.ts` | URL to search and back, the limits mirrored from `FlightSearchCriteria`, and the rules the form and the page share |
| `shared/flight-format.ts`, `shared/money-pipe.ts` | Display rules as plain functions, with pipes that only delegate to them; the booking screens use them too |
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

---

## 12. The booking screen

**Decision.** Selecting a flight opens a page of its own, `/booking`, and a
booking made opens another, `/bookings/{reference}`.

| Piece | Responsibility |
|---|---|
| `BookingPage` (`frontend/src/app/booking/booking-page/`) | Reads the offer from the URL, finds it by running the search again, sends the booking and holds the state of the screen |
| `FlightSummary` | The flight and its price: the total as the headline, the price per passenger and the passengers below it |
| `BookingForm` | A full name and a document number per passenger, one contact email, and the client-side checks |
| `BookingConfirmationPage` | Reads a booking by its reference and shows it |
| `travel-document.ts`, `booking-request.ts` | The document formats and the request rules mirrored from the server, and the labels |
| `booking-url.ts` | The booking page's URL: the search and the offer id |
| `api/bookings-api.ts` | The HTTP client, with the contract types mirrored by hand like the others |

*The URL names the offer.* Each row of the results links to
`/booking?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy&offer=8fda0d66a43e3db0`:
the search, with the same names as on the search page, and the offer's id. The
booking page runs that search again and picks the offer with that id, so a
reload or a link opened later shows the same flight, at the price the server
gives now. If the search no longer has it, the page says the flight is no
longer available and links back to the search. The offer is found by its id
alone, never by an airline's name (section 1).

*One block per passenger.* An offer is priced for a number of passengers, and
the booking needs one traveller for each, because every traveller crosses a
border with a document of their own. The form shows a full name and a document
number per passenger, and one email to reach them all.

*The document field follows the route.* The label ("Passport Number" or
"National ID"), the hint under it and the format check all come from the
offer's `requiredDocument`, which the server decides (section 5). If it
changes, the label changes and every document number is checked again; one
effect keeps the reactive form in step, as on the search screen. The browser
never decides which document a route needs.

*Money is shown, never computed.* The total is the headline, as in the
results; the price per passenger and the number of passengers sit below it,
smaller. The request confirms the total the page shows (`expectedTotal`), so
a price that moved is refused by the server rather than charged (section 4).

*Confirming.* The button sends the booking once: it is disabled while the
request is on its way, and the page ignores another confirmation until the
first has an answer (`exhaustMap`). Each answer has its place:

- **400.** A message on one of the form's fields goes under that field, found
  by the JSON path the server uses (`travellers[1].documentNumber`), and the
  first one takes the focus. Errors about anything else, such as a search date
  that has passed, are listed apart with a link to search again.
- **409, offer unavailable.** Nothing was booked; a link back to the search.
- **409, price changed.** The server's message with both totals, and a button
  that fetches the offer again to show the new price. The details typed so
  far are lost. The simulated airlines never change a price, so this path is
  kept minimal.
- **201.** The page navigates to `/bookings/{reference}` and replaces itself in
  the browser history.

*The confirmation is read back.* `BookingConfirmationPage` reads the booking
with `GET /api/bookings/{reference}` and shows the reference as the largest
text on the page, then the flight with its price and each traveller with
their document. A reload reads it again and never books twice, and the back
button returns to the results, not to a form that would book again.

*Accessibility*, as on the search screen. Every field has a label; an error is
linked to its field with `aria-describedby`, next to the field's hint, and the
field is marked `aria-invalid`. Each passenger is a `fieldset` with a legend.
A polite status region announces what the page is doing, and a booking that
fails is announced as an alert. axe runs on every piece in the tests.

**Alternatives considered.**

- *Passing the offer to the booking page in the router's navigation state.* No
  second request, but a reload or a link opened later would lose it.
- *A dialog over the results.* One page less, but no URL for the booking, and
  a form for up to nine passengers is cramped in a dialog.
- *Showing the confirmation in place of the form.* Less code, but a reload
  shows the form again and invites a second booking.
- *Signal Forms.* A natural fit for a form that grows with the passenger
  count, and experimental in version 21 (section 11).

**Cost.**

- Opening the booking page asks every airline again, as the booking itself
  does (section 4).
- The document formats and the email check are written in C# and in
  TypeScript (section 5).
- The results link to `booking/booking-url.ts`, and the booking page reads
  `search/search-criteria.ts`: each feature knows the other's URL.

---

## 13. Observability, and three ways to run the system

**Decision.** The system runs in three ways. Each one needs a little more
installed or shows a little more:

| Way | Needs | Runs | Telemetry |
|---|---|---|---|
| Two terminals | .NET 10 SDK, Node.js | The API on 5080, the Angular dev server on 4200 | Logs in the API's console |
| One command, with Aspire | .NET 10 SDK, Node.js | The same two, plus the Aspire dashboard on 18888 | Logs, metrics and traces in the dashboard |
| Docker Compose | Docker | The API on 5080, nginx with the built frontend on 4200, the standalone Aspire dashboard on 18888 | The same, in the standalone dashboard |

The ports are the same in all three, so every URL in the README works
whichever way is running; the cost is that only one of them can run at a
time.

*Traces.* `FlightSearchService` records the search as a span, "search
flights", with the route, the date, the cabin, the passenger count and the
number of offers. Each provider call is a child span, "search GlobalAir" or
"search BudgetWings", with the provider's name, its status (`Succeeded`,
`Failed` or `TimedOut`) and the number of offers it returned. A call that
failed or timed out marks its own span as an error, with the exception
recorded; the search span is not an error, because the search still answers
(section 1). In a trace view the provider calls start at the same moment:
the parallel fan-out, seen rather than claimed.

The spans come from `SkyRouteTelemetry.Source`
(`SkyRoute.Application/Diagnostics/`), an `ActivitySource`. It belongs to the
base class library, so the application takes no telemetry package. The API
subscribes to it by name when it adds the service defaults, and the use case
does not know whether anything listens.

*Logs.* One entry per search: the route, the date, the cabin, the passenger
count, the number of offers and how each provider answered. One per booking:
the reference, the offer, the flight, the passenger count and the total. One
per refused booking, with the reason: the offer is gone, or its price is not
the total the traveller confirmed, with both totals. No log entry contains a
traveller's name, a document number or the email address, at any level. A
test books with known values and searches every entry for them, with the
application's own logs captured down to the most detailed level, so a value
logged only at Debug fails it too.

*Metrics.* Only those ASP.NET Core and the .NET runtime produce. The spans
already carry each provider's status and duration; a metric of its own would
repeat them until something, such as an alert, needs it.

*Service defaults.* `SkyRoute.ServiceDefaults` comes from Aspire's service
defaults template, trimmed to what this system uses. It sets up
OpenTelemetry logs, metrics and traces and the health checks. It leaves out
HTTP client resilience, service discovery and HTTP client instrumentation,
because the API makes no outgoing HTTP calls. Telemetry leaves the process
only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, as the AppHost and the
Compose file do; run on its own, the API logs to its console as before.
`/health` and `/alive` are mapped in Development only, because a health
endpoint describes the service to anyone who can reach it.

*The AppHost* (`backend/SkyRoute.AppHost`, Aspire 17) runs the API by its
project path with its own `http` launch profile, on 5080, so the dev
server's proxy needs no change. It runs `npm start` in `frontend/` on 4200
once the API is up.

- **Plain HTTP, no certificate to trust.** The dashboard, its OTLP endpoint
  and its resource service listen on `http://` URLs set in the AppHost's
  launch profile, with `ASPIRE_ALLOW_UNSECURED_TRANSPORT`, and the
  orchestrator is told not to use the development certificate. The
  dashboard asks for the login token that the console prints in its URL.
- **It installs no packages.** `npm ci`, run once as for the dev server
  alone, installs exactly what the lockfile pins. The `npm install` that
  Aspire runs by default can rewrite the lockfile, and on a first run it
  re-resolved every package against the registry, which took minutes.
- **It is not in the solution.** Building an Aspire 17 AppHost downloads and
  prepares the Aspire command-line bundle: about 400 MB, in the user's
  Aspire folder. `dotnet build` and `dotnet test` from the root must not pay
  for that, so the AppHost is built only when it is run. `aspire.config.json`
  is committed, because the command line writes it on the first run
  otherwise.
- **Its first build has time to download.** Aspire allows the bundle two
  minutes. A clean Linux container needed close to three, and the build
  failed (`ASPIRE009`), so the AppHost allows fifteen, through Aspire's own
  internal property `_AspireCliBundleSetupTimeout`. If a later version
  renames it, the two-minute default returns.

*Docker Compose* (`compose.yaml`, at the root):

- **The API image** builds from the repository root in two stages: restore
  from the project files alone first, so that layer is reused until a
  project file changes, then publish in Release. It runs on the ASP.NET Core
  runtime image as that image's non-root user, on port 8080. The root
  `.dockerignore` lets in only the files the image needs.
- **The frontend image** is the production build, served by the unprivileged
  nginx image. nginx forwards `/api` to the API container, so the browser
  sees one origin, as it does through the dev server's proxy, and any path
  that is not a file gets the application, for the Angular router.
- **The dashboard** is Aspire's standalone dashboard image. The API sends it
  its telemetry over OTLP.
- **Local only.** The ports are bound to `localhost`, the dashboard asks for
  no login, and the API runs in Development, so the OpenAPI document and the
  health endpoints are there as when it runs on its own.
- **Images are pinned to a release line**: .NET 10, Node.js 24, nginx 1.30
  (the stable line) and the Aspire dashboard 17.0.

**Alternatives considered.**

- *Letting Aspire generate the Compose file* (`aspire publish`). One model for
  both, but building its images needs the .NET SDK and the Aspire command
  line, or a registry to pull them from, so "Docker alone" would no longer
  hold. Its JavaScript publishing is also in preview.
- *The Angular dev server in a container.* Closer to development, but a
  heavier image, a development server where a static one does, and a proxy
  target that would have to become configurable.
- *No AppHost, only Compose and the service defaults.* One project fewer,
  but running with the SDKs would have no dashboard.
- *An AppHost that runs containers.* It would need the SDKs and Docker at
  the same time.
- *HTTPS for the dashboard*, which Aspire recommends. Every machine would
  first have to trust a development certificate, which this project avoids
  everywhere (section 9).
- *Metrics of our own*, such as outcomes per provider or a latency
  histogram. See *Metrics* above.

**Cost.**

- Two more projects to read, both outside the layers (section 9).
- The AppHost's first build downloads the Aspire command-line bundle, and
  relies on an internal Aspire property to allow it the time.
- On a machine with no trusted development certificate, the first run of the
  AppHost creates one and asks the system to trust it, although nothing here
  uses HTTPS. Aspire 17 offers no switch that skips this through
  `dotnet run`: `ASPIRE_CLI_GENERATE_HTTPS_CERTIFICATE=false` did not. Where
  the trust fails, as it partly does on Linux, Aspire prints a warning and
  carries on. The other two ways never touch a certificate.
- Telemetry lives in the dashboard's memory: restarting it loses everything.
- Three ways to run are three to keep working. The README describes each,
  and the two-terminal way stays the reference.

---

## 14. How this would scale

**Decision.** None of the steps below is built. The change this system
expects most is more airlines, and that one already costs a class and a line
(section 1). Every other step waits for a sign that it is needed, and each one
is an addition behind a seam that already exists, so taking it undoes nothing.
In the order they would most likely come:

1. **Real airline integrations.** *Trigger: the first real airline.* Its
   provider class calls the airline's API and carries its own resilience:
   timeout, retries, circuit breaker, for example through the HTTP resilience
   handler that the service defaults template provides and that is left out
   today (section 13). The search service already isolates a provider that
   fails or is slow (section 1), so nothing outside the class changes.
2. **A database for bookings.** *Trigger: bookings must survive a restart.*
   PostgreSQL behind `IBookingRepository`: one adapter in Infrastructure and
   its registration. The use case and the domain stay as they are.
3. **More instances of the API.** *Trigger: more traffic than one process
   serves.* Once bookings are in the database, the API keeps nothing between
   requests, so copies of it run side by side behind a load balancer. A
   booking finds its offer by running the search again rather than reading it
   from memory (section 4), which is what allows this.
4. **Telemetry sent to a real backend.** *Trigger: the first deployment.* The
   spans and logs already exist. `OTEL_EXPORTER_OTLP_ENDPOINT` points at a
   collector instead of the dashboard, whose memory holds them today.
5. **Paged or streamed results.** *Trigger: hundreds of offers per search.*
   Section 6 describes the two steps and what would justify each.
6. **A gateway.** *Trigger: a second backend service.* YARP, a reverse proxy
   library for ASP.NET Core, in front of both. The frontend only knows the
   relative `/api`, so it does not change.
7. **Separate services.** *Trigger: teams that need to deploy apart, or parts
   with very different load.* Not before: a service per airline would turn
   the cheapest change in this system, adding an airline, into a new service,
   a contract, a gateway route and a deployment.

**Why none of it is built.** Each step costs something from the day it is
added: a dependency to keep current, a process or a container to run, more to
read. Until its trigger, it buys nothing. Only the seams that make each step
an addition are paid for today: the provider port, the booking repository
port, the relative `/api` and the service defaults.
