# Cookbook — v1 Tickets

Sequential vertical slices. After each ticket the app builds, passes its tests and runs. § references point to [SPEC.md](SPEC.md).

**Global Done Criteria (every ticket):** run from `Cookbook/`, `dotnet build -warnaserror` and `dotnet test` pass with zero warnings. The Core-boundary test passes. No test touches the network. No outbound HTTP other than `GeminiRecipeParser` (§2.3). No secrets or DB files committed.

---

## Ticket 1 — Walking Skeleton & End-to-End Tracer Bullet

**Scope**
- `Cookbook.slnx` with `src/Cookbook.Core`, `src/Cookbook.Infrastructure`, `src/Cookbook.Web`, `tests/Cookbook.Tests`. References Web → Infrastructure → Core; Tests → all three (§2.2–2.3).
- `Directory.Build.props`, `Directory.Packages.props` (pinned versions), `dotnet-tools.json` (dotnet-ef), `Cookbook/.gitignore` (§2.6).
- Core: `Recipe` entity with only `Id`, `Title`, `CreatedAt`, `UpdatedAt`. Infrastructure: `CookbookDbContext`, Fluent mapping, initial migration.
- Web: MVC wiring with a global antiforgery filter. `Database.MigrateAsync()` runs on startup before serving. The connection string comes from config, with the data directory auto-created. `Urls` = `http://localhost:5180`. Console logging levels per §2.7. `TimeProvider.System` registered.
- `GET /health` (§6.2). `GET /` lists recipe titles, newest first, with the empty state "No recipes yet. Paste one." The layout includes vendored HTMX, the antiforgery meta tag and the nav (§6.6). The nav targets may 404 until later tickets.
- Tests: a `WebApplicationFactory` fixture on SQLite in-memory (shared open connection) with migrations applied.

**Done Criteria**
- [ ] `Health_ReturnsHealthy`: `GET /health` → 200 and the body contains `Healthy`.
- [ ] `Index_ShowsSeededRecipe`: seed one recipe; `GET /` → 200 and the HTML contains its title.
- [ ] `Index_EmptyState`: no recipes → the HTML contains "No recipes yet.".
- [ ] `Index_NewestFirst`: two seeded recipes appear in descending `CreatedAt` order.
- [ ] `Startup_AppliesMigrations`: `__EFMigrationsHistory` contains the initial migration.
- [ ] `Core_HasNoForbiddenReferences`: the Core assembly references no `Cookbook.*`, `Microsoft.EntityFrameworkCore*`, `Microsoft.AspNetCore*` or `System.Net.Http`, and `Cookbook.Core.csproj` has no `PackageReference`/`ProjectReference`.
- [ ] Manual: `dotnet run --project src/Cookbook.Web` creates `data/cookbook.db`, and `http://localhost:5180/health` returns 200.

---

## Ticket 2 — Recipe Model, Normalizers, Manual Editor & Details

**Scope**
- Core: the full model (§3.2) with `Ingredient`, `Step`, `RecipeTag`. `UnitNormalizer`, `QuantityText`, `TagNormalizer`, `TitleKey`, `SearchText` (§4). Recipe validation (§3.3).
- Infrastructure: the remaining `Recipes` columns plus `Ingredients`, `Steps`, `RecipeTags` in a new migration (cascade deletes, indexes). `RecipeStore.CreateAsync` sets `TitleKey`, `SearchText` and the timestamps.
- Web: `GET /recipes/new`, `POST /recipes` (create only, no duplicate warning yet), `GET /recipes/{id}` (§6.7), `GET /editor/ingredient-row`, `GET /editor/step-row`. The editor (§6.4) has dynamic rows, keyed list binding and 422 re-render. The list (§6.3) gains tags, total time and servings per row.

