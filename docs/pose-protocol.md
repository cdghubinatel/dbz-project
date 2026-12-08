# Protocolo do serviço de pose

Este documento define o contrato entre o serviço de visão computacional e o
Godot. A implementação do modelo/câmera fica fora do jogo; o jogo consome
apenas o estado estabilizado descrito aqui.

## Transporte

- UDP local para `127.0.0.1:5005`.
- Frequência sugerida: **10–15 Hz**.
- Cada datagrama é um JSON UTF-8 de até 64 KB.
- O serviço deve enviar o mesmo formato continuamente, inclusive quando não
  há pessoas.

## Mensagem

```json
{
  "v": 1,
  "seq": 1042,
  "status": "ok",
  "detected": 30,
  "raised": 22,
  "fps": 12.4,
  "people": [
    { "id": 7, "raised": true, "conf": 0.91, "box": [0.31, 0.42, 0.12, 0.46] }
  ]
}
```

### Campos obrigatórios

| Campo | Tipo | Descrição |
|---|---|---|
| `v` | int | Versão do protocolo. Atualmente `2`. |
| `seq` | int | Sequência crescente; usada para diagnóstico e para detectar reinício. |
| `status` | string | `ok`, `warming_up`, `stale` ou `offline`. |
| `detected` | int | Pessoas elegíveis na área de participação. |
| `raised` | int | Pessoas com as mãos levantadas, já estabilizadas pelo tracker. |

### Campos opcionais

| Campo | Tipo | Descrição |
|---|---|---|
| `fps` | float | FPS de inferência do serviço. |
| `session` | string | Token de sessão opcional; o jogo só aceita pacotes com o token que ele mesmo gerou. |
| `people` | array | Tracks individuais para debug/overlay futuro. |

`raised` deve ser sempre menor ou igual a `detected`. O jogo também faz esse
clamp defensivamente.

## Estados

- `warming_up`: o serviço iniciou, mas ainda não tem uma inferência válida.
- `ok`: câmera e inferência saudáveis.
- `stale`: os dados estão atrasados; o jogo pausa a energia, mas mantém a
  última contagem visível.
- `offline`: o serviço perdeu a câmera ou está inacessível; o jogo zera a
  contagem e mostra “SENSOR OFFLINE”.

O jogo também deriva `stale` e `offline` pelo tempo desde o último datagrama:

- `StaleAfterSeconds = 1.0` — dados atrasados.
- `OfflineAfterSeconds = 3.0` — dados considerados perdidos.
- `WarmupTimeoutSeconds = 5.0` — tempo máximo sem o primeiro pacote.

## Responsabilidades do serviço

1. Abrir a câmera e manter uma captura estável.
2. Aplicar a ROI/área de participação.
3. Detectar pessoas e estimar pose ou classificar “braços levantados”.
4. Aplicar tracker, histerese e estabilização de contagem.
5. Enviar `detected` e `raised` já estáveis.
6. Reportar `warming_up`, `stale` e `offline` de forma explícita.

## Responsabilidades do jogo

1. Receber e validar o JSON.
2. Aplicar staleness e status na HUD.
3. Pausar a energia quando a fonte não estiver `ok`.
4. Calcular porcentagem, gate, cap e energia.

## Serviço local

O harness fica em `tools/pose_service/` e cobre captura, ROI, filtros,
tracker, histerese, detector de pose e publicação UDP. O detector principal usa
RTMPose/RTMDet via `rtmlib` (Apache-2.0) com ONNX Runtime.

Fluxo:

```text
câmera/vídeo
    -> FrameSource
    -> Detector (modelo)
    -> ROI + confiança + altura mínima
    -> Tracker (IoU + confirmação + histerese)
    -> ProtocolFrame
    -> UDP 127.0.0.1:5005
    -> Godot
```

### Executar

O padrão é o detector de replay, sem câmera:

