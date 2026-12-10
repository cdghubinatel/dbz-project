# Diagnóstico de gestos do duelo

## 1. Intenção

Quando a carga ou o disparo não são reconhecidos, hoje o treino mostra apenas
`SINAL: mãos no quadril [✓/—]  braços esticados [✓/—]`. Isso separa pouco:
não diz se o modelo não viu os punhos, se a escala do tronco caiu para o
fallback, se o cotovelo passou do limiar ou se o tracker trocou a pessoa.

Esta rodada adiciona duas coisas:

- **Diagnóstico ao vivo** no treino, com a geometria que o serviço já calcula.
- **Gravação automática de landmarks** ao abrir o treino, para transformar uma
  sessão ruim em fixture de regressão depois.

O objetivo é responder, numa falha real, “o modelo viu?” → “a escala está
certa?” → “qual regra rejeitou?” sem adivinhar nem pedir para o jogador mudar
de posição às cegas.

## 2. Objetivos

- Mostrar no treino: confiança, track, FPS, tronco e sua origem, keypoints
  visíveis, confiança de punhos/quadris e ângulos dos cotovelos.
- Manter o protocolo v2 aditivo: jogo antigo ignora os campos novos; serviço
  antigo faz o treino mostrar “sem telemetria”.
- Gravar uma sessão de treino em JSONL, sem imagens, com coordenadas e scores.
- Permitir que os arquivos gravados virem fixtures Python com o mesmo código de
  classificação usado em produção.

## 3. Não-objetivos

- Não enviar keypoints brutos no UDP do jogo.
- Não gravar frames de câmera nem JPEG.
- Não criar uma tela de calibração nova.
- Não mudar limiares de gesto, regras de carga ou dano nesta rodada.
- Não persistir gravações para sempre: o arquivo é local e descartável.

## 4. Restrições

- Godot 4.7 C#, .NET 8; serviço Python existente.
- Protocolo v2 continua aceito por versões antigas: todo campo novo é opcional.
- `DUEL_AUTOPLAY`, `DUEL_KEYS`, replay e `DUEL_NO_SERVICE` continuam válidos.
- O detector `replay` não tem landmarks reais; nesse caso a gravação registra o
  estado derivado e marca keypoints como ausentes.
- A gravação não pode crescer sem limite nem impedir o treino de rodar.

## 5. Abordagens consideradas

| Tema | Opções | Escolha |
|---|---|---|
| Diagnóstico | (a) só campos atuais; (b) telemetria de geometria no protocolo | **(b)**. Os campos atuais não mostram tronco, keypoints nem cotovelos, que são os suspeitos reais. |
| Gravação | (a) sempre ao abrir o treino; (b) tecla F9; (c) variável de ambiente | **(a)**. O treino é curto e é exatamente o lugar onde o gesto falha; arquivo por sessão é simples de usar no totem. |
| O que gravar | (a) só o snapshot pós-tracker; (b) só as detecções brutas; (c) os dois | **(c)**. Só o snapshot esconde pessoas descartadas pelo gating; só o bruto perde track, slot e histerese. |
| Formato | (a) CSV; (b) JSONL | **(b)**. Mantém keypoints/scores aninhados e é fácil de ler/parsear sem schema rígido. |
| Local | (a) pasta do projeto; (b) `user://pose` | **(b)**. Não mistura dado de sessão com o repositório e funciona no totem. |

## 6. Desenho

### 6.1 Geometria compartilhada no Python

`tools/pose_service/gesture.py` ganha uma análise única:

```python
@dataclass(frozen=True)
class GestureAnalysis:
    hands_together: bool
    arms_extended: bool
    gesture: str
    torso_px: float | None
    torso_source: str          # "hips" | "fallback" | "none"
    visible_keypoints: int
    wrist_confidence: tuple[float, float]
    hip_confidence: tuple[float, float]
    elbow_degrees: tuple[float, float]
```

`analyze(keypoints, scores, threshold)` calcula tronco, confianças, ângulos e
flags uma vez. `hands_together`, `arms_extended` e `classify_gesture` continuam
existindo como wrappers para não quebrar testes e chamadas atuais.

Decisões de contrato:

- A geometria continua em **pixels**, porque é assim que `pose.py` chama hoje e
  `hands_raised` tem uma guarda em pixels. `torso_px` é convertido para fração
  da altura do frame na borda do detector (`torso` no payload/gravação).
- `wrist_confidence`/`hip_confidence` são os scores brutos, mesmo abaixo do
  limiar. É justamente isso que distingue “punho visto com 0.18” de “punho não
  visto”.
- `elbow_degrees` é calculado quando os três pontos têm coordenadas válidas,
  mesmo com score baixo; serve para diagnóstico. Ponto ausente vira `-1.0`.