**Done Criteria**
- [ ] Unit `[Theory]` tests for every §4.1 canonical code, with at least one English and one Bulgarian synonym each (`ч.л.` → `tsp`, `с. л.` → `tbsp`, `гр` → `g`, `бр.` → `pcs`, `Tablespoons` → `tbsp`), an unknown unit kept verbatim (`handful`), and blank → null.
- [ ] `QuantityText.Parse` accepts `2`, `0,5`, `1/2`, `1 1/2`, `½`, `1½`, `1-2`, `1 – 2`, `1/2-1`, and blank → (null, null). It rejects `-1`, `1/0`, `abc`, `2-1`, `1-2-3`. `1/3` → 0.333. `Format` gives `1.5`, `1–2`, and `""` for (null, null).
- [ ] `TagNormalizer`: `" Grill,  BBQ ,grill, Скара "` → `["grill", "bbq", "скара"]`. `TitleKey`: `"  Пиле  на СКАРА "` → `"пиле на скара"`.
- [ ] Create: a valid POST → 303 `/recipes/{id}`; the stored recipe has its ingredients and steps in posted order, normalized units and tags, `SearchText` and `TitleKey` set, and `SourceText` null.
- [ ] Blank rows are dropped, and rows posted with gaps in their keys keep their posted order.
- [ ] Each §3.3 rule rejects with 422 and no row created: missing title, zero ingredients, zero steps, ingredient without name, bad quantity, step without text, servings 0, minutes > 10080, 21 tags, title of 201 chars. The re-rendered form keeps the typed values.
- [ ] A POST without an antiforgery token → 400.
- [ ] Details shows grouped ingredients with formatted quantities, numbered steps with section headers, `1 h 30 min`-style times and tags linking to `/?tag=`. Unknown id → 404.
- [ ] `GET /editor/ingredient-row` returns a single row partial (no `<html>`) with a fresh row key.
- [ ] Deleting a recipe through the DbContext cascades to its ingredients, steps and tags (store test).

---

## Ticket 3 — Paste Flow over the Parser Seam

No real AI call yet: production registers only `UnconfiguredRecipeParser`.

**Scope**
- Core: `IRecipeParser`, `ParseResult`, `ParseFailureKind`, `ParsedRecipe`, `ParsedIngredient`, `ParsedStep` (§5.1). Mapping `ParsedRecipe` → editor model (§6.4 prefill).
- Infrastructure: `UnconfiguredRecipeParser` (§5.2).
- Web: `GET /paste`, `POST /paste`, `POST /paste/pick`, `POST /paste/manual` (§6.2, §6.5). The source text is carried through the editor and stored on create.
- Tests: a configurable `FakeRecipeParser` that the web factory always registers.

**Done Criteria**
- [ ] One parsed recipe → 200 editor prefilled with title, ingredient rows (with normalized units and formatted quantities), step rows, tags, and `sourceText` as a hidden field and a read-only panel.
- [ ] Saving that editor stores `SourceText` verbatim, including leading chat noise and line breaks.
- [ ] Two parsed recipes → a picker listing both titles. Picking the second → an editor with the second's data.
- [ ] `/paste/pick` with invalid candidate JSON → 400.
- [ ] `NotARecipe` → 422, the message, and the paste preserved in the textarea.
- [ ] Each failure kind gives its §6.5 status code and message, keeps the paste, and offers "Enter manually". `/paste/manual` → an empty editor carrying the paste.
- [ ] Empty paste or one over 20000 chars → 422, and the parser is not called.
- [ ] A parsed recipe with invalid data (servings 0, an ingredient without name) prefills the editor, and saving it gives 422 with those errors.
- [ ] With no `Gemini:ApiKey`, `GET /paste` shows the not-configured notice and production resolves `UnconfiguredRecipeParser`.
- [ ] `Tests_ParserIsAlwaysTheFake`: the web factory's resolved `IRecipeParser` is the fake.

---

## Ticket 4 — Gemini Recipe Parser

**Scope**
- Infrastructure: `GeminiOptions`, `GeminiRecipeParser` (§5.3) using a typed `HttpClient`, the prompt (§5.4) and the response schema (§5.5). Registered when `Gemini:ApiKey` is set (§5.2).
- Web: the user-secrets id in the Web csproj; the `Gemini:*` defaults in `appsettings.json` (no key). Parse logging per §2.7.

