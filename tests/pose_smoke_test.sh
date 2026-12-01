#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-pose-smoke.log"

python3 "$PROJECT_ROOT/tools/pose_service_stub.py" \
  --detected 30 \
  --raised 22 \
  --fps 15 \
  >/tmp/genki-dama-pose-stub.log 2>&1 &
STUB_PID=$!

cleanup() {
  kill "$STUB_PID" 2>/dev/null || true
  wait "$STUB_PID" 2>/dev/null || true
}
trap cleanup EXIT

sleep 0.5

"$GODOT_BIN" \
  --headless \
  --path "$PROJECT_ROOT" \
  scenes/games/genki-dama/MainCamera.tscn \
  --quit-after 300 \
  2>&1 | tee "$LOG"

grep -q "PoseInput: ouvindo UDP" "$LOG"
grep -q "PoseInput: status Ok" "$LOG"

echo "Pose smoke OK: UDP, status e contagem recebidos."
