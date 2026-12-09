#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-training-smoke.log"
TOKEN="training-smoke-$$"

DUEL_NO_SERVICE=1 DUEL_SESSION_TOKEN="$TOKEN" \
  "$GODOT_BIN" --headless --path "$ROOT" \
  scenes/games/duel/GestureTraining.tscn --quit-after 1200 \
  >"$LOG" 2>&1 &
GODOT_PID=$!

cleanup() {
  kill "${SERVICE_PID:-}" 2>/dev/null || true
  wait "${SERVICE_PID:-}" 2>/dev/null || true
  kill "$GODOT_PID" 2>/dev/null || true
  wait "$GODOT_PID" 2>/dev/null || true
}
trap cleanup EXIT

sleep 1
PYTHONPATH="$ROOT/tools" python3 "$ROOT/tools/run_pose_service.py" \
  --source none --detector replay --replay "$ROOT/replays/kamehameha_duel.json" \
  --duel-slots single --fps 24 --duration 30 --control-port 5007 \
  --session-token "$TOKEN" >/tmp/genki-dama-training-service.log 2>&1 &
SERVICE_PID=$!

wait "$GODOT_PID"

grep -q "Treino: carga detectada" "$LOG"
grep -q "Treino: disparo detectado" "$LOG"
grep -q 'GET /preview.jpg HTTP/1.1' /tmp/genki-dama-training-service.log

if grep -qE "^(ERROR|SCRIPT ERROR)" "$LOG"; then
  echo "Treino smoke falhou: erros de script no log." >&2
  exit 1
fi

echo "Treino smoke OK."
