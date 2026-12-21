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

## Sign-in (username and password)

The app has one owner: a username plus a **password hash**. The password itself is never stored. The hash is a salted PBKDF2 hash from ASP.NET Core Identity, so even someone who reads your `.env` or user-secrets can't get the password back.

1. **Make a hash.** The command asks for the password twice, without showing it, and prints only the hash. It needs at least 12 characters.

   ```bash
   dotnet run --project src/Cookbook.Web -- hash-password      # local
   docker compose run --rm cookbook hash-password              # Docker
   ```

2. **Store the username and the hash:**
   - **Local:**
     ```bash
     dotnet user-secrets --project src/Cookbook.Web set "Auth:Username" "<username>"
     dotnet user-secrets --project src/Cookbook.Web set "Auth:PasswordHash" "<hash>"
     ```
     With neither set, local `dotnet run` stays open, which is fine on localhost only.
   - **Docker:** put `COOKBOOK_USERNAME` and `COOKBOOK_PASSWORD_HASH` in `.env`. The container **refuses to start** without them.

Once signed in, the browser stays signed in for 30 days. **Log out** is in the nav. To change the password, make a new hash, replace it and restart: every signed-in browser is signed out.

**What protects the app:**
- **Brute force:** after 5 attempts a minute, sign-in is blocked for the rest of that minute.
- **Username guessing:** every failure gives the same "Грешно потребителско име или парола." (wrong username or password).
- **Visible attacks:** each failed sign-in is logged as a Warning.
- **Injected scripts and clickjacking:** a strict Content-Security-Policy and the other standard security headers block them.
- **Cross-site requests:** antiforgery tokens on every form, plus SameSite cookies.
- **Oversized requests:** request bodies are capped at 1 MB.

## Run

```bash
dotnet run --project src/Cookbook.Web
```

Open <http://localhost:5180>. By default the app listens on **localhost only**.

### Opt-in: access from your phone (LAN)

```bash
dotnet run --project src/Cookbook.Web --urls http://0.0.0.0:5180
```

Then open `http://<your PC's IP>:5180` on the phone. **Set up sign-in first** (above). Without it, anyone on your network can view, edit and delete recipes. Windows Firewall may also ask to allow the port.

## Run in Docker

The image needs no .NET SDK on the host. User-secrets don't exist inside a container, so the key and the sign-in come from a gitignored `.env` file next to `compose.yaml` instead:

```bash
cp .env.example .env        # fill in GEMINI_API_KEY, COOKBOOK_USERNAME, COOKBOOK_PASSWORD_HASH
docker compose up -d --build
```

Open <http://localhost:5180> and sign in. Stop the app with `docker compose down`; your data is kept. The variables can also come from your shell environment. **Never commit `.env`.**

- The port is published on `127.0.0.1` only. For phone/LAN access, change the mapping in `compose.yaml` to `"5180:5180"`.
- The database lives in the `cookbook-data` Docker volume. **Backup:** `docker compose cp cookbook:/app/data ./backup` (run it while the app is stopped, or accept a possibly mid-write copy). `docker compose down -v` **deletes** the volume and all recipes.
- Don't run the container and `dotnet run` at the same time: both use port 5180, and they have separate databases.

### Public access through a reverse proxy (nginx)

Keep the `127.0.0.1` port mapping and let nginx forward to it. From an nginx container on Docker Desktop, the app is at `http://host.docker.internal:5180`. On Linux, add `extra_hosts: ["host.docker.internal:host-gateway"]` to the nginx service. **Use HTTPS**, or the password crosses the internet in plain text.

```nginx
server {
    listen 443 ssl;
    server_name cookbook.example.com;
    # ssl_certificate / ssl_certificate_key ...

    location / {
        proxy_pass http://host.docker.internal:5180;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-Proto $scheme;   # makes the sign-in cookie Secure
        proxy_read_timeout 90s;                       # AI parsing can take up to ~60 s
    }
}
```

## Share a recipe

On a recipe's page, **Сподели** (Share) creates a public read-only link (`/s/…`) that works without signing in. It shows the recipe only: no source text, timestamps or other pages. **The link is permanent**: it cannot be revoked or changed, and it stops working only when you delete the recipe.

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
