#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
sample=$(mktemp)
trap 'rm -f "$sample"' EXIT
ffmpeg -loglevel error -f lavfi -i flite=text=pause:voice=rms -af adelay=200,apad=pad_dur=0.4 -ar 16000 -f f32le - > "$sample"
echo "cf55b701953923950abf702f0039e30281a181e1844d7942273dba9fdcd6dc1f  $sample" | sha256sum -c - >&2
dotnet build -c Release >&2
dotnet run -c Release --no-build -- "$sample" "$@"
