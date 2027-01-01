#!/bin/bash
# Takes a fresh Jellyfin through the wizard, adds the libraries and the clips folder, and waits until all is read.
set -euo pipefail

url=http://localhost:8096
client='MediaBrowser Client="setup", Device="setup", DeviceId="setup", Version="1"'

send() { curl -sSf -X "$1" -H "Authorization: $client" -H 'Content-Type: application/json' -d "$3" "$url$2"; }
get() { curl -sSf -H "Authorization: $client" "$url$1"; }

until curl -sf "$url/Startup/User" >/dev/null 2>&1; do sleep 0.5; done

send POST /Startup/Configuration '{"UICulture":"en-US","MetadataCountryCode":"US","PreferredMetadataLanguage":"en"}'
send POST /Startup/User '{"Name":"admin","Password":"admin"}'
send POST /Startup/Complete '{}'
token=$(send POST /Users/AuthenticateByName '{"Username":"admin","Pw":"admin"}' | sed 's/.*"AccessToken":"\([^"]*\)".*/\1/')
client="$client, Token=\"$token\""
send POST /Users/New '{"Name":"viewer","Password":"viewer"}' >/dev/null

# Types without fetchers: everything comes from the NFO files, nothing from the internet.
types='[{"Type":"Movie"},{"Type":"Series"},{"Type":"Season"},{"Type":"Episode"},{"Type":"MusicAlbum"},{"Type":"MusicArtist"},{"Type":"Audio"}]'
library() { send POST "/Library/VirtualFolders?name=$1&collectionType=$2&refreshLibrary=$4" "{\"LibraryOptions\":{\"PathInfos\":[{\"Path\":\"$3\"}],\"TypeOptions\":$types}}"; }
library Films movies /media/movies false
library Music music /media/music false
library Series tvshows /media/shows true

films=$(find /media/movies -name '*.webm' | wc -l)
until get /Items/Counts | grep -q "\"MovieCount\":$films,.*\"EpisodeCount\":1,.*\"SongCount\":1,"; do sleep 0.5; done
# One line per task, so that grep sees the state of the right one.
until get /ScheduledTasks | sed 's/{"Name"/\n&/g' | grep '"Key":"RefreshLibrary"' | grep -q '"State":"Idle"'; do sleep 0.5; done

send PUT /PrerollPlus/settings '{"folder":"/clips"}'
until get /PrerollPlus/clips | grep -q '"state": "ready"'; do sleep 0.5; done