```bash
.venv/bin/python tools/run_pose_service.py \
  --source none \
  --detector replay \
  --replay replays/participation_ready.json \
  --fps 12
```

Com a câmera e o modelo completo:

```bash
.venv/bin/python tools/run_pose_service.py \
  --source camera \
  --camera-index 0 \
  --detector pose \
  --pose-mode lightweight \
  --pose-device cpu
```

Sem o modelo, o detector `null` abre a câmera e mostra a ROI (útil para
enquadrar):

```bash
.venv/bin/python tools/run_pose_service.py \
  --source camera \
  --camera-index 0 \
  --detector null \
  --preview
```

`--print-config` mostra a configuração efetiva, `--save-config ARQUIVO` grava,
`--dry-run` não envia UDP, `--duration`/`--max-frames` limitam a execução e
`--no-control` desativa a API do menu.

### Configuração

O exemplo completo fica em `tools/pose_service/config.example.json`.

| Campo | Padrão | Efeito |
|---|---|---|
| `fps` | `12` | Cadência de publicação. |
| `source` | `none` | `camera`, `video` ou `none`. |
| `detector` | `replay` | `replay`, `null` ou `pose`. |
| `pose_mode` | `lightweight` | `lightweight`, `balanced` ou `performance`. |
| `pose_device` | `cpu` | `cpu` ou `cuda`. |
| `keypoint_threshold` | `0.30` | Confiança mínima de cada keypoint COCO. |
| `hand_margin` | `0.08` | Margem acima do ombro para contar a mão levantada. |
| `min_visible_keypoints` | `6` | Keypoints visíveis para considerar uma pessoa. |
| `pose_padding` | `0.05` | Folga da caixa derivada dos keypoints. |
| `roi` | `[0,0,1,1]` | Área de participação normalizada. |
| `min_box_height` | `0.06` | Altura mínima da caixa em relação ao frame. |
| `min_confidence` | `0.35` | Confiança mínima do detector. |
| `track_iou` | `0.30` | IoU mínimo para associar a mesma pessoa. |
| `track_max_age` | `5` | Frames sem detecção antes de remover a pessoa. |
| `track_min_hits` | `3` | Detecções consecutivas para confirmar a pessoa. |
| `raised_on_frames` | `3` | Frames consecutivos para marcar “mãos levantadas”. |
| `raised_off_frames` | `5` | Frames consecutivos para desmarcar. |
| `control_enabled` | `true` | Inicia a API HTTP do menu. |
| `control_port` | `5006` | Porta da API de controle. |
| `camera_scan_max` | `5` | Maior índice testado ao listar câmeras. |

Sem `--config`, o serviço usa o caminho persistente padrão:
`~/.config/genki-dama/pose_service.json` no Linux ou
`%APPDATA%\genki-dama\pose_service.json` no Windows. `GENKI_POSE_CONFIG`
sobrescreve o caminho.

### Calibrar a ROI

Pelo menu do jogo, abra **CONFIGURAÇÕES → CÂMERA → CALIBRAR ÁREA**. A janela usa
o frame da câmera ativa e salva a ROI no arquivo persistente do serviço.

A ferramenta standalone continua disponível:

```bash
.venv/bin/python tools/calibrate_roi.py \
  --source camera \
  --camera-index 0 \
  --config ~/.config/genki-dama/pose_service.json
```

Arraste o retângulo, confirme com `Enter` e cancele com `Esc`. A ROI é salva
normalizada e passa a ser usada pelo serviço e pelo preview.

### API de controle

O serviço inicia uma API HTTP em `127.0.0.1:5006` (desative com `--no-control`).
Ela existe para a tela de configurações do jogo e não deve ser exposta na rede.

