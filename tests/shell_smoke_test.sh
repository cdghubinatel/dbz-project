#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-shell-smoke.log"

echo "== Build =="
dotnet build "$PROJECT_ROOT/DBZ Project.sln" -v q --nologo

echo "== Seletor de jogos headless =="
"$GODOT_BIN" \
  --headless \
  --path "$PROJECT_ROOT" \
  scenes/shell/GameSelect.tscn \
  --quit-after 300 \
  2>&1 | tee "$LOG"

grep -qE "GameSelect: [1-9][0-9]* jogo" "$LOG"
grep -q -- "--config" "$LOG"

if grep -qE "^(ERROR|SCRIPT ERROR)" "$LOG"; then
  echo "Shell smoke falhou: erros de script no log." >&2
  exit 1
fi

echo "Shell smoke OK: catálogo carregado sem erros."
