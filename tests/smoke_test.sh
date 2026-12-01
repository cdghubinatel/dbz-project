#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-smoke.log"

echo "== Build =="
dotnet build "$PROJECT_ROOT/DBZ Project.sln" -v q --nologo

echo "== Replay headless =="
"$GODOT_BIN" \
  --headless \
  --path "$PROJECT_ROOT" \
  scenes/games/genki-dama/MainReplay.tscn \
  --quit-after 12000 \
  2>&1 | tee "$LOG"

grep -q "EnergyManager: gate liberado" "$LOG"
grep -q "GameUI: resultado exibido" "$LOG"

echo "Smoke OK: build, gate, fases e resultado."
