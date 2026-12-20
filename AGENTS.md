# AGENTS.md

Instructions for AI coding agents and for anyone new to this repository.

## What this is

A full-stack **flight search and booking** slice: a traveller searches flights,
compares results aggregated from several airline providers, and books one. The
providers are mocked in the backend, each with its own pricing rules.

The scope is deliberately narrow: the goal is a small system that is
**correct, explainable and easy to extend**, not a complete product. Every
shortcut is deliberate and written down under "Trade-offs and known
limitations" in the README.

## Stack

| Layer | Choice | Why |
|---|---|---|
| Backend | ASP.NET Core on **.NET 10 (LTS)** | LTS, so anyone can run it without installing a preview SDK. Pinned in `global.json`. |
| Frontend | **Angular 21 (LTS)**, standalone components, signals | Same LTS reasoning. Angular 21 supports the installed Node 24. |
| Local orchestration | **Aspire 17** AppHost (optional) and **Docker Compose** | One command runs everything with a dashboard of logs, metrics and traces; Compose needs nothing but Docker. The AppHost stays out of `SkyRoute.slnx` on purpose: building it downloads the Aspire CLI bundle. |
| Tests | xUnit for the backend, with **ArchUnitNET** for the architecture rules; **Vitest** for the frontend (Angular 21's default, run through `ng test`). **Not Jasmine or Karma**: their APIs (`jasmine.*`, `spyOn`, `withContext`, `toBeTrue`) do not exist here; use Vitest's (`vi.fn`, `vi.spyOn`, `expect(value, message)`). | Pricing rules and route classification are pure functions, so they are cheap to test and they are where the correctness risk lives. |

**Do not use the globally installed Angular CLI.** It is version 17 and does not
support the installed Node 24. Always go through `npx @angular/cli@21`.

## How to run

See the README. Keep the README's run instructions true at all times: anyone who
clones this repository should be able to follow them literally.

## Architecture rules

These are the invariants. Breaking one is a bug even if the tests pass.

1. **Providers own their pricing. The aggregator owns none of it.**
   Each airline provider implements the same abstraction and contributes its own
   search and its own price calculation. The aggregator fans out, collects and
   normalises. Adding a provider must mean adding one class plus one
   registration, with **zero edits** to the aggregator, the controller or the
   frontend. A comparison on a provider's name or type anywhere outside that
   provider's own class means the design is wrong.
2. **Money is `decimal`, never `double` or `float`.**
   Rounding is explicit, happens in one documented place, and states its
   midpoint rule. No currency value is ever rounded by accident through
   formatting.
3. **Per-passenger price and total price are different values, and never share a
   variable, a field or a label.** The API returns both. The UI shows the total
   as the headline and the per-passenger figure as secondary.
4. **Domain rules that drive the UI live in one place and are enforced on the
   server too.** The document type for a booking (passport for international
   routes, national ID for domestic ones) is derived from the route, never from
   what the client claims. The frontend may mirror the rule for labels and
   instant feedback; it is never the authority.
5. **Result sorting is a frontend concern.** Changing the sort order must not
   produce a network request.
6. **The API contract is explicit.** Request and response models are named,
   nullable-aware and documented. No anonymous payload shapes.

## Working agreements

- **Keep both test suites green.** `dotnet test` after every backend change,
  `npm test -- --watch=false` from `frontend/` after every frontend change, not
  at the end.
- **One concern per commit**, imperative subject line, in English.
- **Write the decision down when you make it.** `docs/architecture.md` grows
  with the code, it is not written at the end. When a requirement turns out to
  be ambiguous, the interpretation chosen and the reason for it go there too.
- **No secrets and no personal data** in the repository, not even
  realistic-looking ones in fixtures.
- **No AI attribution in artifacts.** No `Co-Authored-By` trailers, no
  "generated with" badges, no comments marking a line as tool-produced. The
  authorship of this work belongs to its author; a compiler does not sign its
  output and neither does an agent. This is not secrecy: how AI tools were used
  is described openly, in the author's own words, in the README. An author's
  disclosure and a vendor signature are different things, and only the first
  belongs here.

## Definition of done, per feature

1. It works end to end in the running app, not only in tests.
2. The invariants above hold.
3. Any trade-off is in the README's "Trade-offs and known limitations".
