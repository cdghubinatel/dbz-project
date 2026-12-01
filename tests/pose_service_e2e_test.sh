#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
if [[ -z "${PYTHON:-}" && -x "$ROOT/.venv/bin/python" ]]; then
  PYTHON="$ROOT/.venv/bin/python"
else
  PYTHON="${PYTHON:-python3}"
fi
GODOT_LOG="${TMPDIR:-/tmp}/genki-dama-pose-e2e-godot.log"
SERVICE_LOG="${TMPDIR:-/tmp}/genki-dama-pose-e2e-service.log"
export GENKI_POSE_CONFIG="${GENKI_POSE_CONFIG:-${TMPDIR:-/tmp}/genki-dama-pose-e2e-config.json}"
rm -f "$GENKI_POSE_CONFIG"

"$GODOT_BIN" \
  --headless \
  --path "$ROOT" \
  scenes/games/genki-dama/MainCamera.tscn \
  --quit-after 12000 \
  >"$GODOT_LOG" 2>&1 &
GODOT_PID=$!

cleanup() {
  kill "$GODOT_PID" 2>/dev/null || true
  if [[ -n "${SERVICE_PID:-}" ]]; then
    kill "$SERVICE_PID" 2>/dev/null || true
    wait "$SERVICE_PID" 2>/dev/null || true
  fi
  wait "$GODOT_PID" 2>/dev/null || true
}
trap cleanup EXIT

sleep 2

"$PYTHON" "$ROOT/tools/run_pose_service.py" \
  --source none \
  --detector replay \
  --replay "$ROOT/replays/participation_ready.json" \
  --fps 12 \
  --warmup 0 \
  --duration 150 \
  --no-control \
  --quiet \
  >"$SERVICE_LOG" 2>&1 &
SERVICE_PID=$!

wait "$GODOT_PID"

grep -q "PoseInput: ouvindo UDP" "$GODOT_LOG"
grep -q "PoseInput: status Ok" "$GODOT_LOG"
grep -qE "EnergyManager: gate liberado \((2[4-9]|30)/30, (8[0-9]|9[0-9]|100)% com as mãos\)" "$GODOT_LOG"
grep -q "GameUI: resultado exibido" "$GODOT_LOG"

echo "Pose e2e OK: serviço UDP -> Godot -> gate -> resultado."
