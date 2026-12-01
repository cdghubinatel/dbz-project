# Protocolo v2 e Gesto de Duelo — Plano de Implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fazer o serviço de pose classificar o gesto de Kamehameha por pessoa (carga e disparo), publicar `slot`/`gesture`/`charge`/`fire_seq` no protocolo v2 e consumir isso no C#, sem mudar o comportamento do Genki Dama.

**Architecture:** Geometria e máquina de estados ficam em módulos Python puros (`gesture.py`, `duel_state.py`, `slots.py`), integrados ao `Tracker` existente. O replay entrega as mesmas flags que o detector real calcula, então o caminho de histerese é exercitado de verdade. O protocolo v2 é aditivo: os campos v1 continuam iguais e o parser C# aceita v1 e v2.

**Tech Stack:** Python 3, unittest, UDP/JSON; C# `net8.0`, System.Text.Json, NUnit.

**Spec:** `docs/superpowers/specs/2026-12-01-dbz-project-duel-design.md` (seções 7.4, 7.5 e 7.7)

## Global Constraints

- Não alterar o comportamento do Genki Dama: `detected`/`raised` e o gate continuam idênticos.
- Protocolo v1 deve continuar aceito pelo C#; v2 é aditivo.
- Todos os valores de configuração têm padrão e são limitados por `sanitize()`.
- Testes Python rodam com `PYTHONPATH=tools python3 -m unittest discover -s tools/pose_service/tests -t tools`.
- Build C# com 0 avisos; `dotnet test "DBZ Project.sln"` verde.
- Nada de keypoints no Godot: ele só consome estado estabilizado.

## Review Focus

- Jogador com keypoints ausentes ou fora do quadro → gesto vira `idle` e a carga decai, sem exceção.
- Gestos alternando a cada frame (mãos trêmulas) → a histerese impede `fire_seq` de disparar repetido.
- Disparo abaixo da carga mínima → `fizzle`, 0 de dano, sem incrementar `fire_seq`.
- Dois jogadores cruzando o centro → slot não troca dentro da zona morta.
- v1 recebido pelo cliente C# → Genki Dama continua funcionando; v2 sem campos novos não derruba o parser.

---

### Task 1: Geometria do gesto (Python puro)

**Files:**
- Create: `tools/pose_service/gesture.py`
- Create: `tools/pose_service/tests/test_gesture.py`

**Interfaces:**
- Consumes: índices COCO de `pose.py` (`LEFT_SHOULDER=5`, etc.).
- Produces:
  - `hands_together(keypoints, scores, threshold) -> bool`
  - `arms_extended(keypoints, scores, threshold) -> bool`
  - `classify_gesture(keypoints, scores, threshold) -> str` → `"charging"`, `"firing"` ou `"idle"`

- [ ] **Step 1: Escrever os testes que falham**

Casos mínimos em `test_gesture.py`:
- pose sintética com punhos juntos na altura do quadril → `"charging"`;
- pose com braços estendidos na altura do peito → `"firing"`;
- pose neutra (braços ao lado) → `"idle"`;
- keypoints ausentes (score 0) → `"idle"`;
- prioridade: se atender os dois, vence `"firing"`.

Use uma altura de pessoa de ~0,8 e os índices COCO.

- [ ] **Step 2: Rodar e ver falhar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_gesture -v
```

Esperado: `ModuleNotFoundError`/`ImportError` para `gesture`.

- [ ] **Step 3: Implementar a geometria**

Regras (de `H = max_y − min_y` dos keypoints visíveis):
- carga: ambos os punhos visíveis, `dist(wrist_l, wrist_r) ≤ 0.35·H`, punhos entre `shoulder_y + 0.15·H` e `hip_y + 0.15·H` (use a média dos ombros e o quadril disponível/estimado), `dist(wrist, shoulder) ≤ 0.55·H`;
- disparo: ambos visíveis, `dist(wrist_l, wrist_r) ≥ 0.35·H`, `shoulder_y − 0.25·H ≤ wrist_y ≤ hip_y`, `dist(wrist, shoulder) ≥ 0.55·H` nos dois lados e ângulo do cotovelo ≥ 150°;
- prioridade `firing` > `charging` > `idle`.

Se o quadril não existir nos 17 pontos, use `shoulder_y + 0.35·H` como referência do quadril.

- [ ] **Step 4: Rodar e ver passar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_gesture -v
```

