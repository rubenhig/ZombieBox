#!/usr/bin/env bash
# Uso: run.sh <puerto> <segundos> <argumentos de red...>   Servidor y dos bots.
cd "$(dirname "$0")/../.."; port=$1; secs=$2; shift 2
sc=res://prototypes/netcode/NetSpike.tscn; dir=$(mktemp -d)
"$GODOT" --headless --path . $sc -- --role server --port $port --seconds $((secs+1)) "$@" >$dir/s.log 2>&1 & s=$!
sleep 1.5
for i in 1 2; do "$GODOT" --headless --path . $sc -- --bot --port $port --seconds $secs "$@" >$dir/c$i.log 2>&1 & done
wait
{ echo "## $*"; for f in s c1 c2; do grep -E 'RESULT|TRACE|Exception' $dir/$f.log | sed "s/^/$f /"; done; } > "${OUT:-/dev/stdout}"
