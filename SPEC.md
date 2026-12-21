# Cookbook — Specification (v1)

Status: **Approved for implementation.** This document is the source of truth, derived from the settled decisions log (D1–D31). Any behaviour change requires a change here first.

Sections: 1 Overview · 2 Architecture & Solution Layout · 3 Domain Model & SQLite Schema · 4 Normalization Rules · 5 Recipe Parser Seam & Gemini Client · 6 MVC Endpoints & UI · 7 Explicit Anti-Goals

---

## 1. Overview

### 1.1 Problem

The owner gets recipes in AI chat conversations (e.g. Copilot). The answers are unstructured markdown mixed with chat noise. Cookbook turns a pasted answer into a structured recipe (ingredients, steps, times, tags), lets the owner correct it, and keeps it in a local, searchable collection.

### 1.2 Users

A single user (the owner), on their own machine. No accounts, no login (D1).

Anyone who has a recipe's share link can read that one recipe, without signing in (§6.11). They cannot see or change anything else.

### 1.3 Primary workflow

1. The owner opens **Paste recipe** and pastes the text (D11).
2. The AI parser extracts zero, one or several recipes. Chat noise is stripped (D13).
3. With one recipe, the **editor** opens prefilled. With several, the owner picks one first. With none, the page says "This doesn't look like a recipe" (D20).
4. The owner corrects anything wrong and saves. **Nothing is saved without this review** (D3).
5. Later, the owner browses, searches, views, edits or deletes recipes (D2, D30).

Recipes can also be entered by hand, with the same editor. That is also the fallback whenever parsing fails (D19).

### 1.4 Success criteria

- A typical Copilot recipe answer is parsed into a correct recipe in under 30 seconds and needs at most minor edits (D5).
- A pasted text is never lost. Every failure page still holds the paste and offers retry and manual entry (D19).
- Recipes keep their source language (Bulgarian, English, mixed). Nothing is translated (D12).

### 1.5 Decision note

D27 chose Blazor Server. The owner then asked to follow the JobFinder guidelines, so v1 uses **ASP.NET Core MVC + Razor views + vendored HTMX**, the JobFinder stack. Every page can then be tested in-process with `WebApplicationFactory`, without browser automation.

---

## 2. Architecture & Solution Layout

### 2.1 Stack

