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

Open <http://localhost:4200>. The page should say
**"Connected to SkyRoute API (Development)"**, with the server time. If it says
"Backend unreachable", the API from the previous step is not running.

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
