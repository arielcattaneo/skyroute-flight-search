# Architecture decisions

One section per decision: what was decided, what else was considered, and what it
costs. Written as the code is built, not afterwards.

Each section should make sense on its own, without reading the code first.

---

## 1. Provider abstraction: how a new airline is onboarded

**Decision.** _TODO_

**Alternatives considered.** _TODO_

**Cost.** _TODO_

---

## 2. Where pricing lives, and how money is rounded

**Decision.** _TODO_

The pricing rules:

| Provider | Rule |
|---|---|
| GlobalAir | base fare plus 15% fuel surcharge, final price rounded to 2 decimals |
| BudgetWings | base fare minus 10% promotional discount, applied to the base fare only, with a floor of USD 29.99 |

Ambiguities in those rules and how they were resolved: _TODO_

---

## 3. Per-passenger price versus total price

**Decision.** _TODO_

---

## 4. API contract

**Decision.** _TODO_

Endpoints: _TODO_

---

## 5. Document type by route: a domain rule that changes the UI

**Decision.** _TODO_

---

## 6. Why sorting happens in the browser

**Decision.** _TODO_

---

## 7. What is tested, and what is not

**Decision.** _TODO_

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
global.json              .NET SDK selection
SkyRoute.slnx            the .NET solution
backend/
  Directory.Build.props  settings shared by every .NET project
  SkyRoute.Api/          HTTP layer: controllers, request/response contracts, composition root
  SkyRoute.Domain/       domain rules; a plain class library with no ASP.NET reference
  SkyRoute.Tests/        xUnit: domain unit tests and API integration tests
frontend/                Angular application
```

- **The domain is its own project.** Pricing, route classification and the
  document-type rule are plain C#. In a library with no ASP.NET reference, the
  compiler stops them from depending on HTTP, and their unit tests run without
  a web host. Airline providers will live in `SkyRoute.Domain/Providers/` and be
  registered in `Program.cs`, so onboarding an airline means one new file and
  one registration line.
- **Two projects, not four.** There are no Application or Infrastructure
  layers, because there is nothing for them to isolate yet: no database and no
  external calls, since the providers are in-memory mocks. A layer is added when
  something real goes in it.
- **One test project**, with folders that mirror the projects (`Api/`,
  `Domain/`).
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
  server time). The root page shows it, which proves the whole chain works:
  browser, dev server, proxy, API and back.
- Generated scaffolding that nothing uses was removed: the template's sample
  endpoint and placeholder classes, the frontend's editor settings and its
  boilerplate README. Angular CLI analytics is disabled in `angular.json`, so
  the first `npm start` on a fresh clone does not stop at a prompt.

**Alternatives considered.**

- *A single backend project with folders.* Smaller, but the boundary between
  domain and HTTP would only be a convention.
- *More layers, or separate services.* That would mean boundaries with nothing
  to put in them. Separate services would also make onboarding an airline
  harder, not easier: a new service, contract and route instead of a class and
  a line.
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
- One more project to read than a single-project layout.
