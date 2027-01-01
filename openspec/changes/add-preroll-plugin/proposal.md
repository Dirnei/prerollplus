# Proposal

## Why

Jellyfin's Local Intros plugin makes you think in rules first: one long settings page, where you build a rule and then hunt for the clip it belongs to. It cannot repeat a date range across New Year, offers no preview of which titles a rule covers, and loses track of its rules when Jellyfin gives a clip a new internal ID. PrerollPlus turns this around: you open a clip and say when it plays.

## What Changes

- A new Jellyfin plugin, PrerollPlus, plays one short clip before a film or an episode.
- Clips are the video files in one folder. New files are picked up on their own; clips can be added and deleted in the browser.
- Every clip carries its own rules: yearly dates (also across New Year, and relative to Easter), franchise, title, genre, studio, tag, or words in the title. Single titles can be left out. A clip plays when any of its rules applies.
- Rules are stored in one readable file next to the clips, keyed by file name.
- A clip chosen for the title wins over a clip for the date, which wins over the everyday clips.
- Settings pages: Overview, Clips, Calendar, a page per clip, and a page to find titles that shows the posters before anything is added.

Not part of this change: rules per user, requiring several rules at once ("all of these"), renaming clips, trailers, statistics, and importing rules from Local Intros.

## Capabilities

### New Capabilities
- `clip-files`: the clips folder, and finding, adding, deleting and registering the files in it
- `clip-rules`: which rules a clip can have, what each one covers, and how they are stored
- `clip-selection`: which clip plays before a given title on a given day
- `settings-pages`: the pages on which an administrator sees and changes all of this

### Modified Capabilities

None.

## Impact

- New .NET project in this repository; nothing existed before.
- Needs Jellyfin 12.4 or later. Uses its plugin interfaces for intros, settings pages and API controllers.
- Jellyfin needs write access to the clips folder to save rules and to add or delete clips.
- Local Intros has to be removed: Jellyfin plays the clips of every installed intro plugin one after the other.
