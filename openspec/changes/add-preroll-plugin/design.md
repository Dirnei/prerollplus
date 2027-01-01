# Design

## Context

See `proposal.md` for the motivation and `specs/settings-pages/spec.md` for the pages. A clickable mockup of them exists locally in `mockup/`, which is not in git. Facts read from the source of Jellyfin 12.4:

- `LibraryManager.GetIntros` asks every `IIntroProvider` and plays all their answers one after the other. An exception in a provider is logged and ignored, so the film still starts.
- `ResolveIntro` plays only videos that exist in Jellyfin's database. A path without a database entry is dropped silently.
- `Movie.CollectionName` holds the TMDB franchise name, and the provider ID `TmdbCollection` its number. Franchises exist for films only.
- Plugins target `net10.0` and build against the NuGet package `Jellyfin.Controller` 12.4.0.

## Goals / Non-Goals

**Goals:**
- One implementation of the rules, used by playback, previews and the calendar alike.
- The logic can be tested without Jellyfin running.
- The clips folder is all there is to back up or move.

**Non-Goals:**
- Supporting Jellyfin versions before 12.4.
- A database, a build step for the pages, or a JavaScript framework.

## Decisions

### Stack
C# on .NET 10, which Jellyfin 12.4 dictates. Plain JavaScript and CSS for the pages. The plugin ships no NuGet packages of its own: .NET covers JSON and files, and a shipped package could clash with the version Jellyfin loads. The license is GPLv3, like that of the Jellyfin packages it builds against.

- Alternative: TypeScript with a bundler. Rejected, because building the plugin would then need Node.

### Two projects: logic and plugin
`PrerollPlus.Core` holds rules, dates, matching, selection and the file format, and does not reference Jellyfin. `PrerollPlus` adapts it: intro provider, library access, API controller and pages. Both are shipped, as two assemblies. A single project would be smaller, but every test would then need Jellyfin types, which are hard to construct.

### Rules in `prerolls.json` in the clips folder
Keyed by file name, with a version number at the top:

```json
{
  "version": 1,
  "playBefore": "filmsAndSeries",
  "clips": {
    "Horror.mp4": {
      "often": "normal",
      "dates": [{ "from": "10-24", "to": "11-01" }],
      "titles": {
        "match": [
          { "genre": "Horror" },
          { "franchise": "The Batman Collection", "tmdb": 948485 }
        ],
        "without": [{ "title": "Insidious", "ids": { "tmdb": "49018" } }]
      }
    },
    "Easter.mp4": { "off": true, "dates": [{ "easter": [-14, 1] }] }
  }
}
```

A file without an entry is an everyday clip. Only the folder path lives in the plugin's own configuration.

- Alternative: Jellyfin's plugin configuration (XML). Rejected, because rules would not travel with the files, which is a weakness of Local Intros.
- Alternative: one small file per clip. Rejected, because it fills the folder and a change to several clips would not be one write.

Saving writes a temporary file in the same folder and renames it over the old one, under a lock. Before saving, the file is read again if its time or size changed, so edits by hand are not lost.

### Identity of titles
Single titles and titles left out store the provider IDs (TMDB, IMDb, TVDB) and the name for display. Any equal ID of the same kind (film or series) is a match. Only a title without provider IDs stores Jellyfin's item ID instead; such a title is lost when its file moves. Franchises match by TMDB number, since their names change with the metadata language.

### The server does the matching
The pages send a rule and get back the titles it covers. The mockup does this in JavaScript, but a second implementation would drift from the one used for playback. The pages get what they show from a few endpoints under `/PrerollPlus/`, all with the policy `RequiresElevation`:

| Endpoint | Purpose |
|---|---|
| `GET clips` | clips, rules, what plays today, problems with the folder |
| `PUT clips/{file}` | replace the rules and settings of one clip; also used for undo |
| `POST clips?name=`, `DELETE clips/{file}` | add and delete |
| `GET browse?by=&q=` | the left-hand lists and the search |
| `POST titles` | titles covered by the rules sent, with the reason for each |
| `GET titles/{id}` | everything a title can be added by: franchise, genres, studios, tags |
| `GET calendar?year=`, `GET plays?title=&date=` | the Calendar page |
| `GET folder?path=`, `PUT settings` | check a folder; save folder and films only |

The list of titles with their metadata is cached in memory and dropped when Jellyfin reports that an item was added, changed or removed.

### Registering clips
The folder is read every 20 seconds and whenever a page asks for the clips. Polling works on network shares, where file system events do not arrive. A new file is registered with `ILibraryManager` once it has not changed between two readings at least 5 seconds apart; an entry whose file is gone is removed from the database, but never from `prerolls.json`. An uploaded file is registered right away, and refused if Jellyfin finds no video in it. The films and series are kept in memory and read again at the same pace after the library has changed, so that the pages do not wait for it; only a request in the seconds between takes about half a second with 5,000 titles.

Clips stay out of sight by being registered as extras without a parent library: what a user sees is always queried by library, and a scan removes only items whose parent is gone. They are not marked as virtual, because Jellyfin does not read length, streams and picture of virtual items. Tested on Jellyfin 12.4 in group 1.

### Uploads
The request body is streamed into a hidden temporary file in the clips folder and renamed when complete. Kestrel's size limit is lifted for this endpoint only. File names are accepted only if they equal their own `Path.GetFileName`, have a known video extension, and do not exist yet.

### Pages
One HTML page based on the local mockup, with its JavaScript and CSS in several files. All are embedded in the plugin and served as they are, without a build step. Pages inside it are switched by a query parameter in the address, so that back and links work within Jellyfin's own routing. All styles are scoped to the plugin's root element. The clip and its picture come from Jellyfin's video stream; posters from its image endpoint.

### Testing
All tests use xUnit v3 on the Microsoft Testing Platform, which `global.json` selects for `dotnet test`; the VSTest packages are not used. Unit tests cover `PrerollPlus.Core`. Integration tests use Testcontainers to start the real Jellyfin 12.4 image in Docker with the plugin, a handful of generated videos and NFO files, and ask `/Items/{id}/Intros`. Browser tests use Playwright against the same container. No test uses a private library or a private server.

## Risks / Trade-offs

- [Clips show up in search, "Continue watching" or "Recently added"] → Group 1 of the tasks tests this on Jellyfin 12.4 before anything else is built. If the chosen registration is not enough, this decision is revised first.
- [A user's parental controls block the clip, for example unrated videos of type "other"] → Jellyfin would name the clip as intro and then refuse to play it. The intro provider leaves out clips the user may not see, so the film starts without one.
- [A library scan removes registered clips] → Also tested in group 1. They are registered again at the next reading of the folder in any case.
- [Jellyfin's routing does not accept the query parameter] → Also tested in group 1. Fallback: register each page with Jellyfin separately.
- [The dashboard does not load separate JavaScript and CSS files] → Also tested in group 1. Fallback: put them inline in the HTML page.
- [Some apps do not play intros] → This is up to each app and cannot be changed by a plugin; documented in the README.
- [Jellyfin changes its plugin interfaces] → The package version is pinned, and only the thin adapter project is affected.
- [Anyone with write access to the folder can change the rules] → Accepted; they could replace the clips as well.

## Migration Plan

1. Make the clips folder writable for Jellyfin.
2. Remove Local Intros and restart Jellyfin, since both plugins would play a clip each.
3. Install PrerollPlus, choose the folder and set the rules again by hand.

To go back, remove PrerollPlus and install Local Intros again. The clips are untouched; `prerolls.json` can stay.
