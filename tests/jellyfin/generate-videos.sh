#!/bin/bash
# Puts a video and a poster next to every NFO file, a clip into /clips, and files to add into /test.
set -euo pipefail

ffmpeg() { /usr/lib/jellyfin-ffmpeg/ffmpeg -loglevel error "$@" </dev/null; }
# WebM plays in every browser without transcoding.
webm() { ffmpeg -f lavfi -i "$1" -f lavfi -i anullsrc=r=48000:cl=mono -t "$2" -c:v libvpx -deadline realtime -cpu-used 8 -b:v 50k -g 10 -c:a libopus -b:a 16k "$3"; }

# Six minutes, because Jellyfin never offers anything under five to continue watching.
webm testsrc=size=320x180:rate=2 360 /tmp/film.webm
webm color=c=0x00a4dc:size=320x180:rate=10 5 /test/Short.webm

colour=0
find /media -name '*.nfo' | sort | while read -r nfo; do
    if [[ $nfo == *tvshow.nfo ]]; then
        poster=$(dirname "$nfo")/poster.jpg
    else
        cp /tmp/film.webm "${nfo%.nfo}.webm"
        poster="${nfo%.nfo}-poster.jpg"
    fi
    colour=$(( (colour + 47) % 360 ))
    ffmpeg -f lavfi -i "color=c=red:size=200x300,hue=h=$colour:s=0.6" -frames:v 1 "$poster"
done

mkdir -p /media/music/Artist/Album /clips
ffmpeg -f lavfi -i anullsrc=r=44100:cl=mono -t 5 -metadata title=Song "/media/music/Artist/Album/01 Song.flac"
mv /tmp/film.webm /clips/Everyday.webm
