# PrerollPlus

A Jellyfin plugin that plays a short clip before films and episodes. Each clip can be meant for certain days, or for certain
genres, studios, tags, franchises or single titles. All other clips take turns.

## Install

Needs Jellyfin 12.4.

1. Under **Dashboard > Plugins > Manage Repositories**, add
   `https://github.com/Dirnei/prerollplus/releases/latest/download/manifest.json`
2. Install **PrerollPlus** from the plugin list. Remove the Local Intros plugin if you have it, otherwise both play something.
3. Restart Jellyfin.
4. Open **PrerollPlus** in the dashboard menu and choose the folder with your clips.

Jellyfin must be able to write to that folder: rules are saved there, next to the clips. Do not put it inside a library.

Clips only play in apps that support Jellyfin's intros, and not when a film is resumed.

## License

GPL-3.0
