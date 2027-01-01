#!/bin/bash
# Installs the plugin and starts Jellyfin.
set -euo pipefail
mkdir -p /config/plugins/PrerollPlus
cp /plugin/*.dll /plugin/*.png /plugin/meta.json /config/plugins/PrerollPlus/
exec /jellyfin/jellyfin