- Keypoints e scores gravados são normalizados por largura/altura do frame.
  `width`/`height` vão no cabeçalho do JSONL para referência.
- `torso_source` é `hips` quando o quadril veio dos keypoints, `fallback`
  quando usou `HIP_FALLBACK * person_height`, e `none` quando não há escala.

O detector `pose` passa a preencher `Detection.diagnostics` com esse resumo e
`Detection.keypoints`/`Detection.scores` com os dados brutos. O tracker copia o
resumo e o estado `stale` para `TrackView`; keypoints/scores ficam só na
`Detection`, para a gravação, e **só o resumo vai no payload UDP**.

### 6.2 Protocolo v2

O frame ganha dois campos opcionais de estado:

```json
"telemetry": true,
"recording": "on"
```

- `telemetry`: o serviço sabe calcular o diagnóstico.
- `recording`: `on`, `off`, `full` ou `error`. O HUD usa isso em vez de adivinhar
  pelo argumento de lançamento.

Por pessoa, um objeto opcional:

```json
"diag": {
  "torso": 0.21,
  "torso_source": "hips",
  "visible": 14,
  "wrist_conf": [0.93, 0.91],
  "hip_conf": [0.72, 0.68],
  "elbow": [118.0, 124.0]
}
```

- `diag` ausente = serviço antigo ou detector sem geometria.
- `torso` é fração da altura do frame; `-1.0` quando não há escala.
- `wrist_conf`, `hip_conf` e `elbow` usam `-1.0` para ponto ausente.
- `DuelPerson` ganha `GestureDiagnostics? Diagnostics`; `DuelPoseFrame` ganha
  `Telemetry` e `Recording`.
- `DuelPoseProtocol` aceita `diag` nulo e limita valores a faixas seguras.
- O Genki Dama ignora os campos; o treino usa se existirem.

### 6.3 Painel do treino

Duas linhas novas abaixo de `SINAL:`:

```
DIAG: tronco 0.21 (quadril)  kp 14/17  conf 0.87  fps 20  track 3
PUNHOS 0.93/0.91  QUADRIS 0.72/0.68  COTOVELOS 118°/124°  gesto charging
```

- `torso_source` aparece como `quadril` ou `fallback`.
- Sem `telemetry`: `DIAG: sem telemetria (serviço antigo)`.
- Com `telemetry` e sem pessoa: `DIAG: aguardando pessoa`.
- Com `telemetry` e pessoa sem `diag`: `DIAG: sem geometria (replay)`.
- Valores fora do esperado ficam em laranja (tronco muito pequeno, confiança de
  punho baixa, cotovelo além do limiar de carga).
- A linha de gravação mostra o nome do arquivo e o estado de `recording`:
  `GRAVANDO`, `GRAVAÇÃO CHEIA`, `ERRO AO GRAVAR` ou `SEM GRAVAÇÃO`.

### 6.4 Gravação automática

Ao montar o serviço no `GestureTraining`, o jogo:

1. Cria `user://pose/` se não existir.
2. Gera `landmarks-YYYYMMDD-HHMMSS.jsonl`.
3. Passa `--record-landmarks "<caminho absoluto>"` (com aspas, pois o caminho
   do Godot contém espaço).

`--record-landmarks` é **só de linha de comando**: não entra no `ServiceConfig`,
não é salvo no JSON compartilhado e não contamina uma sessão futura. O caminho
é passado direto ao `PoseService`.

A montagem do caminho e do argumento fica em um helper puro
(`LandmarkRecording`) para ser testada sem cena ou serviço. O smoke de treino
usa serviço externo com a flag manualmente; a passagem real jogo→serviço é
coberta pelo teste do helper e pela verificação manual.

O serviço grava uma linha JSON por frame processado. A primeira linha é um
cabeçalho de sessão com `keypoint_threshold`, `min_visible_keypoints`,
`detector` e `created_at`. A linha de frame tem duas visões:

```json
{"v":1,"t":12.345,"fps":20.1,"status":"ok","width":1280,"height":720,
 "telemetry":true,"recording":"on",
 "raw":[
   {"box":[0.1,0.2,0.3,0.4],"conf":0.87,
    "keypoints":[[0.5,0.3],"..."],"scores":[0.9,"..."],
    "hands_together":false,"arms_extended":false,
    "diag":{"torso":0.21,"torso_source":"hips","visible":14,
    "wrist_conf":[0.93,0.91],"hip_conf":[0.72,0.68],"elbow":[118.0,124.0]}}
 ],
 "tracks":[
   {"id":3,"slot":"center","box":[0.1,0.2,0.3,0.4],"conf":0.87,
    "hands_together":false,"arms_extended":false,"stale":false,
    "gesture":"idle","charge":0.0,
    "diag":{"torso":0.21,"torso_source":"hips","visible":14,
    "wrist_conf":[0.93,0.91],"hip_conf":[0.72,0.68],"elbow":[118.0,124.0]}}
 ]}
```

