#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-network-security.log"

GENKI_DEBUG_TOKEN=1 "$GODOT_BIN" \
  --headless \
  --path "$PROJECT_ROOT" \
  tests/NetworkProbe.tscn \
  --quit-after 1800 \
  >"$LOG" 2>&1 &

SERVER_PID=$!

cleanup() {
  kill "$SERVER_PID" 2>/dev/null || true
  sleep 0.3
  kill -9 "$SERVER_PID" 2>/dev/null || true
  wait "$SERVER_PID" 2>/dev/null || true
}
trap cleanup EXIT

for _ in $(seq 1 50); do
  grep -q "servidores iniciados" "$LOG" && break
  sleep 0.2
done

if ! grep -q "servidores iniciados" "$LOG"; then
  cat "$LOG"
  exit 1
fi

LAN_IP="$(ip route get 1.1.1.1 2>/dev/null | awk '{for (i=1; i<=NF; i++) if ($i == "src") { print $(i+1); exit }}')"
[ -n "$LAN_IP" ] || LAN_IP="127.0.0.1"

TOKEN="$(grep -o 'token de depuração = [0-9a-f]*' "$LOG" | head -1 | awk '{print $NF}')"

status() {
  curl -sS --max-time 5 -o /dev/null -w '%{http_code}' "$@"
}

echo "== Cabeçalhos =="
HEADERS="$(curl -sS --max-time 5 -D - -o /dev/null http://127.0.0.1:18080/)"
grep -qi '^Content-Security-Policy:' <<<"$HEADERS"
grep -qi '^X-Content-Type-Options: nosniff' <<<"$HEADERS"
grep -qi '^X-Frame-Options: DENY' <<<"$HEADERS"

sleep 1.1
echo "== Loopback sem token =="
[ "$(status -X POST -H 'Content-Type: application/json' \
  -d '{"client_id":"security01","raised":1}' \
  http://127.0.0.1:18080/api/raise)" = "200" ]

if [ "$LAN_IP" != "127.0.0.1" ]; then
  sleep 1.1
  echo "== LAN sem token =="
  [ "$(status -X POST -H 'Content-Type: application/json' \
    -d '{"client_id":"security01","raised":1}' \
    "http://$LAN_IP:18080/api/raise")" = "403" ]

  sleep 1.1
  echo "== LAN com token do QR =="
  [ -n "$TOKEN" ]
  [ "$(status -X POST -H 'Content-Type: application/json' \
    -H "X-Genki-Token: $TOKEN" \
    -d '{"client_id":"security01","raised":1}' \
    "http://$LAN_IP:18080/api/raise")" = "200" ]

  sleep 1.1
  echo "== LAN total sem token =="
  [ "$(status "http://$LAN_IP:18080/api/total")" = "403" ]

  sleep 1.1
  echo "== LAN com content-type inválido =="
  [ "$(status -X POST -H 'Content-Type: text/plain' \
    -d '{"client_id":"security01","raised":1}' \
    "http://$LAN_IP:18080/api/raise")" = "415" ]
fi

sleep 1.1
echo "== Rate limit =="
CODES="$(for _ in $(seq 1 20); do
  status http://127.0.0.1:18080/api/total
  echo
done)"
grep -qx '429' <<<"$CODES"

echo "Network security OK: headers, token, content-type e rate limit."
