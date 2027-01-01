# Jellyfin with a small library of generated videos. Used by the tests and by scripts/try.ps1,
# which copy the built plugin to /plugin and run setup.sh once it has started.
FROM jellyfin/jellyfin:12.4
COPY media /media
COPY generate-videos.sh /test/
RUN bash /test/generate-videos.sh && mkdir -p /plugin
COPY start.sh setup.sh /test/
ENTRYPOINT ["bash", "/test/start.sh"]