Decisões de captura:

- `raw` é gravado **antes** do tracker: inclui pessoas que o gating/ROI/hits
  ainda vai descartar. Não tem `id` nem `slot`.
- `tracks` é o snapshot pós-tracker: tem `id`, `slot` e histerese.
- `tracks` **não** carrega keypoints. Em frame de miss/stale, `raw` fica vazio e
  `tracks` mantém a caixa/diagnóstico antigo com `"stale": true`; assim não se
  grava keypoint velho como se fosse atual.
- `raw` sem keypoints reais (replay) usa `"keypoints":[]`, `"scores":[]`; o
  `diag` fica ausente e o HUD mostra `sem geometria (replay)`.
- Cada linha é descarregada no disco; se o jogo cair, o trecho já gravado fica.
- Limite de 20 MB por sessão. Ao atingir, `recording` vira `full`, para de
  gravar e registra no log do serviço, sem derrubar o treino.
- O arquivo é fechado quando o serviço encerra ou a cena de treino sai.

### 6.5 Fixtures de regressão

Um utilitário em `tools/pose_service/tests/` (ou script pequeno) lê um JSONL,
seleciona intervalos e gera um JSON de **fixture de análise**, não um replay do
`ReplayDetector`:

```json
{
  "threshold": 0.30,
  "frames": [
    {"keypoints": [[...]], "scores": [...],
     "expect": {"hands_together": true, "arms_extended": false}}
  ]
}
```

- O `threshold` vem do cabeçalho do JSONL (o serviço grava a configuração
  efetiva no início da sessão).
- O ground truth é o flag **bruto** de `raw` (`hands_together`/`arms_extended`),
  não o `gesture` pós-histerese. A histerese é testada no tracker, não na
  geometria.
- Se um frame não tiver keypoints reais, o utilitário o ignora.
- O arquivo bruto não é commitado. Só entra no repositório um fixture reduzido e
  anonimizado, quando ele reproduzir um bug real.

## 7. Arquivos tocados

- `tools/pose_service/gesture.py`: `GestureAnalysis` e `analyze`.
- `tools/pose_service/pose.py`: preenche diagnóstico e landmarks.
- `tools/pose_service/tracker.py`: carrega diagnóstico/landmarks no `TrackView`.
- `tools/pose_service/service.py`: grava JSONL bruto + tracks.
- `tools/pose_service/cli.py`: `--record-landmarks` (transiente, não persistido).
- `tools/pose_service/tests/test_gesture.py`: geometria e fallback.
- `tools/pose_service/tests/test_landmarks.py`: cabeçalho, frames, limite e
  estado `recording`.
- `scripts/shared/input/DuelPoseProtocol.cs`: `GestureDiagnostics`, `Telemetry`
  e `Recording`.
- `scripts/games/duel/GestureTraining.cs`: painel, caminho e argumento.
- `scripts/games/duel/LandmarkRecording.cs`: helper puro de caminho/argumento.
- `GenkiDama.Tests/LandmarkRecordingTests.cs`: nome, pasta e aspas do argumento.
- `GenkiDama.Tests/DuelPoseProtocolTests.cs`: `diag` presente/ausente e campos
  de estado.
- `tests/duel_training_smoke_test.sh`: serviço externo com `--record-landmarks`,
  arquivo gerado e HUD sem quebra.
- `docs/duel.md`: como usar o painel e achar os arquivos.

## 8. Verificação

- Python: análise de gesto com pernas cortadas, quadril visível e fallback;
  confianças/ângulos brutos; normalização de keypoints; gravação, cabeçalho,
  limite de tamanho e estados `recording`.
- Python: `raw` contém pessoa descartada pelo tracker; `tracks` não repete
  keypoints em frame de miss/stale.
- C#: parse de `diag`, ausência, `-1.0`, `telemetry`/`recording` e
  compatibilidade v1.
- C#: `LandmarkRecording` gera `user://pose/landmarks-*.jsonl` e argumento com
  aspas.
- Python: `--record-landmarks` não aparece em `ServiceConfig` salvo.
- Smoke de treino: replay sem keypoints grava arquivo, grava cabeçalho e mantém
  o HUD; serviço externo recebe a flag manualmente.
- Smoke do duelo e autoplay continuam passando.
- Verificação manual: abrir o treino, ver as duas linhas, conferir o arquivo em
  `user://pose/`.
