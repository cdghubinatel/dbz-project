#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-duel-menu-smoke.log"

echo "== Build =="
dotnet build "$PROJECT_ROOT/DBZ Project.sln" -v q --nologo

echo "== Menu do Duelo headless =="
"$GODOT_BIN" \
  --headless \
  --path "$PROJECT_ROOT" \
  scenes/games/duel/DuelMenu.tscn \
  --quit-after 300 \
  2>&1 | tee "$LOG"

grep -q "DuelMenu: 5 modos carregados" "$LOG"

if grep -qE "^(ERROR|SCRIPT ERROR)" "$LOG"; then
  echo "Duel menu smoke falhou: erros de script no log." >&2
  exit 1
fi

echo "Duel menu smoke OK: ficha e modos montados sem erros."
