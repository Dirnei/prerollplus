# prerolls.json

PrerollPlus keeps all rules in `prerolls.json` in the clips folder. The settings pages write this file, and you can edit it by hand: a change takes effect within a minute, without a restart. If the file has an error, the settings pages say in which line. Until it is fixed nothing is saved, and the last valid rules keep applying.

```json
{
  "version": 1,
  "playBefore": "filmsAndSeries",
  "clips": {
    "Christmas.mp4": {
      "dates": [{ "from": "12-01", "to": "12-26" }]
    },
    "Easter.mp4": {
      "off": true,
      "dates": [{ "easter": [-14, 1] }]
    },
    "Horror.mp4": {
      "often": "rarely",
      "dates": [{ "from": "10-24", "to": "11-01" }],
      "titles": {
        "match": [
          { "genre": "Horror" },
          { "studio": "Blumhouse Productions" },
          { "tag": "haunted house" },
          { "words": "nightmare" },
          { "franchise": "The Conjuring Collection", "tmdb": 313086 },
          { "title": "Stranger Things", "series": true, "ids": { "tmdb": "66732" } }
        ],
        "without": [{ "title": "Insidious", "ids": { "tmdb": "49018" } }]
      }
    }
  }
}
```

- `version` is always 1.
- `playBefore` is `filmsAndSeries` or `films`.
- `clips` lists clips by file name. A video file that is not listed is an everyday clip: it plays when no other clip has a rule that applies.

Each clip can have:

| Name | Meaning |
|---|---|
| `off` | `true` switches the clip off and keeps its rules |
| `often` | `rarely`, `normal` or `often`, compared to the clips it takes turns with |
| `dates` | Days that return every year, as month and day. Both days are included, and a period may run across New Year. `"easter": [-14, 1]` runs from 14 days before to 1 day after Easter Sunday, with at most 60 days either way. |
| `titles.match` | Each entry has one of `genre`, `studio`, `tag`, `words`, `franchise` or `title` |
| `titles.without` | Single titles to leave out of `match` |

- `words` are whole words in the title or original title.
- A `franchise` is recognised by its number at TMDB, in `tmdb`. Without it, the name has to be equal.
- A single `title` is recognised by any of its `ids`: `tmdb`, `imdb` or `tvdb`. The name is only for reading. Series also need `"series": true`. Titles without such IDs have Jellyfin's own ID in `item`, which changes when the file moves.
- Upper and lower case make no difference, except in file names.
