# Tasks

## 1. Skeleton and proof on a real Jellyfin

- [x] 1.1 Create the solution with `PrerollPlus.Core`, `PrerollPlus` and a test project on `net10.0`, with `Jellyfin.Controller` pinned to 12.4.0, xUnit v3, a `global.json` that selects the Microsoft Testing Platform, and the GPLv3 `LICENSE`; verify `dotnet build` and `dotnet test` succeed
- [x] 1.2 Add a Testcontainers fixture for the tests, and a script for trying things by hand, that each start Jellyfin 12.4 in Docker with the built plugin, a writable clips folder, and a small library of generated videos with NFO files (genres, studios, tags, franchise, one series); verify with both that the plugin is listed as active
- [x] 1.3 Register one fixed clip and return it from an intro provider; verify `/Items/{id}/Intros` returns it and the web client plays it before a film
- [x] 1.4 Play that clip, run a library scan and restart; verify it is absent from search, libraries, "Continue watching" and "Recently added", and still plays; revise the decision in `design.md` if not
- [x] 1.5 Show an embedded page with two views switched by a query parameter, with its JavaScript and CSS in separate embedded files; verify the files load, and links, reload and the back button work in the dashboard; switch to the fallbacks in `design.md` if not

## 2. Rules

- [x] 2.1 Implement yearly dates and dates around Easter; verify tests for New Year, the last day, 29 February and Easter 2024 to 2035 pass
- [x] 2.2 Implement title rules with reasons, whole words, and titles left out; verify a test for each scenario of `clip-rules` passes
- [x] 2.3 Implement reading and writing of `prerolls.json`, with atomic saving, reloading after edits by hand, and refusal to overwrite a damaged file; verify tests for each case pass
- [x] 2.4 Describe the format in `docs/prerolls-json.md`; verify a test loads the example from that document

## 3. Selection

- [x] 3.1 Implement the order title, date, everyday, and the weighted choice; verify tests for every scenario of `clip-selection` pass, with a fixed random source for the weights
- [x] 3.2 Read titles, series of episodes and franchises from Jellyfin into the cached list, and drop the cache on library changes; verify an integration test sees a newly added film
- [x] 3.3 Connect the intro provider; verify integration tests for a genre, a franchise, an episode, a left-out title, films only, a song, and a user whose parental controls block the clip

## 4. Clip files

- [x] 4.1 Read the folder regularly, register files that have stopped changing and remove entries of missing files; verify an integration test plays a file copied in while Jellyfin runs, within one minute
- [x] 4.2 Implement upload with streaming, temporary file and name checks; verify integration tests for 500 MB, a taken name, a broken connection, a path in the name and a file that is no video
- [x] 4.3 Implement deletion of file, rules and entry; verify an integration test
- [x] 4.4 Handle a missing and a read-only folder; verify integration tests show the reported problem and that films still start

## 5. Endpoints for the pages

- [x] 5.1 Implement the endpoints for clips, settings and folder check; verify integration tests, including a refused request by an ordinary user for every endpoint
- [x] 5.2 Implement browse, search and covered titles; verify integration tests, and that a response for 5,000 titles takes less than 300 ms
- [x] 5.3 Implement calendar and "what plays", using the same selection as playback; verify a test that both give the same answer for a set of titles and days

## 6. Pages

- [x] 6.1 Move the styles and frame of the local mockup (`mockup/index.html`, not in git) into the embedded page, with the styles scoped; verify by screenshot that the rest of the dashboard looks unchanged
- [x] 6.2 Build the folder question, Overview and Clips with adding, dropping and deleting; verify in a browser test
- [x] 6.3 Build the page of a clip with rules, dates, switch, how often, posters and undo; verify in a browser test, including a failed save
- [x] 6.4 Build the page for adding titles; verify in a browser test that looking changes nothing and that both sides scroll independently
- [x] 6.5 Build the Calendar; verify in a browser test with a period across New Year
- [x] 6.6 Check every page with the keyboard alone and at 400 px width; verify nothing is unreachable or cut off

## 7. Package

- [x] 7.1 Add a script that builds the installable plugin folder with its `meta.json`; verify a fresh Jellyfin 12.4 loads it from the plugins folder
- [x] 7.2 Write a short README: what it does, how to install it, the writable folder, removing Local Intros; verify by following it on a fresh Jellyfin
- [x] 7.3 Run through the whole flow on a fresh Jellyfin: choose a folder, add a clip, add a genre and dates, play a film, delete the clip; verify each step works

## Workflow follow-up

- Archive this change once it has been reviewed.
- Installing it on the home server is a change of its own in that server's repository.