| Método | Rota | Corpo | Efeito |
|---|---|---|---|
| `GET` | `/status` | — | Estado, contagens, ROI, câmera, erros, sequência e uptime. |
| `GET` | `/health` | — | Resposta leve com `ok`, `status` e `seq` para watchdog. |
| `GET` | `/cameras` | — | Índices de câmera que abrem e entregam frame. |
| `POST` | `/camera` | `{"index": 0}` | Agenda a troca de câmera para o próximo frame. |
| `POST` | `/roi` | `{"roi": [x,y,w,h]}` | Agenda a nova ROI normalizada. |
| `POST` | `/calibrate` | `{}` | Abre a janela de calibração no serviço. |

As operações `POST` respondem `202` e são aplicadas no próximo frame. Câmera e
ROI confirmadas são persistidas imediatamente no arquivo de configuração. Se a
câmera não abrir, o serviço mantém a fonte anterior e reporta `control_error`.

### Supervisor do totem

Para operação, use `tools/run_totem.py`. Ele sobe o serviço e o Godot, monitora
`/status`, reinicia o serviço em caso de queda, travamento ou `offline`
persistente e grava logs rotativos em `logs/`.

```bash
python3 tools/run_totem.py
python3 tools/run_totem.py --no-godot --windowed
python3 tools/run_totem.py --config ~/.config/genki-dama/pose_service.json
```

O menu principal também consulta `/status` a cada dois segundos e mostra o
estado real do sensor no topo da tela.

### Contrato do detector

Um detector novo precisa apenas devolver caixas normalizadas:

```python
from pose_service.tracker import Detection


class MeuDetector:
    status = "ok"

    def detect(self, frame, now: float) -> list[Detection]:
        return [
            Detection(
                box=(0.10, 0.20, 0.30, 0.80),
                raised=True,
                confidence=0.92,
            )
        ]

    def close(self) -> None:
        pass
```

- `box`: `(x1, y1, x2, y2)` em coordenadas normalizadas do frame.
- `raised`: pessoa com pelo menos uma mão levantada.
- `confidence`: 0..1.
- `status`: `ok`, `warming_up`, `stale` ou `offline`.

O serviço aplica ROI, altura, confiança, associação, confirmação e histerese.
Depois de implementar o detector, registre-o em `create_detector`
(`tools/pose_service/detectors.py`) e passe o nome em `--detector`.

### Dependências

O núcleo e os testes usam apenas a biblioteca padrão. Câmera, vídeo, preview e
o detector de pose usam `opencv-contrib-python`, `rtmlib` e ONNX Runtime,
instalados em um ambiente virtual do projeto:

```bash
python3 tools/setup_pose_env.py
source .venv/bin/activate
```

No Windows: `py tools\setup_pose_env.py`.

Manual, sem o script (o rtmlib precisa de `--no-deps`):

```bash
uv venv .venv
uv pip install --python .venv/bin/python -r requirements.txt
uv pip install --python .venv/bin/python --no-deps rtmlib
```

Sem `uv`: `python3 -m venv .venv` e `.venv/bin/pip` nos mesmos comandos.
Se o OpenCV não estiver no interpretador usado, o serviço mostra o caminho do
ambiente em vez de tentar instalar pacotes no Python do sistema.

Não instale `opencv-python` junto de `opencv-contrib-python`: os dois fornecem o
módulo `cv2` e o conflito remove `cv2.dnn`, que o rtmlib usa. Os modelos ficam
em `~/.cache/rtmlib` e são baixados na primeira execução.

## Teste sem câmera

Com o jogo fechado, inicie o replay contínuo:

```bash
.venv/bin/python tools/run_pose_service.py \
  --source none \
  --detector replay \
  --replay replays/participation_ready.json \
  --fps 12
```

Depois abra a cena de câmera no Godot:

```bash
"$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" \
  --path . scenes/games/genki-dama/MainCamera.tscn
```

Para simular variação de participação, use
`--replay replays/participation_demo.json` ou o stub mínimo:

```bash
python3 tools/pose_service_stub.py --vary
```

Para testar `offline`, pare o serviço e aguarde três segundos; a HUD deve
mostrar `SENSOR OFFLINE`.

