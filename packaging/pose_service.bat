@echo off
rem Inicia o servico de pose. Na primeira execucao, cria o .venv e instala as
rem dependencias (requer Python 3 e acesso a internet).
setlocal

set "ROOT=%~dp0"
set "PY=%ROOT%.venv\Scripts\python.exe"

if exist "%PY%" goto run

echo [pose] Ambiente Python ausente; instalando dependencias (primeira execucao)...
where py >nul 2>nul
if %errorlevel%==0 (
  py -3 "%ROOT%tools\setup_pose_env.py"
) else (
  python "%ROOT%tools\setup_pose_env.py"
)

if not exist "%PY%" (
  echo [pose] ERRO: falha ao criar o ambiente Python em %ROOT%.venv
  exit /b 1
)

:run
"%PY%" "%ROOT%tools\run_pose_service.py" %*
