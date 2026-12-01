#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ -z "${PYTHON:-}" && -x "$ROOT/.venv/bin/python" ]]; then
  PYTHON="$ROOT/.venv/bin/python"
else
  PYTHON="${PYTHON:-python3}"
fi
export GENKI_POSE_CONFIG="${GENKI_POSE_CONFIG:-${TMPDIR:-/tmp}/genki-dama-pose-test-config.json}"
rm -f "$GENKI_POSE_CONFIG"

echo "== Sintaxe =="
"$PYTHON" -m py_compile \
  "$ROOT/tools/setup_pose_env.py" \
  "$ROOT/tools/run_totem.py" \
  "$ROOT/tools/run_pose_service.py" \
  "$ROOT/tools/calibrate_roi.py" \
  "$ROOT/tools/pose_service"/*.py

echo "== Testes unitários =="
PYTHONPATH="$ROOT/tools" "$PYTHON" -m unittest discover \
  -s "$ROOT/tools/pose_service/tests" \
  -t "$ROOT/tools"

echo "== CLI em modo replay =="
"$PYTHON" "$ROOT/tools/run_pose_service.py" \
  --source none \
  --detector replay \
  --replay "$ROOT/replays/participation_ready.json" \
  --fps 30 \
  --warmup 0 \
  --duration 1 \
  --dry-run \
  --no-control \
  --quiet

echo "Pose service OK: sintaxe, testes e CLI."