### Testes automatizados

```bash
./tests/pose_service_test.sh
GODOT_BIN="/caminho/para/Godot_v4.7.2-stable_mono_linux.x86_64" \
  ./tests/pose_service_e2e_test.sh
```

O primeiro roda sintaxe, 88 testes unitários e o CLI. O segundo sobe o serviço
de replay e a cena `MainCamera.tscn` em headless e verifica o gate, as fases e
a tela de resultado.

## Privacidade

O serviço deve processar tudo localmente, não gravar frames e não enviar
imagens para a rede. Apenas contagens e tracks anônimos trafegam no UDP local.

## Sessão e isolamento

A porta **5005 aceita pacotes de qualquer processo local**. Para o duelo, o jogo
gera um `session` aleatório e passa `--session-token` ao serviço; pacotes com
token diferente são descartados. Replays externos precisam do mesmo token
(`DUEL_SESSION_TOKEN`). Sem isso, um serviço de teste esquecido pode dirigir a
partida — foi exatamente o que aconteceu em desenvolvimento.

## Versão 2: gesto de duelo

O protocolo v2 é **aditivo**. Os campos do topo (`v`, `seq`, `status`,
`detected`, `raised`, `fps`) não mudam; cada item de `people` ganha:

| Campo | Tipo | Descrição |
|---|---|---|
| `slot` | string | `center` (CPU), `left`/`right` (2 jogadores). Ausente quando `duel_slots = "off"`. |
| `gesture` | string | `idle`, `charging`, `firing` ou `fizzle`. |
| `charge` | float | 0..1; carga corrente (volta a 0 depois do disparo). |
| `fire_seq` | int | Incrementa a cada disparo válido; o jogo age na mudança. |
| `fire_charge` | float | 0..1; carga do último disparo, mantida após o `firing` terminar para o jogo não perdê-la em câmeras lentas. |
| `hands_together` | bool | Pose de carga detectada no frame (diagnóstico/treino). |
| `arms_extended` | bool | Pose de disparo detectada no frame (diagnóstico/treino). |

O cliente C# aceita `v` 1 e 2. Um frame v1 continua sendo lido como antes, e
campos desconhecidos são ignorados — o Genki Dama não muda.

### Regras do gesto

- **Carga (`charging`)**: mãos juntas na altura do quadril, braços dobrados,
  por `duel_gesture_on_frames` frames consecutivos.
- **Disparo (`firing`)**: braços estendidos na altura do peito (à frente ou
  para os lados), cotovelos ≥ 132°, por `duel_gesture_on_frames` frames.
  Também vale levantar as duas mãos acima dos ombros e afastá-las.
- A carga sobe `1 / duel_charge_seconds` por segundo enquanto a pose de carga é
  mantida (inclusive durante a contagem do round) e decai
  `duel_charge_decay_per_second` por segundo fora dela.
- Disparo com carga abaixo de `duel_min_charge` vira `fizzle`: não incrementa
  `fire_seq` e o jogo aplica 0 de dano.
- `firing` permanece publicado por `duel_fire_hold_seconds` para o jogo não
  perder a borda em 12 Hz.

### Slots

- `duel_slots = "off"`: nenhum slot, comportamento do Genki Dama.
- `"single"`: publica apenas o maior track (área × confiança) como `center`.
- `"left_right"`: metade esquerda/direita com zona morta de 3% no centro e
  memória do lado anterior, no máximo um track por slot.

### Replay

`replays/kamehameha_duel.json` roteiriza a carga e o disparo com as mesmas
flags que o detector real calcula (`hands_together`, `arms_extended`), então a
histerese e a máquina de estados são exercitadas sem câmera:

```bash
PYTHONPATH=tools python3 tools/run_pose_service.py \
  --source none --detector replay --replay replays/kamehameha_duel.json \
  --duel-slots left_right --fps 30 --duration 6 --dry-run --no-control
```
