# SkyRoute Flight Search and Booking

A full-stack slice of a flight aggregator: search flights across several airline
providers, compare and sort the results, and book one.

> **Status:** a deliberately narrow vertical slice, not a complete product. See
> [Known limitations](#known-limitations) for what is out of scope and why.

## Table of contents

- [Setup and run](#setup-and-run)
- [Architecture decisions](#architecture-decisions)
- [How AI tools were used](#how-ai-tools-were-used)
- [Known limitations](#known-limitations)

## Setup and run

The commands are the same in bash, zsh and PowerShell.

### Prerequisites

- **.NET SDK 10**, any 10.0.x. `global.json` selects it even when a newer SDK
  is the machine default. Running `dotnet --version` from the repository root
  should print 10.0.something.
- **Node.js** 20.19 or later, 22.12 or later, or 24 and later, with npm.
- Nothing else: no global Angular CLI (the project uses its own local copy), no
  Docker, no database.

### Get the code

```bash
git clone <repository-url>
cd skyroute-flight-search
```

### Run the backend

From the repository root:

```bash
dotnet run --project backend/SkyRoute.Api
```

The API listens on <http://localhost:5080>. To check it on its own, open
<http://localhost:5080/api/status>: it returns a small JSON document. The
OpenAPI description is at <http://localhost:5080/openapi/v1.json>.

Two more endpoints to try in the browser:

- <http://localhost:5080/api/airports> lists the airports.
- <http://localhost:5080/api/flights/search?origin=EZE&destination=MAD&departureDate=2027-03-15&passengers=3&cabinClass=Economy>
  searches both airlines. The date must be between today and 365 days ahead,
  so change it if that one has passed.

`backend/SkyRoute.Api/SkyRoute.Api.http` has the same requests, and a couple
more, ready to send from Visual Studio, Rider, or VS Code with the REST Client
extension.

### Run the frontend

In a second terminal, from the repository root:

```bash
cd frontend
npm ci
npm start
```

Recent npm versions may warn during `npm ci` that the install script of
`msgpackr-extract` was not run. It is an optional native speed-up used by the
build tooling; everything works without it.

Open <http://localhost:4200>. The page shows the flight search form, with the
airports in the **From** and **To** lists. If it says "Backend unreachable",
the API from the previous step is not running.

To see it work, search from Buenos Aires (EZE) to Madrid (MAD) for 3
passengers on any date in the next year. Each result shows the total for the 3
passengers as its headline price, and the price per passenger below it. The
search is kept in the page address, so reloading the page repeats it.

Select a flight to book it. The booking page asks for a full name and a
**Passport Number** for each passenger, because the route crosses a border; a
domestic route, such as Buenos Aires to Córdoba (COR), asks for a **National
ID** instead. Confirming opens a page with the booking reference.

The Angular dev server forwards every request under `/api` to
`http://localhost:5080` (see `frontend/proxy.conf.json`), so the browser talks
to a single origin and the API needs no CORS configuration.

### Tests

Backend, from the repository root:

```bash
dotnet test
```

Frontend, from `frontend/`:

```bash
npm test -- --watch=false
```

Without `--watch=false` the frontend test runner stays open and re-runs on every
change.

### Ports

| What | URL | Set in |
|---|---|---|
| API | `http://localhost:5080` | `backend/SkyRoute.Api/Properties/launchSettings.json` |
| Frontend | `http://localhost:4200` | Angular dev server default |
| Proxy target | `http://localhost:5080` | `frontend/proxy.conf.json` |

If port 5080 is already in use, change it in both `launchSettings.json` and
`proxy.conf.json`.

## Architecture decisions

The reasoning behind each one is in [docs/architecture.md](docs/architecture.md).
The short version:

> TODO: five or six bullets, one sentence each. Written last.

## How AI tools were used

> TODO: prose, in the author's own words. What was delegated, what was reviewed
> and rejected, and which parts were written by hand and why.

## Known limitations

Anything left out goes here, with what would have been done instead.

- **Local development only.** The API serves plain HTTP, so nobody running it
  has to trust a development certificate. A deployment would terminate TLS at a
  reverse proxy or enable HTTPS in Kestrel.
- **The `/api` proxy exists only in the Angular dev server.** There is no
  production hosting setup: a deployment would serve the built frontend and the
  API from one origin, through a reverse proxy or by having the API serve the
  static files.
- **The airlines are simulations.** GlobalAir and BudgetWings generate their
  flights in memory from invented formulas: timetables, fares, cabin multipliers
  and speeds (see section 10 of the architecture document). The results are
  deterministic, so the same search always returns the same flights. A real
  airline would be a provider class calling that airline's API.
- **Direct flights only.** There are no connections, and every airline flies
  every route in every cabin, which a real low-cost airline would not.
- **One currency, no taxes or fees.** Every price is in US dollars. If taxes or
  fees were added, they would come after the BudgetWings discount, and its
  USD 29.99 floor would apply to the final price.
- **Simple resilience.** Every provider gets the same timeout (3 seconds,
  `FlightSearch:ProviderTimeout`), and there are no retries and no circuit
  breaker, because the simulated providers never fail. A real provider would
  carry its own retry policy inside its class, without changing the search
  service.
- **Time zones come from the operating system.** Airports use IANA time zones,
  resolved from the system's time zone data (ICU on Windows, tzdata on Linux and
  macOS). An outdated system could disagree with the current rules; the time
  zone tests would show it.
- **Eight airports.** The catalogue is a fixed dataset in code. A real system
  would load it from a data source: another adapter behind the same
  `IAirportCatalog` port, with nothing else changed.
- **The search form's date limits use the browser's calendar.** The server
  decides what "today" is at the origin airport, so near midnight the two can
  disagree by a day; the server's message then appears under the date. Sending
  each airport's time zone would let the browser compute the same date, at the
  cost of a larger contract.
- **The order of the results lives only in the page.** Reloading or sharing the
  link keeps the search but goes back to the lowest price first; the order could
  travel as one more query parameter that the search ignores. The browser can
  sort because a search returns every offer at once: with paged results, sorting
  would move to the API.
- **Bookings live in memory.** Restarting the API loses them. A database would
  be another adapter behind `IBookingRepository`, with nothing else changed.
- **A booking is not sent to the airline.** No seat is held and no ticket is
  issued. A real integration would add a booking method to the provider port,
  implemented inside each airline's class like its search.
- **No payment and no confirmation email.**
- **Anyone who knows a booking reference can read the booking**, travellers'
  names and document numbers included. There is no authentication and no limit
  on guesses. Masking the numbers on the page alone would change nothing, since
  the API returns them; a real system would fix it on the server, asking for
  something else the traveller knows, such as the surname, limiting attempts,
  and returning document numbers masked.
- **The document formats are simplifications** (section 5 of the architecture
  document). A passport number is 6 to 9 letters or digits with at least one
  letter, so all-digit passport numbers, which some countries issue, are
  rejected. A national ID number is 7 or 8 digits, the Argentine shape. There
  are no check digits and no rules per issuing country.
- **A booking runs the search again** to find the offer and its current price,
  so an airline that is down at that moment makes its offer unavailable.
- **Booking is not idempotent.** Two identical requests make two bookings. An
  idempotency key would make a retried request safe.
- **The email address is checked for its shape only**: something, an `@`,
  something, a dot, something. Nothing is sent to it.
- **A price that changes before booking is handled simply.** The booking page
  shows the server's message with both totals and fetches the offer again, and
  the passenger details typed so far are lost. The simulated airlines never
  change a price, so this path was kept to the minimum.
- **The frontend's API types are written by hand.** Each one names the C# record
  it mirrors. With a larger contract, they would be generated from the OpenAPI
  document so a renamed field fails the build.
