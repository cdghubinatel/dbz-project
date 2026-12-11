#!/usr/bin/env bash
# Inicia o serviço de pose. Na primeira execução, cria o .venv e instala as
# dependências (requer Python 3 e acesso à internet).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PY="$ROOT/.venv/bin/python"

if [ ! -x "$PY" ]; then
  echo "[pose] Ambiente Python ausente; instalando dependências (primeira execução)..." >&2

  if command -v python3 >/dev/null 2>&1; then
    PYTHON=python3
  elif command -v python >/dev/null 2>&1; then
    PYTHON=python
  else
    echo "[pose] ERRO: Python 3 não encontrado. Instale python3 e tente novamente." >&2
    exit 127
  fi

  "$PYTHON" "$ROOT/tools/setup_pose_env.py"
fi

if [ ! -x "$PY" ]; then
  echo "[pose] ERRO: falha ao criar o ambiente Python em $ROOT/.venv" >&2
  exit 1
fi

exec "$PY" "$ROOT/tools/run_pose_service.py" "$@"
