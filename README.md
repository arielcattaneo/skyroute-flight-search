# SkyRoute Flight Search and Booking

A full-stack slice of a flight aggregator: search flights across several airline
providers, compare and sort the results, and book one.

> **Status:** a deliberately narrow vertical slice, not a complete product. See
> [Trade-offs and known limitations](#trade-offs-and-known-limitations) for
> what is out of scope and why.

## Table of contents

- [Setup and run](#setup-and-run)
- [Architecture decisions](#architecture-decisions)
- [How AI tools were used](#how-ai-tools-were-used)
- [Trade-offs and known limitations](#trade-offs-and-known-limitations)

## Setup and run

There are three ways to run the system. They use the same ports, so run one
at a time.

| Way | Needs | Gives you |
|---|---|---|
| [In two terminals](#run-the-backend) | .NET SDK and Node.js | The API and the frontend. The reference way |
| [In one command, with Aspire](#run-everything-in-one-command-with-aspire) | .NET SDK and Node.js | The same, plus a dashboard with the API's logs, metrics and traces |
| [With Docker only](#run-everything-with-docker-only) | Docker | The same as Aspire, with nothing else installed |

The commands are the same in bash, zsh and PowerShell.

### Prerequisites

For the first two ways:

- **.NET SDK 10**, any 10.0.x. `global.json` selects it even when a newer SDK
  is the machine default. Running `dotnet --version` from the repository root
  should print 10.0.something.
- **Node.js** 20.19 or later, 22.12 or later, or 24 and later, with npm.
- Nothing else: no global Angular CLI (the project uses its own local copy), no
  Docker, no database.

For the Docker way, only **Docker** with Compose v2 (Docker Desktop, or Docker
Engine with the Compose plugin).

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

Recent npm versions may warn during `npm ci` that some packages' install
scripts were not run: `@parcel/watcher`, `esbuild`, `lmdb` and
`msgpackr-extract`, all used by the build tooling. They are optional
speed-ups or checks; the tests, the build and the dev server work without
them.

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

### Run everything in one command, with Aspire

An Aspire AppHost starts the API and the frontend together, and a dashboard
that shows the API's logs, metrics and traces. Install the frontend's packages
once, as for the dev server, then start the AppHost from the repository root:

```bash
cd frontend
npm ci
cd ..
dotnet run --project backend/SkyRoute.AppHost
```

The first run takes a few minutes: building the AppHost downloads Aspire's
command-line tools (about 400 MB, kept in an `.aspire` folder in your home
directory). Aspire also creates a development certificate on that first run
and asks your system to trust it, although nothing here uses HTTPS; if the
certificate cannot be trusted, Aspire prints a warning and carries on.

When everything is up, the console prints the dashboard's address with a
login token, `http://localhost:18888/login?t=...`; open that link. The
application is at <http://localhost:4200> and the API at
<http://localhost:5080>, as before.

To see the airlines being asked side by side, search for a flight, then open
**Traces** in the dashboard and pick the `GET api/flights/search` trace: under
"search flights" there is one span per airline, starting at the same moment.
**Structured logs** shows each search and each booking; no name, document
number or email address is ever logged.

Stop everything with Ctrl+C.

### Run everything with Docker only

From the repository root:

```bash
docker compose up --build
```

The first run builds two images and downloads their base images, which takes
a few minutes. Then:

- the application is at <http://localhost:4200>;
- the API is at <http://localhost:5080>, so the endpoints listed above work
  as written;
- the Aspire dashboard is at <http://localhost:18888>, without a login.

The frontend is the production build, served by nginx, which forwards `/api`
to the API, so the browser still talks to a single origin. Every port is bound
to `localhost` only.

Stop with Ctrl+C, then remove the containers with:

```bash
docker compose down
```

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
| API | `http://localhost:5080` | `backend/SkyRoute.Api/Properties/launchSettings.json`; `compose.yaml` with Docker |
| Frontend | `http://localhost:4200` | Angular dev server default; `compose.yaml` with Docker |
| Proxy target | `http://localhost:5080` | `frontend/proxy.conf.json`; with Docker, nginx forwards to the API container instead (`frontend/nginx.conf`) |
| Aspire dashboard | `http://localhost:18888` | `backend/SkyRoute.AppHost/Properties/launchSettings.json`; `compose.yaml` with Docker |

If port 5080 is already in use, change it in `launchSettings.json` and
`proxy.conf.json`, and in `compose.yaml` for Docker.

## Architecture decisions

The reasoning behind each one, with the alternatives considered and what it
costs, is in [docs/architecture.md](docs/architecture.md). The short version:

- **Each airline is an adapter behind one port** and owns both its search and
  its pricing rule, so adding an airline is one new class and one registration
  line; the `spike/third-provider` branch proves it with a third airline that
  touches nothing else
  ([section 1](docs/architecture.md#1-provider-abstraction-how-a-new-airline-is-onboarded)).
- **Money is `decimal` and is rounded in one place**: the price per passenger
  goes to whole cents, with half a cent rounded away from zero (0.125 becomes
  0.13), and the total is that price times the passengers, sent in a field of
  its own and shown as the headline, so the two figures on screen always agree
  ([sections 2](docs/architecture.md#2-where-pricing-lives-and-how-money-is-rounded)
  and [3](docs/architecture.md#3-per-passenger-price-versus-total-price)).
- **The route decides the travel document, on the server**: a passport for an
  international route and a national ID for a domestic one, judged from the
  server's own airport catalogue, while the booking form mirrors the rule only
  for its label and instant feedback
  ([section 5](docs/architecture.md#5-document-type-by-route-a-domain-rule-that-changes-the-ui)).
- **Results are sorted in the browser**, because a search returns every offer
  at once, so changing the order sends no request
  ([section 6](docs/architecture.md#6-why-sorting-happens-in-the-browser)).
- **A booking runs the search again** to find its offer by id and confirm the
  total the traveller saw, so the API holds no state between the two; bookings
  are kept in memory behind a repository port, under a six-character reference
  without the characters people misread
  ([section 4](docs/architecture.md#4-api-contract)).
- **The backend has four layers** (Domain, Application, Infrastructure, Api),
  with the dependency rule between them enforced by tests
  ([section 9](docs/architecture.md#9-solution-layout-and-local-development)).
- **Every airline call is traced**, as one span per airline under the search,
  and searches and bookings are logged without any personal data; Aspire and
  Docker Compose add a dashboard to see it, while running in two terminals
  stays the reference way
  ([section 13](docs/architecture.md#13-observability-and-three-ways-to-run-the-system)).

How the design would grow, step by step and with what would trigger each
step, is in
[section 14](docs/architecture.md#14-how-this-would-scale).

## How AI tools were used

I built this with Claude Code as the coding agent, and I wrote no code by hand.
My part was to decide, to set the rules, and to review. The rules the agent
works under are versioned, so anyone can read them: [AGENTS.md](AGENTS.md) and
the [clean-architecture skill](.claude/skills/clean-architecture/SKILL.md).
Both are written for any agent, not for one tool.

**Every step started with a plan, not with code.** The agent proposed a design,
with the options it saw, what each one costs and its recommendation, and then
waited. The decisions were mine, and some went against its first proposal.
After reading the first version of the backend in the IDE I did not like how it
was organised, and asked for a light clean architecture: the four projects it
has now, with the dependency rule between them, and no mediator, CQRS,
AutoMapper or generic repositories. I decided that an airline's pricing rule
lives in that airline's adapter, because a price is the airline's business. It also went the other way. At the start I wanted
microservices, a gateway and a database. The agent argued that the growth this
system expects is more airlines, which is a code extension point, and that
services would make adding one harder. We went through it item by item and I
kept the design small; section 14 of the architecture document is what remains
of that conversation.

**How I reviewed.** I read every change before it was committed and used the
running application, not only the tests. Expected prices were worked out by
hand in the plan, before the code computed them. A test that passed on its first run proved nothing
until I had seen it fail: for each one I asked for a deliberate break, such as
removing a check, reversing a sort or putting a type in the wrong layer, and
kept the test only once it went red.

**Using it myself found what the tests did not.** Trying the search screen on
my own, the airport names did not fit in their fields, so each field now takes
the width its content needs. Choosing the same airport as origin and
destination was answered with an error after the fact; now each list leaves out
the airport chosen in the other, so the mistake cannot be made. The server
still rejects such a search.

**What the agent got wrong, and how it was caught:**

- *Validation that passed its tests and still answered badly.* An invalid cabin
  class got two messages that contradict each other, "not valid" and "not
  provided". The test only checked that an error existed under the right key.
  Calling the running API showed it, and the test now demands exactly one
  message.
- *A price format that was right in the plan and wrong on screen.* The plan said
  Angular's currency pipe would print "USD 4,579.89"; in English it prints
  "USD4,579.89". A test asserting the exact string caught it, and formatting
  money became one function.
- *A test double with a race, green for two phases.* A deliberately slow fake
  airline reported its cancellation through a registration it could dispose too
  early. The test failed only under load, once more tests ran in parallel. It
  was reproduced on purpose and fixed, not dismissed as noise.

None of these was caught by trusting a green test. They were caught by using
the running system and by asserting exactly what a person would see.

## Trade-offs and known limitations

Every shortcut taken on purpose and everything left out goes here, with what
would be done instead.

- **Local development only.** The API serves plain HTTP, so nobody running it
  has to trust a development certificate. A deployment would terminate TLS at a
  reverse proxy or enable HTTPS in Kestrel.
- **No production hosting setup.** The `/api` proxy lives in the Angular dev
  server and, with Docker, in nginx, so the browser always sees one origin.
  Neither is a deployment: there is no TLS and no production configuration,
  and the Docker setup runs the API in Development.
- **Telemetry stays in a dashboard's memory.** With Aspire or Docker, the
  API's logs, metrics and traces go to the Aspire dashboard, which keeps them
  in memory: restarting it loses them, and nothing is sent anywhere else. The
  Docker dashboard asks for no login, which is acceptable only because its
  port is bound to `localhost`. A deployment would send the same telemetry to
  a real backend over OTLP (section 14 of the architecture document).
- **The Aspire way has a heavy first run.** Building the AppHost downloads
  Aspire's command-line tools, about 400 MB, which is why the AppHost stays
  out of the solution and `dotnet build` never pays for it. On a machine with
  no trusted development certificate, Aspire also creates one and asks the
  system to trust it, although everything here is plain HTTP; Aspire 17 has
  no switch that skips this when started with `dotnet run`, and where the
  trust fails it warns and carries on. The other two ways need neither.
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
  `IAirportCatalog` port, with nothing else changed. The API sends the whole
  catalogue and the form lists it in full, which works for eight; with
  thousands, the endpoint would take the text typed and return the first few
  matches.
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
- **Nothing is paged.** A search returns every offer at once and the page shows
  them all, which suits two airlines with a few flights each. Paging would not
  make a search cheaper, because every airline is asked for the whole day
  anyway. With hundreds of offers the page would show them in parts; only an
  answer too large to send would justify keeping searches on the server and
  paging there (section 6 of the architecture document).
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
- **No browser tests.** The frontend's tests render components in a simulated
  DOM, and the API tests run the API in memory. What only a real browser
  shows was checked by hand: the network panel staying quiet while the results
  are re-sorted, the document label changing with the route, the colour
  contrast. A few end-to-end tests, with Playwright for example, would cover
  those first (section 7 of the architecture document).
- **The architecture rules see only the compiled code.** ArchUnitNET reads the
  IL. Reading a `const` leaves no dependency in it, and neither does code in the
  top-level statements of `Program.cs`, which the library skips. An optimised
  build can drop a few more dependencies, so the rules are meant to run in
  Debug, the default of `dotnet test`. They pass in Release too, today.
- **The frontend's API types are written by hand.** Each one names the C# record
  it mirrors. With a larger contract, they would be generated from the OpenAPI
  document so a renamed field fails the build.
