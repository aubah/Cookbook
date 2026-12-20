# Cookbook

A single-user, local recipe collection. You paste a recipe, for example from a Copilot chat. The Gemini API parses it into a structured recipe (ingredients, steps, times, tags). You review and correct it in the editor, then save it to SQLite. The behaviour is specified in [SPEC.md](SPEC.md).

## Setup

1. **Get a free Gemini API key** at <https://aistudio.google.com/apikey>. The free tier is enough for a personal cookbook, and no billing account is needed.
2. **Store the key with `dotnet user-secrets`.** Never put it in `appsettings*.json`.

   ```bash
   dotnet user-secrets --project src/Cookbook.Web set "Gemini:ApiKey" "<your key>"
   ```

3. **Check the model id.** `Gemini:Model` in `src/Cookbook.Web/appsettings.json` defaults to `gemini-3.1-flash-lite`. Google retires models often. If parsing fails with "The AI service rejected the request (HTTP 404)", pick a current Flash-Lite model in AI Studio and override it:

   ```bash
   dotnet user-secrets --project src/Cookbook.Web set "Gemini:Model" "<model id>"
   ```

Without a key the app still runs: **Add manually** works, and **Paste recipe** shows a "not configured" notice.

**Data use:** on the free tier, Google may use your prompts to improve Google's products. Recipes are not sensitive, but don't paste personal data.

## Run

```bash
dotnet run --project src/Cookbook.Web
```

Open <http://localhost:5180>. By default the app listens on **localhost only**.

### Opt-in: access from your phone (LAN)

```bash
dotnet run --project src/Cookbook.Web --urls http://0.0.0.0:5180
```

Then open `http://<your PC's IP>:5180` on the phone. The app has **no login**, so anyone on your network can then view, edit and delete recipes. Do this only on a network you trust. Windows Firewall may also ask to allow the port.

## Run in Docker

The image needs no .NET SDK on the host. User-secrets don't exist inside a container, so the key comes from a gitignored `.env` file next to `compose.yaml` instead:

```bash
cp .env.example .env        # then put your key after GEMINI_API_KEY=
docker compose up -d --build
```

Open <http://localhost:5180>. Stop the app with `docker compose down`; your data is kept. `GEMINI_API_KEY` can also come from your shell environment. **Never commit `.env`.**

- The port is published on `127.0.0.1` only. For phone/LAN access, change the mapping in `compose.yaml` to `"5180:5180"`. The same no-login warning as above applies.
- The database lives in the `cookbook-data` Docker volume. **Backup:** `docker compose cp cookbook:/app/data ./backup` (run it while the app is stopped, or accept a possibly mid-write copy). `docker compose down -v` **deletes** the volume and all recipes.
- Don't run the container and `dotnet run` at the same time: both use port 5180, and they have separate databases.

## Data

- The SQLite database is `data/cookbook.db`, relative to the directory you run from (`src/Cookbook.Web/data/cookbook.db` when you use the command above). The app creates it and applies migrations on startup.
- **Backup:** stop the app and copy the `.db` file (plus any `-wal`/`-shm` files next to it). There is no export feature or backup job.
- `*.db` and `data/` are gitignored. Never commit them.

## Build and test

```bash
dotnet build -warnaserror
dotnet test
```

The tests use in-memory SQLite and a fake recipe parser, and never touch the network. The Gemini client is tested against a fake HTTP handler.
