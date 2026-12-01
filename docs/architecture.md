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