Esperado: todos os testes do módulo passando.

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/gesture.py tools/pose_service/tests/test_gesture.py
git commit -m "feat(pose): classifica gesto de carga e disparo por geometria"
```

---

### Task 2: Configuração do duelo

**Files:**
- Modify: `tools/pose_service/config.py`
- Modify: `tools/pose_service/tests/test_config.py`

**Interfaces:**
- Consumes: `ServiceConfig` existente.
- Produces: campos `duel_slots` (`"off"|"single"|"left_right"`), `duel_charge_seconds` (2.0), `duel_charge_decay_per_second` (0.15), `duel_gesture_on_frames` (3), `duel_gesture_off_frames` (5), `duel_fire_hold_seconds` (0.4), `duel_min_charge` (0.25).

- [ ] **Step 1: Escrever os testes que falham**

Em `test_config.py`:
- defaults dos sete campos;
- valores inválidos caem no padrão (`duel_slots="x"` → `"off"`; carga negativa → 0; frames < 1 → 1);
- `ServiceConfig.from_dict` aceita os campos.

- [ ] **Step 2: Rodar e ver falhar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_config -v
```

Esperado: falha por atributo inexistente.

- [ ] **Step 3: Implementar**

Adicionar os campos ao dataclass e as regras de clamp em `sanitize()`.

- [ ] **Step 4: Rodar e ver passar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_config -v
```

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/config.py tools/pose_service/tests/test_config.py
git commit -m "feat(pose): adiciona configuração do duelo"
```

---

### Task 3: Máquina de estados do gesto

**Files:**
- Create: `tools/pose_service/duel_state.py`
- Create: `tools/pose_service/tests/test_duel_state.py`

**Interfaces:**
- Consumes: `hands_together`, `arms_extended` (flags por frame).
- Produces:

```python
@dataclass
class GestureState:
    on_frames: int = 3
    off_frames: int = 5
    charge_seconds: float = 2.0
    decay_per_second: float = 0.15
    fire_hold_seconds: float = 0.4
    min_charge: float = 0.25

    gesture: str = "idle"
    charge: float = 0.0
    fire_seq: int = 0

    def update(self, hands_together: bool, arms_extended: bool, dt: float) -> None: ...
    def to_payload(self) -> dict: ...
```

- [ ] **Step 1: Escrever os testes que falham**

- 3 frames de `arms_extended` → `gesture="firing"` e `fire_seq` incrementa **uma vez**;
- manter o gesto não incrementa de novo;
- `hands_together` por 2 s → `charge ≈ 1`;
- soltar o gesto → carga decai;
- disparo com `charge < 0.25` → `gesture="fizzle"`, `fire_seq` inalterado;
- soltar e reerguer após `off_frames` → novo disparo incrementa;
- `firing` dura `fire_hold_seconds` mesmo sem flags.

- [ ] **Step 2: Rodar e ver falhar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_duel_state -v
```

- [ ] **Step 3: Implementar**

Contadores de entrada/saída, acúmulo/decay de carga, borda de disparo, hold e fizzle.

- [ ] **Step 4: Rodar e ver passar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_duel_state -v
```

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/duel_state.py tools/pose_service/tests/test_duel_state.py
git commit -m "feat(pose): adiciona máquina de estados do gesto de duelo"
```

---

### Task 4: Atribuição de slots

**Files:**
- Create: `tools/pose_service/slots.py`
- Create: `tools/pose_service/tests/test_slots.py`

**Interfaces:**
- Consumes: `(track_id, box, confidence, area)`.
- Produces: `SlotAssigner(mode, dead_zone=0.03)` com `assign(people) -> dict[int, str]`; `mode` em `off|single|left_right`.

- [ ] **Step 1: Escrever os testes que falham**

- `single` escolhe `area × confidence` e devolve `"center"`;
- `left_right` divide pela metade da ROI e respeita a zona morta;
- track que cruza o centro devagar mantém o slot anterior;
- no máximo um track por slot.

- [ ] **Step 2: Rodar e ver falhar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_slots -v
```