| Concern | Choice |
|---|---|
| Runtime | .NET 10 (`net10.0`, LTS), built with the installed SDK 11 (D28) |
| Web | ASP.NET Core **MVC** + Razor views + **HTMX** + **Bootstrap 5.3 CSS** (both vendored, no CDN, no JS/CSS build step; Bootstrap's JavaScript is not used) |
| Data | EF Core + SQLite; migrations applied automatically on startup (D7) |
| AI | Gemini API (free tier, Flash-Lite model) over REST with `HttpClient`; no SDK (D23, D25) |
| Time | `TimeProvider` (BCL); tests use `FakeTimeProvider` |
| Logging | Built-in console logging (D-logging, §2.7) |
| Tests | xUnit v3 + Shouldly (D9) |
| Hosting | Local only: `dotnet run` (D8), or the optional local Docker container (§6.6; added after v1 at the owner's request). |

### 2.2 Solution layout

```
Cookbook/
  Cookbook.slnx
  Directory.Build.props            # net10.0, Nullable, ImplicitUsings, TreatWarningsAsErrors, AnalysisLevel=latest-recommended, EnforceCodeStyleInBuild
  Directory.Packages.props         # central, pinned NuGet versions
  dotnet-tools.json                # dotnet-ef, pinned
  .gitignore
  README.md
  src/
    Cookbook.Core/                 # entities, ParsedRecipe/ParseResult, IRecipeParser, normalizers (§4)
    Cookbook.Infrastructure/       # CookbookDbContext, Fluent mappings, migrations, RecipeStore, GeminiRecipeParser
    Cookbook.Web/                  # MVC controllers/views, editor model binding, Program.cs
  tests/
    Cookbook.Tests/                # xUnit + Shouldly
```

### 2.3 Project boundaries (enforced)

- Dependency direction: **Web → Infrastructure → Core**. Tests may reference all three.
- `Cookbook.Core` has **zero** `PackageReference` and `ProjectReference` entries. It never references EF Core, ASP.NET Core or `System.Net.Http`. A test asserts this on the Core assembly and csproj.
- Core logic is pure: no I/O, no `DateTime.Now`/`UtcNow`/`DateTimeOffset.UtcNow`. Time comes from an injected `TimeProvider` (Infrastructure/Web) or a parameter.
- **The only outbound HTTP** is `GeminiRecipeParser` calling `Gemini:BaseUrl` (default `https://generativelanguage.googleapis.com/v1beta/`). Nothing else makes network calls. The app never fetches recipe URLs.
- **Tests never touch the network.** The Gemini client is tested through a fake `HttpMessageHandler`. The web factory always replaces `IRecipeParser` with a fake.

### 2.4 Build settings & verification

Run from `Cookbook/`. Both are mandatory before every commit:

```bash
dotnet build -warnaserror
dotnet test
```

### 2.5 Test strategy (xUnit + Shouldly)

| Area | Kind | Must cover |
|---|---|---|
| Normalizers (§4) | Unit (`[Theory]`) | Units incl. Bulgarian abbreviations; quantity parsing/formatting; tags; title key; search text |
| Gemini client (§5.3) | Unit with fake `HttpMessageHandler` | Request shape; each status → result mapping; retry-once on invalid JSON; timeout |
| Recipe store | Integration, SQLite in-memory | Create, update (children replaced), delete cascade, search, duplicate lookup |
| Web | Integration (`WebApplicationFactory` + fake parser) | Every route in §6.2; validation 422; PRG 303; antiforgery 400 |
| Architecture | Reflection | Core boundary; parser in tests is always the fake |

No browser/UI automation tests.

### 2.6 Configuration & secrets

| Key | Default | Source |
|---|---|---|
| `ConnectionStrings:Cookbook` | `Data Source=data/cookbook.db` | appsettings (directory auto-created) |
| `Urls` | `http://localhost:5180` | appsettings / env. LAN opt-in: `http://0.0.0.0:5180` (§6.6) |
| `Gemini:ApiKey` | — (unset) | **`dotnet user-secrets`** locally; in Docker the `GEMINI_API_KEY` env var from the gitignored `Cookbook/.env` (compose maps it to `Gemini__ApiKey`). Never appsettings or any committed file (D10) |
| `Gemini:Model` | `gemini-3.1-flash-lite` | appsettings. Google retires models often, so it is config, not code. Verify it in AI Studio. |
| `Gemini:BaseUrl` | `https://generativelanguage.googleapis.com/v1beta/` | appsettings |
| `Gemini:TimeoutSeconds` | 60 | appsettings |
| `Ui:TimeZone` | `Europe/Sofia` | appsettings |
| `Auth:Username`, `Auth:PasswordHash` | — (unset = authentication off) | The single owner (§6.8). The hash comes from `hash-password` (§6.9). User-secrets locally; in Docker `COOKBOOK_USERNAME` / `COOKBOOK_PASSWORD_HASH` from the gitignored `.env`. Never committed. |
| `Auth:Required` | `false` | `true` makes startup fail while authentication is off. Docker sets it. |

Gitignored (`Cookbook/.gitignore`): `*.db`, `*.db-*`, `data/`, `bin/`, `obj/`, `TestResults/`, `.vs/`, `*.user`.

**Data use (accepted risk, D23):** on the Gemini free tier Google may use the prompts to improve its products. Pasted recipes are not sensitive. Do not paste personal data.

### 2.7 Logging

- Console logging, `Information` by default. `Microsoft.AspNetCore` and `Microsoft.EntityFrameworkCore` at `Warning`.
- Pasted text and AI responses are logged **only at `Debug`**. The API key is never logged: it is sent in the `x-goog-api-key` header, never in the URL.
- Each parse logs one `Information` line: outcome, recipe count, duration, model.

---

## 3. Domain Model & SQLite Schema

### 3.1 Conventions

- Timestamps are UTC `DateTimeOffset`, persisted as ISO-8601 text. The UI shows them in `Ui:TimeZone`.
- Entity classes are plain POCOs in `Cookbook.Core` (no EF attributes). The Fluent mapping, `CookbookDbContext` and migrations live in Infrastructure.
- Child rows (ingredients, steps, tags) are owned by the recipe. They are **replaced as a whole** on every save and cascade-deleted with it.
- Hard delete only (D30). No soft delete, no history.

### 3.2 Tables

**`Recipes`**

| Column | Type | Notes |
|---|---|---|
| `Id` | INTEGER PK | |
| `Title` | TEXT NOT NULL | 1–200 chars after trim |
| `TitleKey` | TEXT NOT NULL | §4.4; indexed, **not unique** (duplicates allowed, D20) |
| `Description` | TEXT NULL | ≤ 2000 |
| `Servings` | INTEGER NULL | 1–1000 |
| `PrepMinutes` / `CookMinutes` / `TotalMinutes` | INTEGER NULL | 0–10080 each; stored as given, never computed |
| `Notes` | TEXT NULL | ≤ 4000 |
| `SourceText` | TEXT NULL | Original paste, verbatim (D14, D31). NULL for manual entries. ≤ 20000 |
| `SearchText` | TEXT NOT NULL | §4.5; recomputed on every save |
| `ShareToken` | TEXT NULL | §6.11. NULL until the owner first shares the recipe. **Unique** index. Once set, it never changes and is never cleared: editing keeps it, and only deleting the recipe removes it |
| `CreatedAt` / `UpdatedAt` | TEXT NOT NULL | `TimeProvider` |

**`Ingredients`**

| Column | Type | Notes |
|---|---|---|
| `Id` | INTEGER PK | |
| `RecipeId` | INTEGER NOT NULL FK → Recipes (cascade) | indexed |
| `Position` | INTEGER NOT NULL | 0-based order |
| `GroupName` | TEXT NULL | e.g. "For the sauce"; ≤ 100 |
| `Quantity` | TEXT NULL | `decimal`, ≥ 0, ≤ 3 decimals |
| `QuantityMax` | TEXT NULL | `decimal` for ranges ("1–2"); requires `Quantity` and `> Quantity` |
| `Unit` | TEXT NULL | §4.1; ≤ 30 |
| `Name` | TEXT NOT NULL | ≤ 200 |
| `Note` | TEXT NULL | "finely chopped", "to taste"; ≤ 200 |

**`Settings`** (app-wide preferences, one row per key)

| Column | Type | Notes |
|---|---|---|
| `Key` | TEXT PK | e.g. `ShowTags` |
| `Value` | TEXT NOT NULL | `ShowTags`: `true` / `false`; a missing row means `false` |

**`Steps`**

| Column | Type | Notes |
|---|---|---|
| `Id` | INTEGER PK | |
| `RecipeId` | INTEGER NOT NULL FK → Recipes (cascade) | indexed |
| `Position` | INTEGER NOT NULL | 0-based order |
| `Section` | TEXT NULL | Optional header shown before this step when it differs from the previous step's; ≤ 100 |
| `Text` | TEXT NOT NULL | ≤ 2000 |

**`RecipeTags`**

| Column | Type | Notes |
|---|---|---|
| `RecipeId` | INTEGER NOT NULL FK → Recipes (cascade) | PK part 1 |
| `Name` | TEXT NOT NULL | §4.3 normalized; PK part 2; indexed |

### 3.3 Validation (applied by the editor on save, §6.4)

- `Title` is required.
- At least **one ingredient** and **one step** after blank rows are dropped. A row is blank when every field in it is empty or whitespace.
- A non-blank ingredient row needs a `Name`. Its quantity text must parse (§4.2).
- A non-blank step row needs `Text`.
- Every length and range limit in §3.2 applies. Each violation is a field error. Nothing is truncated silently.
- At most 20 tags; each tag ≤ 40 chars after normalization.

---

## 4. Normalization Rules

All of these are pure functions in `Cookbook.Core`, fully unit-tested.

### 4.1 Units (`UnitNormalizer.Normalize(string?) → string?`)

Input: trim, collapse whitespace runs to one space, strip trailing `.` characters, and compare case-insensitively (invariant culture). Empty → `null`. Known synonyms map to a canonical code. **Unknown units are kept as given** (trimmed). There is no conversion between units (D18).

| Canonical | Synonyms (after the steps above) | Display (`UnitNormalizer.Display`) |
|---|---|---|
| `g` | g, gr, gram, grams, gramme, grammes, г, гр, грам, грама | г |
| `kg` | kg, kilo, kilos, kilogram, kilograms, кг, килограм, килограма | кг |
| `ml` | ml, milliliter, milliliters, millilitre, millilitres, мл | мл |
| `l` | l, liter, liters, litre, litres, л, литър, литра | л |
| `tsp` | tsp, teaspoon, teaspoons, ч.л, ч. л, чаена лъжичка, чаени лъжички, лъжичка, лъжички | ч.л. |
| `tbsp` | tbsp, tbs, tablespoon, tablespoons, с.л, с. л, супена лъжица, супени лъжици, лъжица, лъжици | с.л. |
| `cup` | cup, cups, ч.ч, ч. ч, чаша, чаши, чаена чаша, чаени чаши | ч.ч. |
| `pcs` | pc, pcs, piece, pieces, бр, брой, броя | бр. |
| `pinch` | pinch, pinches, щипка, щипки | щипка |
| `clove` | clove, cloves, скилидка, скилидки | скилидка |
| `oz` | oz, ounce, ounces, унция, унции | унция |
| `lb` | lb, lbs, pound, pounds, фунт, фунта | фунт |

**Display (Bulgarian UI, §6.12).** The database always stores the canonical code, and the Gemini prompt (§5.4) is unchanged. `UnitNormalizer.Display(string?) → string?` maps a canonical code to its Bulgarian display form and returns any other unit unchanged. Every place that shows a unit uses it: the details and public pages, and the editor's Unit field (for a saved recipe and for a parsed prefill). Every display form normalizes back to its code (`Normalize(Display(c)) == c`), so saving an untouched editor never changes the stored unit.

### 4.2 Quantities (`QuantityText.Parse` / `QuantityText.Format`)

`Parse(string?) → (decimal? Min, decimal? Max)` or a parse error. It accepts (after trimming):

- empty → `(null, null)`
- an integer or decimal, with `.` or `,` as the decimal separator: `2`, `0.5`, `0,5`
- a fraction `a/b` or a mixed number `n a/b`: `1/2`, `1 1/2`
- the Unicode vulgar fractions `½ ⅓ ⅔ ¼ ¾ ⅛`, alone or after an integer: `½`, `1½`, `1 ½`
- a range of any two of the above separated by `-`, `–` or `—`, with optional spaces: `1-2`, `1 – 2`, `1/2-1`

Rejected: negative numbers, zero denominators, letters, `Max ≤ Min`, more than one range separator. Values are rounded to 3 decimals (`MidpointRounding.AwayFromZero`), so `1/3` becomes `0.333`.

`Format(min, max)`: invariant culture, format `0.###`. A range is `min–max` with an en dash. `(null, null)` gives an empty string. `Format(Parse(x))` round-trips the canonical form.

### 4.3 Tags (`TagNormalizer`)

The editor input is comma-separated. Each tag is NFKC-normalized, lowercased (invariant), its whitespace runs collapsed and trimmed. Empty tags are dropped and duplicates removed, keeping the first occurrence's order.

### 4.4 Title key (`TitleKey.From(title)`)

NFKC → `ToLowerInvariant` → whitespace runs collapsed → trimmed. Used for the duplicate warning (§6.4).

### 4.5 Search text (`SearchText.Build(recipe)`)

Joins with `\n`: the title, every ingredient name and every tag, each passed through the §4.4 transform. A search for query `q` matches when `SearchText` contains the §4.4-normalized `q` (SQL `LIKE '%…%' ESCAPE '\'`, with `%`, `_` and `\` in `q` escaped). Because both sides are lowercased in .NET, matching ignores case for Cyrillic too; SQLite's `LIKE` ignores case only for ASCII.

---

## 5. Recipe Parser Seam & Gemini Client

### 5.1 Seam (Core)

```csharp
interface IRecipeParser
{
    bool IsConfigured { get; }
    Task<ParseResult> ParseAsync(string sourceText, CancellationToken ct);
}

abstract record ParseResult
{
    sealed record Success(IReadOnlyList<ParsedRecipe> Recipes) : ParseResult;   // Count ≥ 1
    sealed record NotARecipe : ParseResult;
    sealed record Failure(ParseFailureKind Kind, string Message) : ParseResult;
}

enum ParseFailureKind { NotConfigured, QuotaExceeded, Unavailable, Rejected, InvalidResponse }

record ParsedRecipe(
    string? Title, string? Description, int? Servings,
    int? PrepMinutes, int? CookMinutes, int? TotalMinutes,
    IReadOnlyList<ParsedIngredient> Ingredients,
    IReadOnlyList<ParsedStep> Steps,
    IReadOnlyList<string> Tags, string? Notes);

record ParsedIngredient(string? Group, decimal? Quantity, decimal? QuantityMax, string? Unit, string? Name, string? Note);
record ParsedStep(string? Section, string? Text);
```

`ParsedRecipe` is **untrusted**: any field may be missing or out of range. It is never saved directly. It only prefills the editor (§6.4), where the §3.3 validation applies. Prefilling runs `UnitNormalizer` on every unit and `TagNormalizer` on the tags.

### 5.2 Registration

- `Gemini:ApiKey` set → `GeminiRecipeParser` (`IsConfigured = true`).
- Unset or blank → `UnconfiguredRecipeParser` (`IsConfigured = false`), which always returns `Failure(NotConfigured, …)`. The app still starts, and manual entry works.

### 5.3 `GeminiRecipeParser` (Infrastructure)

**Request.** `POST {BaseUrl}models/{Model}:generateContent`, header `x-goog-api-key: {ApiKey}`, JSON body:

- `systemInstruction`: the §5.4 prompt.
- `contents`: one `user` part holding the pasted text.
- `generationConfig`: `temperature: 0`, `responseMimeType: "application/json"`, `responseSchema`: the §5.5 schema.

Each call is bounded by `Gemini:TimeoutSeconds`.

**Response mapping.**

| Outcome | Result |
|---|---|
| 200, `candidates[0].content.parts[0].text` deserializes to §5.5 with `recipes` present | `recipes` empty → `NotARecipe`; otherwise `Success` |
| 200 but no candidate/text, `finishReason` ≠ `STOP`, invalid JSON, or `recipes` missing | **Retry once** (same request). If it is still invalid → `Failure(InvalidResponse)` |
| 429 | `Failure(QuotaExceeded, "Free-tier quota reached. Try again later.")`. No retry. |
| 400, 401, 403, 404 | `Failure(Rejected, "The AI service rejected the request (HTTP {code}). Check Gemini:ApiKey and Gemini:Model.")` |
| 5xx, timeout, network error | `Failure(Unavailable, "The AI service is unavailable. Try again.")`. No retry. |

Invalid-response retries never exceed one extra call. Cancellation by the caller (`ct`) propagates and is not turned into a result.

### 5.4 Prompt (constant in Infrastructure)

The system instruction states:

1. The input is text pasted from an AI chat. Ignore greetings, commentary, follow-up offers and anything else that is not part of a recipe.
2. Extract **every** recipe in the text. If there is none, return `{"recipes": []}`.
3. **Keep the source language.** Never translate. Copy names and steps faithfully. Never invent ingredients, steps, quantities or times.
4. Quantities are numbers: convert fractions (`1/2` → 0.5) and put ranges into `quantity`/`quantityMax`. If there is no quantity ("salt to taste"), `quantity` is null and the phrase goes into `note`.
5. Use the canonical unit codes `g kg ml l tsp tbsp cup pcs pinch clove oz lb` when one fits; otherwise copy the unit as written.
6. Ingredient sub-headings ("For the marinade") go into `group`; step sub-headings into `section`.
7. Times are whole minutes, and only when the text states them.
8. Suggest 2–6 short lowercase tags (course, cuisine, main ingredient, method), in the recipe's language.

### 5.5 Response schema

```json
{ "type": "OBJECT", "required": ["recipes"], "properties": {
  "recipes": { "type": "ARRAY", "items": { "type": "OBJECT", "required": ["title", "ingredients", "steps"], "properties": {
    "title": {"type": "STRING"}, "description": {"type": "STRING", "nullable": true},
    "servings": {"type": "INTEGER", "nullable": true},
    "prepMinutes": {"type": "INTEGER", "nullable": true}, "cookMinutes": {"type": "INTEGER", "nullable": true},
    "totalMinutes": {"type": "INTEGER", "nullable": true},
    "ingredients": {"type": "ARRAY", "items": {"type": "OBJECT", "required": ["name"], "properties": {
      "group": {"type": "STRING", "nullable": true}, "quantity": {"type": "NUMBER", "nullable": true},
      "quantityMax": {"type": "NUMBER", "nullable": true}, "unit": {"type": "STRING", "nullable": true},
      "name": {"type": "STRING"}, "note": {"type": "STRING", "nullable": true}}}},
    "steps": {"type": "ARRAY", "items": {"type": "OBJECT", "required": ["text"], "properties": {
      "section": {"type": "STRING", "nullable": true}, "text": {"type": "STRING"}}}},
    "tags": {"type": "ARRAY", "items": {"type": "STRING"}},
    "notes": {"type": "STRING", "nullable": true}}}}}}
```

---

## 6. MVC Endpoints & UI

### 6.1 Conventions

- MVC controllers + Razor views. HTMX vendored at `wwwroot/lib/htmx/htmx.min.js` (pinned). HTMX is used **only** for the editor's add-row requests and live search. Every other form is a normal POST.
- Every POST requires an antiforgery token (global `AutoValidateAntiforgeryToken`). A missing or invalid token gives 400.
- **PRG:** a successful state change gives **303 See Other**. A validation failure re-renders the form with **422**.
- An unknown recipe id gives 404.

### 6.2 Routes

| Method & path | Behaviour |
|---|---|
| `GET /` | Recipe list (§6.3). Query `q`, `tag`. An HX request returns the `_RecipeList` partial. |
| `GET /paste` | Paste form: a textarea plus "Parse". When `IsConfigured` is false, it shows the notice "AI parsing is not configured: set Gemini:ApiKey with dotnet user-secrets." (§6.5) |
| `POST /paste` | Form `sourceText`. Validation: required, ≤ 20000 chars → 422. Calls the parser and renders §6.5. |
| `POST /paste/pick` | Form `sourceText`, `candidate` (JSON of one `ParsedRecipe`). Renders the editor prefilled, 200. Invalid JSON → 400. |
| `POST /paste/manual` | Form `sourceText`. Renders an empty editor that carries `sourceText`, 200. |
| `GET /recipes/new` | Empty editor (manual entry, no source text). |
| `POST /recipes` | Create (§6.4). Success → 303 `/recipes/{id}`. |
| `GET /recipes/{id}` | Details (§6.7). |
| `GET /recipes/{id}/edit` | Editor with the saved recipe. |
| `POST /recipes/{id}` | Update (§6.4). Success → 303 `/recipes/{id}`. |
| `GET /recipes/{id}/delete` | Confirmation page: "Delete <title>? This cannot be undone." |
| `POST /recipes/{id}/delete` | Hard delete (cascade) → 303 `/`. |
| `POST /recipes/{id}/share` | Gives the recipe a share token if it has none (idempotent: an existing token is kept) → 303 `/recipes/{id}` (§6.11). |
| `GET /s/{token}` | Public read-only recipe page (§6.11). Anonymous. An unknown token → 404. |
| `GET /editor/ingredient-row`, `GET /editor/step-row` | HTMX partial: one empty editor row with a new row key. |
| `GET /health` | Health checks with a DbContext check: `200 {"status":"Healthy"}` / `503`. |
| `GET /login` | Sign-in form: username, password and "Sign in". Query `returnUrl`. Anonymous (§6.8). |
| `POST /login` | Form `username`, `password`, `returnUrl`. Correct → sign-in cookie, 303 to `returnUrl` if it is a local URL, else `/`. Any failure → 401 re-render with "Wrong username or password." (the username is kept, the password is not). More than 5 attempts per minute → 429 "Too many attempts. Try again in a minute.". Anonymous. |
| `POST /logout` | Signs out → 303 `/login`. |
| `GET /settings` | Settings page (§6.10): a "Show tags" checkbox and "Save". |
| `POST /settings` | Form `showTags` (checkbox: `true` when checked, absent otherwise). Saves → 303 `/settings`. |

### 6.3 Recipe list

- Newest `CreatedAt` first. No pagination (D4).
- Each row: title (link), tags, total time (`TotalMinutes`, else `PrepMinutes + CookMinutes` when both are set, else blank), servings.
- A search box (`q`, HTMX `hx-get` with `hx-trigger="input changed delay:300ms"` and `hx-push-url`) matches per §4.5.
- Tag chips: every tag with its recipe count, sorted by name. Clicking one sets `tag`. `q` and `tag` combine with AND.
- Empty states: "No recipes yet. Paste one." when there are no recipes at all. "No recipes match." when filters are active.
- When tags are hidden (§6.10): rows show no tags, there are no tag chips, and `tag` is ignored (no filtering, no active-tag badge). `q` still matches tag text.

### 6.4 Editor (create and update)

- Fields: Title, Description, Servings, Prep/Cook/Total minutes, Tags (comma-separated), Notes, ingredient rows (Group, Qty text §4.2, Unit, Name, Note, ✕), step rows (Section, Text, ✕), plus hidden `SourceText`.
- When `SourceText` is present, it is shown read-only beside the form in an open `<details>`, for comparison.
- "+ Ingredient" / "+ Step" fetch one row via HTMX and append it. ✕ removes the row on the client (`hx-on:click`). Rows bind as lists keyed by a hidden row key, so gaps in the order are allowed. The saved order is the posted row order. There is no reordering control (§7).
- Prefill from a `ParsedRecipe`: units normalized (§4.1), quantities formatted (§4.2), tags normalized and joined with `, `. Values the parser got wrong (e.g. servings 0) are still shown, so validation flags them on save.
- Save applies §3.3. Errors → 422 with every value the user typed kept, including the rows.
- **Duplicate warning (D20).** On create, or on an update that changes the title, if another recipe has the same `TitleKey` and the form does not include `confirmDuplicate=true`, the editor is re-rendered with 422 and the message "A recipe named “<existing title>” already exists." plus a link to it and a **Save anyway** button that resubmits with `confirmDuplicate=true`.
- On update, children are replaced, `UpdatedAt` is set and `CreatedAt` is unchanged. `SourceText` is kept from the stored recipe and cannot be edited.

### 6.5 Parse results page (`POST /paste`)

| Parser result | Response |
|---|---|
| `Success` with 1 recipe | 200 editor prefilled, carrying `sourceText` |
| `Success` with ≥ 2 | 200 picker: one entry per recipe (title or "(untitled)", ingredient and step counts), each a form that POSTs `/paste/pick` |
| `NotARecipe` | 422 paste form with the paste and "This doesn't look like a recipe." |
| `Failure(QuotaExceeded)` | 429 paste form with the paste and the message |
| `Failure(NotConfigured)` | 503 paste form with the paste and the message |
| `Failure(Unavailable / Rejected / InvalidResponse)` | 502 paste form with the paste and the message |

Every non-success page keeps the paste in the textarea (**Parse again**) and offers **Enter manually**, which POSTs `/paste/manual` with the paste.

### 6.6 Layout & access

- Nav: Recipes, Paste recipe, Add manually, Settings.
- **Styling:** Bootstrap 5.3 CSS at `wwwroot/lib/bootstrap/bootstrap.min.css`, plus a small `wwwroot/css/site.css` for app-specific classes. Bootstrap JS is not loaded; on narrow screens the nav links wrap instead of collapsing.
- **Mobile:** every page is usable at 375 px wide with no horizontal scrolling. Editor rows stack on phones and sit on one line from the `md` breakpoint.
- **Dark mode** follows the system setting: `site.js` sets `data-bs-theme` from `prefers-color-scheme`, and follows changes.
- Kestrel listens on `Urls` = `http://localhost:5180` by default (localhost only). LAN access is an explicit opt-in that the README documents (`Urls=http://0.0.0.0:5180`), with the warning that anyone on the network can then edit and delete recipes. Authentication is optional (§6.8).
- Docker (optional): `Dockerfile` + `compose.yaml` in `Cookbook/`. Inside the container the app listens on `http://+:5180`; compose publishes it on `127.0.0.1:5180` only (LAN is the same opt-in, by editing the port mapping). The SQLite DB and DataProtection keys live in named volumes (`cookbook-data`, `cookbook-keys`).

### 6.7 Details

Title; description; servings and times (`1 ч 30 мин` style, §6.12; parts that are not set are omitted); tags (each links to `/?tag=`; only when shown, §6.10); ingredients grouped under `GroupName` in order (formatted quantity, unit, name, then note in parentheses); numbered steps with section headers; notes; created and updated times in `Ui:TimeZone`; the source text in a collapsed `<details>`; Edit and Delete links; the **Share** section (§6.11).

### 6.8 Authentication & hardening (single owner)

- **Credentials:** `Auth:Username` and `Auth:PasswordHash`, which is an ASP.NET Core Identity `PasswordHasher` hash (PBKDF2, salted, versioned format). The plain password is never stored, committed or logged. Generate a hash with `Cookbook.Web hash-password` (§6.9). There is one owner, with no account table, registration or password reset. To change the password, replace the hash.
- **Off when both are blank** (local `dotnet run` and tests): every page is open, and startup logs one `Warning`: "Authentication is disabled: set Auth:Username and Auth:PasswordHash before exposing the app.".
- **Misconfiguration fails fast:** if only one of the two is set, the hash is not a valid Identity hash, or `Auth:Required` is `true` while authentication is off, startup throws with a message naming the missing or bad setting. Docker sets `Auth:Required=true`.
- **On when both are set:** every route requires the sign-in cookie except `GET /health`, `GET/POST /login`, `GET /s/{token}` (§6.11) and static files.
  - An anonymous normal request gets 302 to `/login?ReturnUrl=…`.
  - An anonymous HTMX request gets 401 with `HX-Redirect: /login`.
- **Credential check:** the username is compared case-insensitively (after trimming), in fixed time. The password hash is **always** verified, even when the username is wrong, so response time does not reveal the username. Any failure → the same "Wrong username or password." (no user enumeration). Every failure logs one `Warning` "Failed sign-in for user {User}", with the posted username truncated to 64 characters and control characters replaced by `?` (no log injection), and never the password.
- **Session:**
  - **Cookie:** `Cookbook.Auth`, HttpOnly, `SameSite=Lax`, persistent for 30 days with sliding expiration.
  - **Secure flag:** the cookie is `Secure` when the request is HTTPS, including behind a reverse proxy. `X-Forwarded-Proto` is honoured, and nothing else from forwarded headers is.
  - **Invalidation:** the cookie carries a fingerprint of the username plus the password hash, re-checked on every request. Changing either signs out every existing session.
  - **Restarts:** cookies survive restarts because the DataProtection keys persist (Docker volume `cookbook-keys`).
- **Brute force:** `POST /login` is rate-limited to 5 requests per minute across all clients. It is one global window because behind a proxy every client shares an IP.
- When authentication is off, `GET /login` and `POST /login` give 303 to `/`.
- **Nav:** when authentication is on and the user is signed in, the nav shows "Log out" (a POST form). The login page shows no nav links.
- **Security headers (every response):**

  | Header | Value |
  |---|---|
  | `Content-Security-Policy` | `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; form-action 'self'; frame-ancestors 'none'; base-uri 'self'; object-src 'none'` |
  | `X-Content-Type-Options` | `nosniff` |
  | `X-Frame-Options` | `DENY` |
  | `Referrer-Policy` | `same-origin` |
  | `Permissions-Policy` | `camera=(), microphone=(), geolocation=()` |
  | `Strict-Transport-Security` | `max-age=31536000`, on HTTPS requests only |

  Kestrel sends no `Server` header.
- **CSP rules:** there are no inline scripts, inline styles or `hx-on` attributes. Page JavaScript lives in `wwwroot/js/site.js`: the antiforgery header for HTMX, and row removal by event delegation on `.remove-row`. HTMX runs with `includeIndicatorStyles: false` and `allowEval: false`, set by a `htmx-config` meta tag.
- **Request size:** request bodies are capped at 1 MB. The largest legitimate form is a 20 000-character paste.
- **Public exposure** goes through a reverse proxy with HTTPS (README).

### 6.9 `hash-password` command

`dotnet run --project src/Cookbook.Web -- hash-password` (in Docker: `docker compose run --rm cookbook hash-password`):
- Reads the password from standard input, without echo when the input is a terminal, and never from the command line, so it stays out of shell history.
- Prints only the hash and exits 0. It never starts the web server or touches the database.
- A blank password, or one under 12 characters, exits 1 with an error on standard error.

### 6.10 Settings: show or hide tags

- One app-wide setting, **Show tags**, stored in `Settings` (`ShowTags`), so it is the same on every device. It is **off by default**, when no row exists.
- **Off:** tags appear nowhere when reading: the list rows, tag chips and active-tag badge (§6.3), and the details page (§6.7). `?tag=` is ignored.
- **On:** everything behaves as in §6.3 and §6.7.
- **The editor always shows the Tags field** (create and edit), whatever the setting, and saving always stores the tags. Hiding never deletes data.

### 6.11 Public share links (read-only)

- **Permanent by design (owner's decision).** A recipe has at most one share link, `/s/{token}`. Once created it works until the recipe is deleted. There is no revoke, regenerate or expiry. To stop sharing, delete the recipe.
- **Token:** 16 bytes from `RandomNumberGenerator` (CSPRNG), base64url without padding, 22 characters. Generated in Infrastructure, never in Core, never derived from the id or title. Stored in `Recipes.ShareToken` (§3.2).
- **Details page, Share section:**
  - Not shared: a "Share" button (a POST form to `/recipes/{id}/share`) and the note "Anyone with the link can view this recipe. The link cannot be revoked."
  - Shared: the link as an `<a href="/s/{token}">` and a read-only text field that `site.js` fills with the absolute URL from the browser's own origin (so a reverse proxy's `Host` header does not matter), plus a "Copy" button (`site.js`, Clipboard API). Without JavaScript, the link still works.
- **`GET /s/{token}`:**
  - Anonymous, even when authentication is on. It never redirects to `/login`.
  - The token is matched exactly (ordinal, case-sensitive). Anything that is not a stored token, including a malformed one, gives the same plain 404, which reveals nothing.
  - Shows only: title, description, servings and times, ingredients and steps (as in §6.7), notes, and tags as plain text, without links, and only when tags are shown (§6.10).
  - Never shows: the source text, created/updated times, the recipe id, Edit/Delete/Share controls, the app nav, "Log out" or links to any other page. It uses its own minimal layout. It renders no form and no antiforgery token.
  - Extra headers: `X-Robots-Tag: noindex, nofollow` (and a matching `<meta name="robots">`). The §6.8 security headers apply unchanged.
- The token is never logged.

### 6.12 Language: Bulgarian UI

- **Every text a browser shows is Bulgarian**: page titles, nav, headings, labels, placeholders, `aria-label`s, buttons, notices, empty states, validation and parser messages, the login/rate-limit messages, and `site.js` text. `<html lang="bg">` on both layouts. There is no language switch and no localization framework (resource files, `IStringLocalizer`, request cultures): the strings are written directly in the views and code.
- **Stays English:** server logs (§2.7), the `hash-password` CLI (§6.9), the Gemini prompt and schema (§5.4, §5.5), config keys inside messages (`Gemini:ApiKey`…), routes, form field names, CSS classes and the `/health` JSON. Recipe content is never translated (D12).
- **Units** use the §4.1 display forms. **Durations** (`Durations.Format`): `45 мин`, `2 ч`, `1 ч 30 мин`, `0 мин`. Dates keep `yyyy-MM-dd HH:mm`.
- **Plurals are avoided** with "label: number" forms, so no plural rules are needed.
- Where this spec quotes an English UI string elsewhere, it names the message; the text shown is its Bulgarian form below. The `{…}` placeholders are filled in as before.

| Where | English (spec reference) | Bulgarian (shown) |
|---|---|---|
| Brand, title suffix | Cookbook, "… - Cookbook" | Готварска книга, "… - Готварска книга" |
| Nav | Recipes · Paste recipe · Add manually · Settings · Log out | Рецепти · Постави рецепта · Добави ръчно · Настройки · Изход |
| Login | Sign in (title, heading, button) · Username · Password | Вход · Потребител · Парола |
| Login | Wrong username or password. | Грешно потребителско име или парола. |
| Login rate limit | Too many attempts. Try again in a minute. | Твърде много опити. Опитайте отново след минута. |
| List | Recipes (title, heading) · Search (button, aria) | Рецепти · Търси (button) / Търсене (aria) |
| List | placeholder "Search title, ingredient or tag" | Търсене по заглавие, съставка или етикет |
| List | Tag: {tag} · aria "Clear tag" | Етикет: {tag} · Изчисти етикета |
| List | No recipes yet. Paste one. · No recipes match. | Все още няма рецепти. Поставете една. · Няма съвпадащи рецепти. |
| List, details, public | Serves {n} | Порции: {n} |
| Details, public | Prep · Cook · Total (facts: "Prep 15 min") | Подготовка · Готвене · Общо ("Подготовка 15 мин") |
| Details, public | Ingredients · Steps · Notes | Съставки · Стъпки · Бележки |
| Details | Edit · Delete · Source text · "Created {t} · Updated {t}" | Редактирай · Изтрий · Изходен текст · "Създадена {t} · Обновена {t}" |
| Details, Share | Share (heading, button) · aria "Share link" · Copy / Copied | Споделяне (heading) · Сподели (button) · Връзка за споделяне · Копирай / Копирано |
| Details, Share | Anyone with the link can view this recipe. The link cannot be revoked. | Всеки с връзката може да види рецептата. Връзката не може да бъде отменена. |
| Details, Share (shared) | Anyone with this link can view the recipe. It cannot be revoked. | Всеки с тази връзка може да види рецептата. Тя не може да бъде отменена. |
| Delete | title "Delete {title}" · heading "Delete recipe" | Изтриване на {title} · Изтриване на рецепта |
| Delete | Delete {title}? This cannot be undone. · Delete · Cancel | Да се изтрие ли {title}? Това не може да бъде отменено. · Изтрий · Отказ |
| Editor | New recipe · Edit recipe | Нова рецепта · Редактиране на рецепта |
| Editor | Title · Description · Servings · Prep minutes · Cook minutes · Total minutes | Заглавие · Описание · Порции · Подготовка (мин) · Готвене (мин) · Общо (мин) |
| Editor | Ingredients · + Ingredient · Steps · + Step · Tags (comma-separated) · Notes · Save | Съставки · + Съставка · Стъпки · + Стъпка · Етикети (разделени със запетая) · Бележки · Запази |
| Editor rows | Group · Qty (aria Quantity) · Unit · Ingredient · Note · Remove ingredient | Група · К-во (aria Количество) · Мярка · Съставка · Бележка · Премахни съставката |
| Editor rows | Section · Step · Remove step | Раздел · Стъпка · Премахни стъпката |
| Editor | Source text | Изходен текст |
| Duplicate warning | A recipe named “{title}” already exists. · Open it · Save anyway | Вече има рецепта с име „{title}“. · Отвори я · Запази въпреки това |
| Validation | Title is required. · Name is required. · Step text is required. | Заглавието е задължително. · Името е задължително. · Текстът на стъпката е задължителен. |
| Validation | {label} must be at most {max} characters. | Полето „{label}“ трябва да е най-много {max} знака. |
| Validation | {label} must be a whole number from {min} to {max}. | Полето „{label}“ трябва да е цяло число от {min} до {max}. |
| Validation | At most {n} tags. · Each tag must be at most {n} characters. | Най-много {n} етикета. · Всеки етикет трябва да е най-много {n} знака. |
| Validation | Quantity must be a number, fraction or range (e.g. 2, 1/2, 1-2). | Количеството трябва да е число, дроб или диапазон (напр. 2, 1/2, 1-2). |
| Validation | Add at least one ingredient. · Add at least one step. | Добавете поне една съставка. · Добавете поне една стъпка. |
| Validation | The source text is too long (max {n} characters). | Изходният текст е твърде дълъг (максимум {n} знака). |
| Validation labels | Title, Description, Notes, Name, Unit, Group, Note, Step text, Section | Заглавие, Описание, Бележки, Име, Мярка, Група, Бележка, Текст на стъпката, Раздел |
| Paste | Paste recipe (title, heading) · aria "Pasted recipe" | Постави рецепта · Поставена рецепта |
| Paste | Parse · Parse again · Enter manually | Разпознай · Разпознай отново · Въведи ръчно |
| Paste | Paste some text first. · The paste is too long (max {n} characters). | Първо поставете текст. · Текстът е твърде дълъг (максимум {n} знака). |
| Paste | This doesn't look like a recipe. | Това не прилича на рецепта. |
| Paste | AI parsing is not configured: set Gemini:ApiKey with dotnet user-secrets. | AI разпознаването не е настроено: задайте Gemini:ApiKey с dotnet user-secrets. |
| Parser (§5.3) | Free-tier quota reached. Try again later. | Безплатната квота е изчерпана. Опитайте по-късно. |
| Parser (§5.3) | The AI service is unavailable. Try again. | AI услугата не е достъпна. Опитайте отново. |
| Parser (§5.3) | The AI service returned an unusable answer. Try again, or enter the recipe manually. | AI услугата върна неизползваем отговор. Опитайте отново или въведете рецептата ръчно. |
| Parser (§5.3) | The AI service rejected the request (HTTP {code}). Check Gemini:ApiKey and Gemini:Model. | AI услугата отхвърли заявката (HTTP {code}). Проверете Gemini:ApiKey и Gemini:Model. |
| Picker | title "Pick a recipe" · heading "This paste has {n} recipes" · "Pick the one to review and save." | Избор на рецепта · Намерени рецепти: {n} · Изберете коя да прегледате и запазите. |
| Picker | (untitled) · "{i} ingredients, {s} steps" · Use this | (без заглавие) · "Съставки: {i}, стъпки: {s}" · Избери |
| Settings | Settings · Show tags · Save | Настройки · Показвай етикетите · Запази |
| Settings | Shows tags in the recipe list and on recipe pages. The editor always shows them. | Показва етикетите в списъка и на страниците на рецептите. Редакторът винаги ги показва. |

---

## 7. Explicit Anti-Goals (v1)

Out of scope. Do not build, stub or "prepare" these:

1. Multiple users, an account table, registration, roles, password reset, 2FA, or external/OAuth login. (A single configured owner, §6.8, is allowed.)
2. Cloud hosting or deployment (a local Docker container is allowed, §6.6).
3. Meal planning, shopping lists, nutrition or calories.
4. Servings scaling and unit conversion.
5. Images: upload, AI-generated or linked.
6. Import from URLs, photos/OCR or files. The only input is pasted text.
7. Sharing beyond the single permanent read-only link of §6.11: no revoking, regenerating or expiring links, no list of shared recipes, no public index or search, no comments. Also export/import, printing layouts, a mobile app.
8. A master ingredient catalogue or ingredient synonyms.
9. A local LLM, other AI providers, a paid fallback or enabling billing.
10. Re-parsing a saved recipe from its source text (D31).
11. Reordering rows in the editor (drag/drop or move up/down), and pagination.
12. Saving parsed recipes without the editor review.
13. Translation of recipes. A second UI language, a language switch or a localization framework (the UI is Bulgarian only, §6.12).
14. Browser/UI automation tests and backup jobs (the SQLite file is the backup, D21).