**Done Criteria** (all with a fake `HttpMessageHandler`; no network)
- [ ] The request is a POST to `{BaseUrl}models/{Model}:generateContent`. The key is in the `x-goog-api-key` header and nowhere in the URL. The body has `responseMimeType: application/json`, a `responseSchema` whose root requires `recipes`, `temperature: 0`, the system instruction, and the paste as the user part.
- [ ] A canned success response with one recipe → `Success` with fields mapped (decimals, ranges, nulls, groups, sections, tags).
- [ ] `{"recipes": []}` → `NotARecipe`.
- [ ] Invalid JSON, then valid JSON → `Success` after exactly 2 calls. Invalid twice → `Failure(InvalidResponse)` after exactly 2 calls. `finishReason: SAFETY` counts as invalid.
- [ ] 429 → `QuotaExceeded`; 400/403 → `Rejected`; 500/503 → `Unavailable`; a handler that throws `HttpRequestException` → `Unavailable`; exceeding `TimeoutSeconds` → `Unavailable`. Each of these makes exactly 1 call.
- [ ] Caller cancellation throws `OperationCanceledException`.
- [ ] DI: with `Gemini:ApiKey` set, `IRecipeParser` resolves to `GeminiRecipeParser`; when it is blank, `UnconfiguredRecipeParser`.
- [ ] The committed `appsettings*.json` contain no `ApiKey` value.
- [ ] Manual (needs the owner's key, so it is skipped and noted if no key is configured): pasting a real Copilot recipe gives a correct editor.

---

## Ticket 5 — Edit, Delete & Duplicate Warning

**Scope**
- Web: `GET /recipes/{id}/edit`, `POST /recipes/{id}`, `GET /recipes/{id}/delete`, `POST /recipes/{id}/delete` (§6.2). The duplicate warning applies on create and on an update that changes the title (§6.4).
- Infrastructure: `RecipeStore.UpdateAsync` (children replaced, `UpdatedAt` set, `CreatedAt` and `SourceText` kept) and `DeleteAsync`.

**Done Criteria**
- [ ] The edit form shows the stored values. A valid update → 303 `/recipes/{id}`, with children replaced (no orphan rows left), `UpdatedAt` advanced (fake time) and `CreatedAt` unchanged.
- [ ] An update cannot change `SourceText`, even if the form posts one.
- [ ] Update validation errors → 422 and no change stored.
- [ ] Delete confirmation page shows the title. POST delete → 303 `/`, and the recipe and its children are gone. Unknown id → 404 on every route.
- [ ] Duplicate: creating "Пиле на скара" when "пиле на  СКАРА" exists → 422 with a warning linking to the existing recipe, and nothing saved. Resubmitting with `confirmDuplicate=true` → saved (2 recipes).
- [ ] Updating a recipe without changing its title gives no warning, even when another recipe shares its title. Renaming to an existing title gives the warning.

---

## Ticket 6 — Search, Tag Filter & README

**Scope**
- Web: `q` and `tag` filtering on `GET /` (§4.5, §6.3); HTMX live search returning the `_RecipeList` partial; tag chips with counts; the "No recipes match." empty state.
- `Cookbook/README.md`: setup (user-secrets key, getting a free key in AI Studio, verifying the model id), run, LAN opt-in with its warning, build and test, data location and backup (copy the `.db` file), the free-tier data-use note.

**Done Criteria**
- [ ] `q` matches title, ingredient name and tag, ignoring case for Latin **and Cyrillic** (`ПИЛЕ` finds "пиле на скара"). It does not match step or description text.
- [ ] `q` containing `%` or `_` is matched literally.
- [ ] `tag=скара` returns only recipes with that tag. `q` + `tag` combine with AND.
- [ ] Tag chips list every tag with the correct count, sorted by name.
- [ ] An HX `GET /?q=…` returns the partial (no `<html>`). A non-HX request returns the full page.
- [ ] Filters with no hits → "No recipes match."; an empty DB → "No recipes yet. Paste one."
- [ ] The README covers every item in Scope, and `git status` shows no `.db` files tracked.

---

## Ticket 7 — Single-Password Authentication

**Scope**
- Web: optional single-owner-password authentication (§6.8) with cookie auth, a runtime fallback authorization policy, `GET/POST /login`, `POST /logout`, a fixed-window rate limiter on `POST /login`, `X-Forwarded-Proto` handling, and a Log out button in the nav. `/health` is anonymous.
- Docker: compose maps `COOKBOOK_PASSWORD` to `Auth__Password` and refuses to start without it. `.env.example` gains the variable.
- README: how to set the password (user-secrets and `.env`), and exposing the app through a reverse proxy with HTTPS (the nginx `proxy_pass http://host.docker.internal:5180` example).

**Done Criteria**
- [ ] With no `Auth:Password`, every existing test still passes unchanged, and `/login` gives 303 to `/`.
- [ ] With a password set: anonymous `GET /` → 302 to `/login?ReturnUrl=%2F`; an anonymous HX `GET /?q=x` → 401 with `HX-Redirect: /login`; anonymous `GET /health` → 200; static files (`/css/site.css`) → 200.
- [ ] A wrong or blank password → 401 with "Wrong password." and no auth cookie. The correct password → 303 to a local `returnUrl` and sets an HttpOnly `Cookbook.Auth` cookie with SameSite=Lax. With that cookie `GET /` → 200.
- [ ] An absolute `returnUrl` (`https://evil.example/`) → 303 to `/`, not off-site.
- [ ] The 6th `POST /login` within a minute → 429 with "Too many attempts".
- [ ] A login request with `X-Forwarded-Proto: https` gets a `Secure` cookie; plain HTTP does not.
- [ ] `POST /logout` → 303 `/login`, and the next `GET /` is anonymous again (302).
- [ ] `POST /login` without an antiforgery token → 400.
- [ ] The password never appears in logs (a ListLogger captures a full login round-trip).
- [ ] Manual: `docker compose up` without `COOKBOOK_PASSWORD` fails with a clear message; with it, the site asks for the password.

---

## Ticket 8 — Username, Hashed Password & Security Hardening

**Scope**
- Web: replace `Auth:Password` with `Auth:Username` + `Auth:PasswordHash` (Identity `PasswordHasher`, no new package), `Auth:Required`, fail-fast validation, enumeration-safe login with failure logging, the session fingerprint over username + hash (§6.8). The `hash-password` command (§6.9).
- Hardening: security headers and CSP; `wwwroot/js/site.js` replaces the inline script and the `hx-on` attributes; the `htmx-config` meta tag; no `Server` header; a 1 MB request-body cap (§6.8).
- Docker/README: `.env` gets `COOKBOOK_USERNAME` and `COOKBOOK_PASSWORD_HASH`, compose sets `Auth__Required=true`, and the README documents generating the hash locally and in Docker.

**Done Criteria**
- [ ] Ticket 7 behaviours still hold with username + hash: challenges, anonymous health/static/login, local-only `returnUrl`, rate limit, Secure cookie behind `X-Forwarded-Proto`, logout, antiforgery, session invalidation (now on username or hash change).
- [ ] Wrong username, wrong password, blank fields → 401 "Wrong username or password.", with no cookie; the posted username is re-rendered and the password is not. The username matches case-insensitively and trimmed.
- [ ] Each failed sign-in logs a `Warning` with the username (truncated to 64) and never the password. A full round-trip never logs the password or the hash.
- [ ] Startup throws for: username without a hash, a hash without a username, an invalid hash, and `Auth:Required=true` with authentication off.
- [ ] `hash-password` turns stdin input into a hash that `PasswordHasher` verifies. Under 12 characters or blank → exit 1. The server does not start.
- [ ] Every response (including `/login` and `/health`) carries the §6.8 headers; HSTS only on HTTPS; no `Server` header.
- [ ] No view contains `<script>` without `src`, a `style=` attribute or `hx-on`. The layout has the `htmx-config` meta tag with `includeIndicatorStyles: false` and `allowEval: false`.
- [ ] A body over 1 MB is rejected (413).
- [ ] Manual: in Docker, `docker compose run --rm cookbook hash-password` produces a hash. The container refuses to start without credentials. With them, sign-in works, and the browser shows no CSP violations while pasting, adding/removing rows and live search.

---

## Ticket 9 — Bootstrap Styling & Mobile Layout

**Scope**
- Replace Pico with vendored Bootstrap 5.3 CSS (§2.1, §6.6). Convert every view to Bootstrap classes, keeping element names, attributes and order that the tests rely on. Rewrite `site.css` for the app's own classes. `site.js` gains the dark-mode switch, and row removal uses `.editor-row`.
- No Bootstrap JS, no new endpoints, no behaviour change.

**Done Criteria**
- [ ] Every existing test passes **unchanged**.
- [ ] The layout links `/lib/bootstrap/bootstrap.min.css` and not Pico; `wwwroot/lib/pico` is gone; no Bootstrap JS is referenced.
- [ ] The CSP and view-hygiene tests still pass (no inline scripts or styles).
- [ ] `site.js` sets `data-bs-theme` from `prefers-color-scheme`.
- [ ] Manual: headless-browser screenshots at 375 px (list, editor, details, paste, login) show no horizontal overflow and readable, stacked forms; a desktop-width editor shows ingredient rows on one line.

---

## Ticket 10 — Show/Hide Tags Setting

**Scope**
- Core: an `AppSetting` entity (`Key`, `Value`). Infrastructure: the `Settings` table in a new migration and a `SettingsStore` with `GetShowTagsAsync` / `SetShowTagsAsync` (§3.2).
- Web: `GET/POST /settings` with a "Show tags" checkbox, and a Settings link in the nav. The list (full page and HTMX partial) and the details page honour the setting (§6.3, §6.10). The editor is unchanged and always shows Tags.

**Done Criteria**
- [ ] Default (no row): `GET /` shows no tag badges and no tag chips. `GET /?tag=x` lists every recipe and shows no active-tag badge. The details page shows no tags. The HX partial shows no tags.
- [ ] `q` still finds a recipe by its tag text while tags are hidden.
- [ ] After `POST /settings` with `showTags=true` (→ 303 `/settings`), tags, chips, the `tag` filter and details tags all behave as in Ticket 6. `POST /settings` without `showTags` hides them again.
- [ ] `GET /settings` reflects the saved value (the checkbox is `checked` only when on); `POST /settings` without an antiforgery token → 400.
- [ ] The editor (new, edit, paste-pick) shows the Tags field and saves tags while tags are hidden.
- [ ] The migration creates `Settings`; earlier tests that assert visible tags set `ShowTags` on in their setup, with no assertion changed.

---

## Ticket 11 — Public Read-Only Share Links

**Scope**
- Core: `Recipe.ShareToken` (`string?`). Infrastructure: the column with a unique index in a new migration; `RecipeStore.GetOrCreateShareTokenAsync(id)` (CSPRNG token, §6.11) and `FindByShareTokenAsync(token)`. Updating a recipe keeps its token.
- Web: `POST /recipes/{id}/share`; the Share section on the details page; `GET /s/{token}` with its own minimal layout, exempt from authentication (§6.8, §6.11). `site.js` fills the absolute URL and handles Copy.

**Done Criteria**
- [ ] A new recipe has no token; its details page shows "Share" and the "cannot be revoked" note, and no `/s/` link.
- [ ] `POST /recipes/{id}/share` → 303 `/recipes/{id}`; the details page then shows the `/s/{token}` link. Posting again keeps the same token. Without an antiforgery token → 400. Unknown id → 404.
- [ ] Tokens are 22 base64url characters and differ between recipes; editing a shared recipe keeps its token and the public page shows the edited content.
- [ ] With authentication **on** and no cookie: `GET /s/{token}` → 200 (no redirect); `POST /recipes/{id}/share` → 302 to `/login`.
- [ ] The public page shows title, ingredients, steps and notes, and does **not** contain the source text, timestamps, Edit/Delete/Share, nav links, "Log out", a `<form>` or `__RequestVerificationToken`. Tags appear (as plain text, not links) only when Show tags is on.
- [ ] The public response has `X-Robots-Tag: noindex, nofollow` and the §6.8 security headers (CSP included).
- [ ] Unknown, malformed, and different-case tokens → 404; after the recipe is deleted, its old link → 404.
- [ ] View-hygiene tests still pass (no inline scripts or styles in the new views).

---

## Ticket 12 — Bulgarian UI

**Scope**
- Core: `UnitNormalizer.Display` and the new `oz`/`lb` Bulgarian synonyms (§4.1); Bulgarian `Durations.Format` and `RecipeValidator` messages (§6.12).
- Infrastructure: Bulgarian parser failure messages (§5.3, §6.12). The Gemini prompt and logs are unchanged.
- Web: every view, both layouts (`lang="bg"`), controller/auth messages and `site.js` text in Bulgarian, per the §6.12 table. Units are shown with `Display` on the details and public pages and in the editor (saved recipe and parsed prefill).
- No new routes, settings, schema or localization framework.

**Done Criteria**
- [ ] `UnitNormalizer.Display` gives the §4.1 display form for every canonical code and returns unknown units unchanged; `Normalize(Display(c)) == c` for every code (`[Theory]`).
- [ ] `Durations.Format`: `0 мин`, `45 мин`, `2 ч`, `1 ч 30 мин`.
- [ ] Details and public pages show e.g. `1.5 с.л. зехтин`, `Порции: 4`, `Подготовка 15 мин`, and the headings `Съставки`, `Стъпки`, `Бележки`.
- [ ] Editing a saved recipe shows `с.л.` in the Unit field; saving it unchanged stores `tbsp`. A parsed prefill with unit `tsp` shows `ч.л.`.
- [ ] Every validation, paste, parser, login and rate-limit message is the §6.12 Bulgarian text; existing tests assert the Bulgarian strings (only the expected text changes, never the status codes or the structure checked).
- [ ] Both layouts render `<html lang="bg"`; the nav shows `Рецепти`, `Постави рецепта`, `Добави ръчно`, `Настройки` (and `Изход` when signed in).
- [ ] A test scans every view for none of the §6.12 English UI words (e.g. `>Save<`, `>Delete<`, `Ingredients`, `placeholder="Search`) so no English label is left behind.
- [ ] `hash-password` output, log messages and the Gemini prompt are unchanged (their existing tests pass unmodified).