- [ ] **Step 3: Implementar**

Manter `_last` por track para histerese de lado.

- [ ] **Step 4: Rodar e ver passar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_slots -v
```

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/slots.py tools/pose_service/tests/test_slots.py
git commit -m "feat(pose): atribui slots esquerda/direita com zona morta"
```

---

### Task 5: Integrar gesto e slots no tracker e publicar v2

**Files:**
- Modify: `tools/pose_service/tracker.py`
- Modify: `tools/pose_service/protocol.py`
- Modify: `tools/pose_service/tests/test_tracker.py`
- Modify: `tools/pose_service/tests/test_protocol.py`

**Interfaces:**
- Consumes: Tasks 2–4.
- Produces:
  - `Detection(box, raised, confidence, hands_together=False, arms_extended=False)`
  - `TrackView(id, box, raised, confidence, slot=None, gesture=None, charge=None, fire_seq=None)`
  - `Tracker(..., duel_slots="off", duel_charge_seconds=..., ...)`
  - `PROTOCOL_VERSION = 2`; `payload()["people"][i]` inclui os campos novos quando definidos.

- [ ] **Step 1: Escrever os testes que falham**

- `dt` por frame derivado de `duel_charge_seconds` e do `dt` do update (adicione `dt` ao `Tracker.update`, padrão `1/12`);
- com `duel_slots="single"`, o snapshot traz `slot="center"` e `gesture`/`charge`;
- `payload()["v"] == 2` e campos por pessoa presentes;
- `duel_slots="off"` não inclui `slot` (Genki Dama inalterado).

- [ ] **Step 2: Rodar e ver falhar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_tracker pose_service.tests.test_protocol -v
```

- [ ] **Step 3: Implementar**

`Tracker.update(detections, dt=1/12)`, estado por track, `SlotAssigner`, `to_payload` condicional. `make_frame` continua igual.

- [ ] **Step 4: Rodar e ver passar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_tracker pose_service.tests.test_protocol -v
```

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/tracker.py tools/pose_service/protocol.py \
        tools/pose_service/tests/test_tracker.py tools/pose_service/tests/test_protocol.py
git commit -m "feat(pose): publica protocolo v2 com gesto, carga e slots"
```

---

### Task 6: Detector real e replay produzem as flags

**Files:**
- Modify: `tools/pose_service/pose.py`
- Modify: `tools/pose_service/detectors.py`
- Modify: `tools/pose_service/config.py` (`validate_replay_document`)
- Modify: `tools/pose_service/tests/test_pose.py`
- Create: `replays/kamehameha_duel.json`

**Interfaces:**
- Consumes: `classify_gesture`.
- Produces: `Detection` com `hands_together`/`arms_extended`; replay aceita `people: [{"hands_together": bool, "arms_extended": bool}]` por frame.

- [ ] **Step 1: Escrever os testes que falham**

- `PoseDetector.detect` devolve `hands_together=True` para pose de carga;
- `validate_replay_document` aceita e normaliza `people`;
- `ReplayDetector` emite as flags na ordem dos tracks.

- [ ] **Step 2: Rodar e ver falhar**

```bash
PYTHONPATH=tools python3 -m unittest pose_service.tests.test_pose pose_service.tests.test_config -v
```

- [ ] **Step 3: Implementar**

`pose.py` calcula as flags por pessoa; replay preenche `Detection`; validação aceita `people` opcional. Criar `replays/kamehameha_duel.json` com dois tracks: carga → disparo → confronto.

- [ ] **Step 4: Rodar e ver passar**

```bash
PYTHONPATH=tools python3 -m unittest discover -s tools/pose_service/tests -t tools
```

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/pose.py tools/pose_service/detectors.py tools/pose_service/config.py \
        tools/pose_service/tests/test_pose.py replays/kamehameha_duel.json
git commit -m "feat(pose): detector e replay emitem flags de gesto"
```

