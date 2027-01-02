#!/usr/bin/env bash
# Una cadena de explosiones y un muñeco entre 40 zombies: lo que cuestan y que hacen lo que deben (~25 s).
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
"$GODOT" --headless --path . -- --single-player --mode zombies --bots 3 --probe z-chain 2>&1 \
  | grep -E '^(CADENA|MUÑECO|GRANADA|PROBE|ERROR|SCRIPT ERROR)|Exception|   at ' | tee /dev/stderr | grep -q '^PROBE z-chain: OK'
