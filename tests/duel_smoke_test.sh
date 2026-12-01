#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-duel-smoke.log"

echo "== Build =="
dotnet build "$PROJECT_ROOT/DBZ Project.sln" -v q --nologo

echo "== Duelo em autoplay headless =="
DUEL_AUTOPLAY=1 "$GODOT_BIN" \
  --headless \
  --path "$PROJECT_ROOT" \
  scenes/games/duel/Duel.tscn \
  --quit-after 6000 \
  2>&1 | tee "$LOG"

grep -q "Duel: round iniciado" "$LOG"
grep -qE "Duel: dano em .* HP ([0-9]|[1-9][0-9])\.$" "$LOG"
grep -q "Duel: resultado" "$LOG"

if grep -qE "^(ERROR|SCRIPT ERROR)" "$LOG"; then
  echo "Duelo smoke falhou: erros de script no log." >&2
  exit 1
fi

echo "Duelo smoke OK: round, dano e fluxo."