---

### Task 7: Cliente C# aceita v2 e expõe `DuelPoseSource`

**Files:**
- Modify: `scripts/shared/input/PoseRaisedPersonSource.cs`
- Create: `scripts/shared/input/DuelPoseProtocol.cs`
- Create: `scripts/shared/input/DuelPoseSource.cs`
- Create: `GenkiDama.Tests/DuelPoseProtocolTests.cs`

**Interfaces:**
- Consumes: JSON v2.
- Produces:
  - `PoseRaisedPersonSource` aceita `Version <= 2`;
  - `public static class DuelPoseProtocol` com `public static DuelPoseFrame Parse(string json)` e `public static bool IsSupported(int version)`;
  - `DuelPoseFrame` com `Sequence`, `Status`, `Detected`, `People` (`DuelPerson` com `Id`, `Slot`, `Gesture`, `Charge`, `FireSeq`, `Confidence`, `Box`).

- [ ] **Step 1: Escrever os testes que falham**

- parse de payload v2 real (do protocolo) devolve pessoas com slot/gesto/carga/fire_seq;
- pessoa sem `slot`/`gesture` tem defaults seguros;
- `IsSupported(1)` e `IsSupported(2)` verdadeiros, `3` falso;
- JSON inválido lança `JsonException` (documentado no teste).

- [ ] **Step 2: Rodar e ver falhar**

```bash
dotnet test "DBZ Project.sln" --filter DuelPoseProtocolTests --nologo
```

- [ ] **Step 3: Implementar**

Modelos com `[JsonPropertyName]`, defaults (`slot=""`, `gesture="idle"`, `charge=0`, `fire_seq=0`), clamp de `charge` em 0..1. `DuelPoseSource` espelha a estrutura de `PoseRaisedPersonSource` (UDP 5005, thread, staleness), mas expõe `LatestFrame` e emite `FrameReceived`.

- [ ] **Step 4: Rodar e ver passar**

```bash
dotnet test "DBZ Project.sln" --filter DuelPoseProtocolTests --nologo
dotnet test "DBZ Project.sln" --nologo
```

- [ ] **Step 5: Commit**

```bash
git add scripts/shared/input/PoseRaisedPersonSource.cs scripts/shared/input/DuelPoseProtocol.cs \
        scripts/shared/input/DuelPoseSource.cs GenkiDama.Tests/DuelPoseProtocolTests.cs
git commit -m "feat(input): cliente C# do protocolo v2 e fonte de duelo"
```

---

### Task 8: Documentação e verificação ponta a ponta

**Files:**
- Modify: `docs/pose-protocol.md`
- Modify: `tools/pose_service/config.example.json`
- Modify: `README.md`

**Interfaces:**
- Consumes: tudo acima.
- Produces: documentação do v2 e exemplo de configuração do duelo.

- [ ] **Step 1: Documentar o v2**

Em `docs/pose-protocol.md`: campos novos, regras de slot, significado de `fizzle`, garantia de compatibilidade v1, e como rodar o replay do duelo.

- [ ] **Step 2: Atualizar o exemplo de config**

Adicionar os campos `duel_*` com os padrões.

- [ ] **Step 3: Rodar a checagem completa**

```bash
dotnet build "DBZ Project.sln" -v q --nologo
dotnet test "DBZ Project.sln" --nologo
bash tests/pose_service_test.sh
bash tests/pose_service_e2e_test.sh
bash tests/smoke_test.sh
bash tests/shell_smoke_test.sh
```

Esperado: tudo verde.

- [ ] **Step 4: Commit**

```bash
git add docs/pose-protocol.md tools/pose_service/config.example.json README.md
git commit -m "docs: protocolo v2 e configuração do duelo"
```
