# Shoko.Plugin.Mal

A MyAnimeList metadata provider plugin for **Shoko Server v6**. Fetches directly from `https://myanimelist.net/` by default (no external service needed — the public Jikan API shut down in October 2026), with an optional setting to use a self-hosted [Jikan v4](https://jikan.moe/) instance instead.

## Features

- Registers the `mal` metadata source (alias `myanimelist`).
- Auto-links AniDB anime using Shoko's existing `MalIDs` and cross-source hints.
- Fetches series metadata, **characters** (Main + Supporting, Main first, configurable limit — default `150`, `0` = unlimited), and multi-language **voice actors**.
- Fetches and caches character portraits and voice actor photos through Shoko's image manager (`https://cdn.myanimelist.net/images/{0}`).
- Optionally fetches **staff/crew** credits (`FetchStaff`, default `false`).
- Stores **opening and ending theme strings** (`FetchThemes`, default `true`).
- Optional comma-name normalization (`"Last, First"` → `"First Last"`).
- Rate limiting and HTTP `429` / `5xx` suspension reporting integrated with Shoko's queue.

## Configuration

In Shoko WebUI → **Settings → Metadata → MyAnimeList**:

| Setting | Default | Description |
| --- | --- | --- |
| `MaxCharacters` | `150` | Max characters per anime (Main before Supporting). `0` = unlimited. |
| `FetchStaff` | `false` | Fetch staff/crew credits from `/anime/{id}/staff`. |
| `FetchThemes` | `true` | Store opening and ending theme strings. |
| `NormalizeCommaNames` | `true` | Convert `"Last, First"` to `"First Last"`. |
| `JikanApiBaseUrl` | `""` | Optional self-hosted Jikan v4 base URL. Leave empty to fetch directly from `myanimelist.net`. |
| `MinRequestIntervalMs` | `1200` | Minimum delay between outgoing HTTP requests (ms). |

## API Endpoints

- Cast & voice actors (built-in Shoko APIv3): `GET /api/v3/Metadata/mal/Series/{malId}/Cast`
- Themes by MAL ID: `GET /api/plugin/mal/anime/{malId}/themes`
- Themes by Shoko series ID: `GET /api/plugin/mal/series/{seriesId}/themes`

## Publishing a Release

Push a tag or run the **Release** GitHub Actions workflow manually:

```bash
git tag v1.0.0
git push origin v1.0.0
```

Tags containing `-dev.` are published to the `Dev` channel; all other tags are published to `Stable`. The workflow builds the plugin with `shoko-build`, uploads the `.zip` archive to the GitHub Release, and commits the updated `manifest.json` back to `master`.

## Installing in Shoko WebUI

1. Open **Settings → Plugin Management → Repositories → Add Repository**.
2. Paste the raw manifest URL:
   ```text
   https://raw.githubusercontent.com/Diva-333/Shoko-MAL-cast/master/manifest.json
   ```
3. Sync the repository and install **MyAnimeList Metadata**.
