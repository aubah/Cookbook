# Cookbook

Single-user, local .NET 10 app. Paste a recipe (e.g. from a Copilot chat). The Gemini API parses it into a structured recipe, and the owner reviews and saves it to SQLite.

## Source of truth

- **[SPEC.md](SPEC.md) is authoritative.** If code and spec disagree, the spec wins. Change the spec first, then the code.
- **[TICKETS.md](TICKETS.md) is the work plan.** Implement tickets in order. A ticket is done only when every Done Criterion passes.
- Anything in SPEC §7 (Explicit Anti-Goals) must not be built, stubbed or "prepared".

## Mandatory verification (run from `Cookbook/`, both must pass before every commit)

```bash
dotnet build -warnaserror
dotnet test
```

Zero warnings. Never suppress analyzers, skip tests or weaken assertions to get green.

## Project boundaries

- Dependency direction: **Web → Infrastructure → Core**. Tests may reference all three.
- `Cookbook.Core` has **zero** package or project references (no EF Core, ASP.NET Core, `System.Net.Http`). Pure logic, entities and interfaces only.
- Time comes from an injected `TimeProvider` (or a parameter); never `DateTime.Now` / `UtcNow` / `DateTimeOffset.UtcNow`.
- **The only outbound HTTP is `GeminiRecipeParser`** calling `Gemini:BaseUrl`. Never fetch recipe URLs or anything else.
- **Tests never touch the network.** The Gemini client is tested with a fake `HttpMessageHandler`; the web factory always registers a fake `IRecipeParser`.
- AI output is untrusted: it only prefills the editor and is never saved without the editor's validation.

## Conventions

- Successful POST → 303 (PRG); validation failure → 422 re-render; every POST is antiforgery-protected.
- HTMX only for editor add-row and live search.
- Store timestamps in UTC; display in `Ui:TimeZone` (Europe/Sofia).
- Schema changes go through EF Core migrations (auto-applied on startup).
- Tests: xUnit v3 + Shouldly.
- Never log pasted text or AI responses above `Debug`; never log the API key.

## Data hygiene

- Never commit `*.db`, `data/`, `.env`, a Gemini API key or the `Auth:PasswordHash`. Secrets live only in `dotnet user-secrets` (local runs) or the gitignored `.env` (Docker); `.env.example` is the only committed env file and stays empty. Never log the password or its hash.
- No inline scripts, inline styles or `hx-on` in views: the CSP forbids them (SPEC §6.8). Page JS goes in `wwwroot/js/site.js`.
