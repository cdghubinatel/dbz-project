# Diagnóstico de Gestos do Duelo — Plano de Implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Mostrar a geometria do gesto no treino e gravar landmarks automáticos por sessão para diagnosticar e regredir falhas de detecção.

**Architecture:** O serviço Python calcula uma análise única do gesto, publica um objeto `diag` aditivo no protocolo v2 e grava JSONL bruto+pós-tracker. O Godot lê `diag`, mostra duas linhas no treino e inicia o serviço com `--record-landmarks` apontando para `user://pose/`.

**Tech Stack:** Python 3, unittest, Godot 4.7 C#, .NET 8, NUnit, JSONL.

**Spec:** `docs/superpowers/specs/2026-12-10-duel-gesture-diagnostics-design.md`

## Global Constraints

- Protocolo v2 é aditivo: campos novos são opcionais e o C# mantém fallback.
- Keypoints brutos nunca vão no UDP; só o resumo `diag`.
- `--record-landmarks` é transiente e não pode entrar no `ServiceConfig` salvo.
- Sem imagens/JPEG nas gravações; só coordenadas, scores e estado derivado.
- Cada sessão de treino grava no máximo 20 MB e não pode derrubar o treino.
- Textos e comentários em português, no estilo do repo.
- Testes C# puros (NUnit) e Python (unittest) não dependem de janela/câmera.

## Review Focus

- **Serviço antigo sem `telemetry`/`diag`:** o treino deve continuar abrindo e mostrar “sem telemetria”, sem NullReferenceException.
- **Replay ou detector sem keypoints:** a gravação continua, `raw` tem keypoints vazios e o HUD mostra “sem geometria”.
- **Caminho com espaço (`DBZ Project`):** o argumento precisa ir entre aspas e o serviço precisa abrir o arquivo.
- **Sessão longa:** ao passar de 20 MB, a gravação para com `recording=full`, o treino continua e o arquivo não cresce.
- **Frame de miss/stale:** não pode gravar keypoint velho como se fosse do frame atual; `tracks` marca `stale`.

---

### Task 1: Análise de gesto no Python

**Files:**
- Modify: `tools/pose_service/gesture.py`
- Test: `tools/pose_service/tests/test_gesture.py`

**Interfaces:**
- Consumes: `pose()` existente no teste.
- Produces: `GestureAnalysis` (dataclass frozen) e `analyze(keypoints, scores, threshold) -> GestureAnalysis`.

- [ ] **Step 1: Write the failing tests**

Adicione em `tools/pose_service/tests/test_gesture.py`:

```python
from pose_service.gesture import (
    GestureAnalysis,
    analyze,
    arms_extended,
    classify_gesture,
    hands_together,
)

class GestureAnalysisTests(unittest.TestCase):
    def test_analysis_reports_hips_scale_and_raw_confidence(self) -> None:
        keypoints, scores = pose()
        analysis = analyze(keypoints, scores, THRESHOLD)

        self.assertAlmostEqual(analysis.torso_px, 0.25, delta=0.001)
        self.assertEqual(analysis.torso_source, "hips")
        self.assertEqual(analysis.visible_keypoints, 11)
        self.assertEqual(analysis.wrist_confidence, (0.9, 0.9))
        self.assertEqual(analysis.hip_confidence, (0.9, 0.9))
        self.assertAlmostEqual(analysis.elbow_degrees[0], 123.4, delta=1.0)
        self.assertTrue(analysis.hands_together)
        self.assertFalse(analysis.arms_extended)
        self.assertEqual(analysis.gesture, "charging")

    def test_analysis_uses_fallback_when_hips_are_cropped(self) -> None:
        # Sem quadril, a escala vem de HIP_FALLBACK * altura visível; os
        # punhos precisam ficar dentro da faixa para a carga continuar válida.
        keypoints, scores = pose(left_wrist=(0.45, 0.49), right_wrist=(0.55, 0.49))
        for index in (11, 12, 13, 14, 15, 16):
            keypoints[index] = (0.0, 0.0)
            scores[index] = 0.0

        analysis = analyze(keypoints, scores, THRESHOLD)

        self.assertEqual(analysis.torso_source, "fallback")
        self.assertAlmostEqual(analysis.torso_px, 0.1015, delta=0.001)
        self.assertTrue(analysis.hands_together)

    def test_analysis_keeps_low_scores_as_raw_confidence(self) -> None:
        # Score abaixo do limiar não é "ponto ausente": o diagnóstico precisa
        # mostrar 0.1 para distinguir de um keypoint que o modelo não viu.
        keypoints, scores = pose()
        scores[9] = 0.1
        scores[10] = 0.1

        analysis = analyze(keypoints, scores, THRESHOLD)

        self.assertEqual(analysis.wrist_confidence, (0.1, 0.1))
        self.assertAlmostEqual(analysis.elbow_degrees[0], 123.4, delta=1.0)
        self.assertFalse(analysis.hands_together)

    def test_analysis_reports_missing_points_as_minus_one(self) -> None:
        keypoints = []
        scores = []

        analysis = analyze(keypoints, scores, THRESHOLD)

        self.assertIsNone(analysis.torso_px)
        self.assertEqual(analysis.torso_source, "none")
        self.assertEqual(analysis.visible_keypoints, 0)
        self.assertEqual(analysis.wrist_confidence, (-1.0, -1.0))
        self.assertEqual(analysis.hip_confidence, (-1.0, -1.0))
        self.assertEqual(analysis.elbow_degrees, (-1.0, -1.0))
        self.assertFalse(analysis.hands_together)
        self.assertFalse(analysis.arms_extended)
        self.assertEqual(analysis.gesture, "idle")

    def test_wrappers_match_analysis(self) -> None:
        keypoints, scores = pose()
        analysis = analyze(keypoints, scores, THRESHOLD)

        self.assertEqual(analysis.hands_together, hands_together(keypoints, scores, THRESHOLD))
        self.assertEqual(analysis.arms_extended, arms_extended(keypoints, scores, THRESHOLD))
        self.assertEqual(analysis.gesture, classify_gesture(keypoints, scores, THRESHOLD))
```

- [ ] **Step 2: Run the tests to verify they fail**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_gesture.GestureAnalysisTests -v`

Expected: `ImportError` para `GestureAnalysis`/`analyze`.

- [ ] **Step 3: Implement `GestureAnalysis` e `analyze`**

Em `tools/pose_service/gesture.py`:

- Adicione `from dataclasses import dataclass`.
- Crie o dataclass frozen com os campos do spec.
- Extraia do corpo atual um helper `_metrics(...)` que calcula `torso_px`, `torso_source`, `visible_keypoints`, confianças e ângulos. Use `_person_height`, `_hip_y`, `_torso_height`, `_point` e `_elbow_angle`.
- Para saber a origem do quadril, adicione `_hip_metrics(...) -> tuple[float, str]` que devolve `(hip_y, "hips" | "fallback")`; `_hip_y` pode continuar como wrapper que devolve só o float para não quebrar as regras atuais.
- `analyze` chama as regras atuais de flag (pode chamar `hands_together`/`arms_extended` para não duplicar a regra) e monta o `GestureAnalysis`; `gesture` deve ser `"firing"` se `arms_extended`, senão `"charging"` se `hands_together`, senão `"idle"`.
- `wrist_confidence`/`hip_confidence`: use o score bruto quando o índice existe, mesmo abaixo do limiar; use `-1.0` só quando o índice não existe. Para os ângulos, adicione `_raw_point(keypoints, index)` que só rejeita índice ausente ou coordenada `(0,0)` (ignora o score); `elbow_degrees` usa esse helper e devolve `-1.0` só quando algum dos três pontos não tem coordenada válida.
- `visible_keypoints` conta índices com score `>= threshold` e coordenada diferente de `(0,0)`.
- `torso_px` é `None` quando `_person_height` é `None`; caso contrário, é `_torso_height(...)`.
- `torso_source` é `"hips"` apenas quando `_torso_height` usou o quadril visível e o resultado é positivo; é `"fallback"` quando usou `HIP_FALLBACK * person_height`; é `"none"` sem escala.

- [ ] **Step 4: Run the tests to verify they pass**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_gesture -v`

Expected: todos os testes de gesto passam.

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/gesture.py tools/pose_service/tests/test_gesture.py
git commit -m "feat(pose): análise única da geometria do gesto"
```

---

### Task 2: Diagnóstico no detector e no tracker

**Files:**
- Modify: `tools/pose_service/gesture.py`
- Modify: `tools/pose_service/pose.py`
- Modify: `tools/pose_service/tracker.py`
- Test: `tools/pose_service/tests/test_gesture.py`
- Test: `tools/pose_service/tests/test_tracker.py`

**Interfaces:**
- Consumes: `GestureAnalysis`, `analyze` da Task 1.
- Produces:
  - `analysis_payload(analysis: GestureAnalysis, frame_height: float) -> dict`
  - `normalize_keypoints(keypoints, frame_width, frame_height) -> list[list[float]]`
  - `Detection.diagnostics: dict | None`, `Detection.keypoints: tuple`, `Detection.scores: tuple`
  - `TrackView.diagnostics: dict | None`, `TrackView.stale: bool`
  - `TrackView.to_payload()` inclui `diag` e **não** inclui keypoints/scores.

- [ ] **Step 1: Write the failing tests**

Em `test_gesture.py`, dentro de `GestureAnalysisTests`:

```python
def test_analysis_payload_normalizes_torso(self) -> None:
    keypoints, scores = pose()
    # O fixture está em coordenadas 0..1, então a altura do "frame" é 1.0.
    payload = analysis_payload(analyze(keypoints, scores, THRESHOLD), frame_height=1.0)

    self.assertAlmostEqual(payload["torso"], 0.25, delta=1e-6)
    self.assertEqual(payload["torso_source"], "hips")
    self.assertEqual(payload["visible"], 11)
    self.assertEqual(payload["wrist_conf"], [0.9, 0.9])

def test_analysis_payload_marks_missing_scale_as_minus_one(self) -> None:
    payload = analysis_payload(analyze([], [], THRESHOLD), frame_height=720.0)

    self.assertEqual(payload["torso"], -1.0)
    self.assertEqual(payload["torso_source"], "none")
    self.assertEqual(payload["elbow"], [-1.0, -1.0])

def test_normalize_keypoints_uses_frame_size(self) -> None:
    points = normalize_keypoints([(640.0, 360.0)], frame_width=1280, frame_height=720)
    self.assertEqual(points, [[0.5, 0.5]])
```

Em `test_tracker.py`:

```python
def test_track_keeps_diagnostics_but_payload_omits_landmarks(self) -> None:
    tracker = Tracker(min_hits=1)
    diag = {"torso": 0.21, "torso_source": "hips", "visible": 11,
            "wrist_conf": [0.9, 0.9], "hip_conf": [0.9, 0.9], "elbow": [120.0, 121.0]}
    detection = Detection(
        BOX,
        confidence=0.9,
        diagnostics=diag,
        keypoints=((0.5, 0.4),),
        scores=(0.9,),
    )

    person = tracker.update([detection], dt=0.1).people[0]

    self.assertEqual(person.diagnostics, diag)
    self.assertFalse(person.stale)
    self.assertEqual(person.to_payload()["diag"], diag)
    self.assertNotIn("keypoints", person.to_payload())
    self.assertNotIn("scores", person.to_payload())

def test_missed_track_keeps_diagnostics_and_flags_stale(self) -> None:
    tracker = Tracker(min_hits=1, max_age=2)
    diag = {"torso": 0.21, "torso_source": "hips", "visible": 11,
            "wrist_conf": [0.9, 0.9], "hip_conf": [0.9, 0.9], "elbow": [120.0, 121.0]}
    tracker.update([Detection(BOX, hands_together=True, diagnostics=diag)], dt=0.1)

    person = tracker.update([], dt=0.1).people[0]

    self.assertTrue(person.stale)
    self.assertEqual(person.diagnostics, diag)
    self.assertFalse(person.hands_together)
    self.assertFalse(person.arms_extended)
```

- [ ] **Step 2: Run the tests to verify they fail**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_gesture pose_service.tests.test_tracker -v`

Expected: `analysis_payload`/`normalize_keypoints` não existem e `Detection` não aceita os campos.

- [ ] **Step 3: Implemente os helpers, o tracker e o detector**

- Em `gesture.py`: `analysis_payload` arredonda `torso` para 4 casas, usa `-1.0` para ausente e devolve as chaves `torso`, `torso_source`, `visible`, `wrist_conf`, `hip_conf`, `elbow`. O `torso` é `torso_px / frame_height` (ou `-1.0` se `torso_px` for `None`). `normalize_keypoints` normaliza x/y por largura/altura e mantém `(0,0)` como `(0.0,0.0)`.
- Em `tracker.py`: adicione `diagnostics`, `keypoints`, `scores` a `Detection` (defaults `None`, `()`, `()`); adicione `diagnostics` e `stale` a `TrackView` (defaults `None` e `False`). Em `_Track`, guarde `diagnostics` e atualize em `observe`; no laço de miss, mantenha o diagnóstico e zere apenas as flags. Em `snapshot`, passe `diagnostics=track.diagnostics` e `stale=track.misses > 0`. `to_payload` inclui `diag` só se não for `None`. Não serialize keypoints/scores no protocolo.
- Em `pose.py`: depois de `box`, chame `analysis = analyze(person_keypoints, person_scores, self.keypoint_threshold)`, normalize os keypoints com `width`/`height` do frame e preencha `Detection` com `hands_together=analysis.hands_together`, `arms_extended=analysis.arms_extended`, `diagnostics=analysis_payload(analysis, height)`, `keypoints=tuple(...)`, `scores=tuple(float(v) for v in person_scores)`.
- Remova as duas chamadas antigas de `hands_together`/`arms_extended` no `Detection`.

- [ ] **Step 4: Run the tests to verify they pass**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_gesture pose_service.tests.test_tracker pose_service.tests.test_pose -v`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/gesture.py tools/pose_service/pose.py tools/pose_service/tracker.py tools/pose_service/tests/test_gesture.py tools/pose_service/tests/test_tracker.py
git commit -m "feat(pose): telemetria de geometria e landmarks no tracker"
```

---

### Task 3: Gravador JSONL

**Files:**
- Create: `tools/pose_service/landmarks.py`
- Test: `tools/pose_service/tests/test_landmarks.py`

**Interfaces:**
- Produces:
  - `LandmarkRecorder(path, max_bytes=20 * 1024 * 1024)`
  - `.status -> "on" | "full" | "error"`
  - `.write_header(keypoint_threshold, min_visible_keypoints, detector, created_at=None)`
  - `.write_frame(line: dict)`
  - `.close()`

- [ ] **Step 1: Write the failing tests**

```python
import json
import tempfile
import unittest
from pathlib import Path

from pose_service.landmarks import LandmarkRecorder

class LandmarkRecorderTests(unittest.TestCase):
    def test_writes_header_and_frame(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            # Caminho com espaço, como "DBZ Project" no totem.
            path = Path(directory) / "DBZ Project" / "pose" / "landmarks.jsonl"
            recorder = LandmarkRecorder(path)
            recorder.write_header(0.3, 6, "pose", created_at="2026-12-10T14:30:00")
            recorder.write_frame({"v": 1, "t": 1.0, "raw": [], "tracks": []})
            recorder.close()

            lines = [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines()]

        self.assertEqual(lines[0]["kind"], "header")
        self.assertEqual(lines[0]["keypoint_threshold"], 0.3)
        self.assertEqual(lines[0]["min_visible_keypoints"], 6)
        self.assertEqual(lines[1]["t"], 1.0)

    def test_stops_when_max_bytes_is_reached(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "landmarks.jsonl"
            recorder = LandmarkRecorder(path, max_bytes=1)
            recorder.write_frame({"v": 1, "t": 1.0})
            recorder.write_frame({"v": 1, "t": 2.0})
            recorder.close()

            self.assertEqual(recorder.status, "full")
            self.assertEqual(len(path.read_text(encoding="utf-8").splitlines()), 1)

    def test_invalid_path_sets_error_without_raising(self) -> None:
        recorder = LandmarkRecorder("/proc/nao-pode/landmarks.jsonl")
        recorder.write_frame({"v": 1})
        recorder.close()
        self.assertEqual(recorder.status, "error")
```

- [ ] **Step 2: Run the tests to verify they fail**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_landmarks -v`

Expected: `ModuleNotFoundError`.

- [ ] **Step 3: Implement `LandmarkRecorder`**

- Crie o diretório pai em `__init__`; se falhar, `status="error"`.
- Mantenha um arquivo texto aberto em modo escrita, com flush por linha.
- `write_header` escreve uma linha com `v`, `kind="header"`, `keypoint_threshold`, `min_visible_keypoints`, `detector`, `created_at`; também conta os bytes no limite.
- `write_frame` ignora a linha se `status != "on"`; escreve JSON compacto, soma os bytes e, se o total atingir `max_bytes`, fecha o arquivo e marca `"full"`.
- `close` é idempotente.

- [ ] **Step 4: Run the tests to verify they pass**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_landmarks -v`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/landmarks.py tools/pose_service/tests/test_landmarks.py
git commit -m "feat(pose): gravador JSONL de landmarks"
```

---

### Task 4: Integração no serviço, CLI e protocolo Python

**Files:**
- Modify: `tools/pose_service/service.py`
- Modify: `tools/pose_service/protocol.py`
- Modify: `tools/pose_service/cli.py`
- Test: `tools/pose_service/tests/test_service.py`
- Test: `tools/pose_service/tests/test_protocol.py`

**Interfaces:**
- Consumes: `LandmarkRecorder`, `Detection.diagnostics/keypoints/scores`, `Snapshot`.
- Produces:
  - `PoseService(..., record_landmarks: str | Path | None = None)`
  - `ProtocolFrame(..., telemetry: bool = False, recording: str = "")`
  - `make_frame(..., telemetry=False, recording="")`
  - `--record-landmarks PATH` na CLI, sem campo em `ServiceConfig`.

- [ ] **Step 1: Write the failing tests**

Em `test_protocol.py`:

```python
def test_telemetry_and_recording_are_optional(self) -> None:
    frame = ProtocolFrame(seq=1, status="ok", detected=0, raised=0, fps=10,
                          telemetry=True, recording="on")
    payload = frame.payload()
    self.assertTrue(payload["telemetry"])
    self.assertEqual(payload["recording"], "on")

    default = ProtocolFrame(seq=1, status="ok", detected=0, raised=0, fps=10).payload()
    self.assertNotIn("telemetry", default)
    self.assertNotIn("recording", default)
```

Em `test_service.py`, no `ServiceTests`:

```python
def test_recording_writes_header_and_frames(self) -> None:
    path = Path(self._directory.name) / "record" / "session.jsonl"
    service = PoseService(
        self.config,
        NullSource(),
        ReplayDetector(self.config),
        self.sender,
        tracker=Tracker(min_hits=1, raised_on_frames=1, raised_off_frames=1),
        record_landmarks=path,
    )
    service.process(0.0)
    service.close()

    lines = path.read_text(encoding="utf-8").splitlines()
    header = json.loads(lines[0])
    frame = json.loads(lines[1])
    self.assertEqual(header["kind"], "header")
    self.assertEqual(header["detector"], "replay")
    self.assertIn("raw", frame)
    self.assertIn("tracks", frame)
    self.assertEqual(frame["width"], service.config.width)
    self.assertEqual(frame["height"], service.config.height)
    self.assertEqual(frame["raw"][0]["keypoints"], [])
    self.assertNotIn("diag", frame["raw"][0])
    self.assertEqual(service.last_frame.recording, "on")
    self.assertTrue(service.last_frame.telemetry)
```

- [ ] **Step 2: Run the tests to verify they fail**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_protocol pose_service.tests.test_service -v`

Expected: `ProtocolFrame` não aceita `telemetry`/`recording`; `PoseService` não aceita `record_landmarks`.

- [ ] **Step 3: Implemente o protocolo, o serviço e a CLI**

- Em `protocol.py`: adicione `telemetry: bool = False` e `recording: str = ""` a `ProtocolFrame`; inclua no `payload()` apenas quando `telemetry` for verdadeiro ou `recording` não estiver vazio. `make_frame` aceita e repassa os dois.
- Em `service.py`: adicione `record_landmarks: str | Path | None = None` ao construtor e crie `self.recorder = LandmarkRecorder(...)` quando houver caminho. Em `process`, inicialize `detections = ()` antes do `try` e guarde a lista devolvida pelo detector. Depois de resolver `status`/`snapshot`, monte uma linha com `v=1`, `t=round(now - self._started_at, 3)`, `fps`, `status`, `telemetry=True`, `recording=self.recorder.status`, `width`/`height`, `raw` e `tracks`:
  - `width`/`height` vêm de `frame.shape[:2]` quando `frame` existe; senão de `config.width`/`config.height`.
  - `raw` é `[{"box", "conf", "keypoints", "scores", "hands_together", "arms_extended", "diag"?}]` a partir de `detections`, **antes** do tracker. Keypoints já normalizados; para replay, listas vazias e sem `diag`.
  - `tracks` é `[{"id", "slot", "box", "conf", "hands_together", "arms_extended", "stale", "gesture", "charge", "diag"?}]` a partir de `snapshot.people`. Não inclua keypoints/scores.
  - Na primeira linha, escreva o cabeçalho via `recorder.write_header(config.keypoint_threshold, config.min_visible_keypoints, config.detector)`. Só escreva o cabeçalho se o recorder existir e ainda estiver `"on"`.
  - Em seguida `recorder.write_frame(linha)`.
- `make_frame(..., telemetry=True, recording=self.recorder.status if self.recorder else "off")`: o serviço novo sempre anuncia telemetria; sem `diag`, o HUD mostra "sem geometria".
- `info()` inclui `"recording": recorder.status if recorder else "off"`.
- Em `cli.py`: adicione `--record-landmarks` ao grupo operação e passe `record_landmarks=args.record_landmarks` ao `PoseService`. Não inclua no dicionário de `overrides`/`ServiceConfig`.
- Feche o recorder no `close()`.

- [ ] **Step 4: Run the tests to verify they pass**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_protocol pose_service.tests.test_service -v`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/service.py tools/pose_service/protocol.py tools/pose_service/cli.py tools/pose_service/tests/test_service.py tools/pose_service/tests/test_protocol.py
git commit -m "feat(pose): gravação automática no serviço e CLI"
```

---

### Task 5: Protocolo C# com diagnóstico

**Files:**
- Modify: `scripts/shared/input/DuelPoseProtocol.cs`
- Test: `GenkiDama.Tests/DuelPoseProtocolTests.cs`

**Interfaces:**
- Consumes: JSON do serviço.
- Produces:
  - `GestureDiagnostics` com `Torso`, `TorsoSource`, `Visible`, `WristConfidence`, `HipConfidence`, `ElbowDegrees`.
  - `DuelPerson.Diagnostics` (`GestureDiagnostics?`).
  - `DuelPoseFrame.Telemetry` (`bool`) e `DuelPoseFrame.Recording` (`string`).

- [ ] **Step 1: Write the failing tests**

Adicione em `DuelPoseProtocolTests`:

```csharp
[Test]
public void Parses_diagnostics_and_frame_state()
{
    const string json = """
        {"v":2,"seq":1,"status":"ok","detected":1,"raised":0,"fps":20,
         "telemetry":true,"recording":"on",
         "people":[{"id":3,"slot":"center","diag":{"torso":0.21,
         "torso_source":"hips","visible":14,"wrist_conf":[0.93,0.91],
         "hip_conf":[0.72,0.68],"elbow":[118.0,124.0]}}]}
        """;

    DuelPoseFrame frame = DuelPoseProtocol.Parse(json);
    DuelPerson person = frame.People[0];

    Assert.That(frame.Telemetry, Is.True);
    Assert.That(frame.Recording, Is.EqualTo("on"));
    Assert.That(person.Diagnostics, Is.Not.Null);
    Assert.That(person.Diagnostics!.Torso, Is.EqualTo(0.21f).Within(0.001f));
    Assert.That(person.Diagnostics.WristConfidence, Is.EqualTo(new[] { 0.93f, 0.91f }));
}

[Test]
public void Missing_diagnostics_are_safe()
{
    const string json = """{"v":2,"seq":1,"detected":1,"people":[{"id":1}]}""";
    DuelPoseFrame frame = DuelPoseProtocol.Parse(json);
    DuelPerson person = frame.People[0];

    Assert.That(person.Diagnostics, Is.Null);
    Assert.That(frame.Telemetry, Is.False);
    Assert.That(frame.Recording, Is.Empty);
}

[Test]
public void Diagnostics_keep_missing_sentinel_and_clamp_scores()
{
    const string json = """
        {"v":2,"detected":1,"people":[{"id":1,"diag":{"torso":-1.0,
         "torso_source":"none","visible":0,"wrist_conf":[-1.0,2.0],
         "hip_conf":[-1.0,-1.0],"elbow":[-1.0,-1.0]}}]}
        """;

    GestureDiagnostics diag = DuelPoseProtocol.Parse(json).People[0].Diagnostics!;

    Assert.That(diag.Torso, Is.EqualTo(-1.0f));
    Assert.That(diag.WristConfidence, Is.EqualTo(new[] { -1.0f, 1.0f }));
    Assert.That(diag.TorsoSource, Is.EqualTo("none"));
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run:
`dotnet test "DBZ Project.sln" --nologo --filter "FullyQualifiedName~DuelPoseProtocolTests"`

Expected: erros de compilação para `Telemetry`, `Recording` e `Diagnostics`.

- [ ] **Step 3: Implemente o parse**

- Adicione `GestureDiagnostics` com `[JsonPropertyName]` para `torso`, `torso_source`, `visible`, `wrist_conf`, `hip_conf`, `elbow`.
- Em `DuelPerson`, adicione `[JsonPropertyName("diag")] public GestureDiagnostics? Diagnostics { get; set; }`.
- Em `DuelPoseFrame`, adicione `Telemetry` e `Recording` com defaults `false`/`""`.
- No `Parse`, quando `Diagnostics` não for nulo: `TorsoSource ??= ""`, normalize arrays nulos para `Array.Empty<float>()`, limite `Torso` a `-1` ou `0..1`, `Visible` a `0..17` e cada confiança a `-1` ou `0..1`. Preserve `-1.0` como sentinela de ponto ausente.
- Mantenha v1 e campos ausentes funcionando.

- [ ] **Step 4: Run the tests to verify they pass**

Run:
`dotnet test "DBZ Project.sln" --nologo --filter "FullyQualifiedName~DuelPoseProtocolTests"`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add scripts/shared/input/DuelPoseProtocol.cs GenkiDama.Tests/DuelPoseProtocolTests.cs
git commit -m "feat(duel): parse do diagnóstico de gesto no protocolo"
```

---

### Task 6: Caminho de gravação e painel no treino

**Files:**
- Create: `scripts/games/duel/LandmarkRecording.cs`
- Create: `GenkiDama.Tests/LandmarkRecordingTests.cs`
- Modify: `scripts/games/duel/GestureTraining.cs`
- Test: `GenkiDama.Tests/LandmarkRecordingTests.cs`

**Interfaces:**
- Consumes: `DuelPoseFrame.Telemetry`, `.Recording`, `DuelPerson.Diagnostics`.
- Produces:
  - `LandmarkRecording.BuildPath(string userDirectory, DateTime now) -> string`
  - `LandmarkRecording.BuildArgument(string path) -> string`
  - HUD com linhas `DIAG:` e `GRAVANDO`.

- [ ] **Step 1: Write the failing tests**

```csharp
[TestFixture]
public class LandmarkRecordingTests
{
    [Test]
    public void Builds_path_under_user_pose()
    {
        string path = LandmarkRecording.BuildPath("/tmp/user/", new DateTime(2026, 12, 10, 14, 30, 0));
        Assert.That(path, Is.EqualTo("/tmp/user/pose/landmarks-20261210-143000.jsonl"));
    }

    [Test]
    public void Quotes_the_service_argument()
    {
        Assert.That(
            LandmarkRecording.BuildArgument("/tmp/DBZ Project/pose/landmarks.jsonl"),
            Is.EqualTo("--record-landmarks \"/tmp/DBZ Project/pose/landmarks.jsonl\"")
        );
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run:
`dotnet test "DBZ Project.sln" --nologo --filter "FullyQualifiedName~LandmarkRecordingTests"`

Expected: `LandmarkRecording` não existe.

- [ ] **Step 3: Implemente o helper e o painel**

- `LandmarkRecording.BuildPath` usa `System.IO.Path.Combine(userDirectory, "pose", $"landmarks-{now:yyyyMMdd-HHmmss}.jsonl")` e normaliza `\` para `/`.
- `BuildArgument` devolve `--record-landmarks "caminho"`.
- Em `GestureTraining`: adicione `using System.IO;`. No `BuildPoseInput`, quando o serviço é interno, calcule `userDir = ProjectSettings.GlobalizePath("user://")`, `path = LandmarkRecording.BuildPath(userDir, DateTime.Now)`, chame `Directory.CreateDirectory(Path.Combine(userDir, "pose"))` e acrescente `LandmarkRecording.BuildArgument(path)` aos `PoseServiceArgs`; guarde `_recordingPath`.
- Adicione `_diagLabel` e `_recordingLabel` em `BuildHud` (y 334 e 362) com a mesma fonte/tamanho de `_signalLabel`.
- `_Process` passa a chamar `UpdateHud(frame, person)`. Em `UpdateHud`:
  - `frame == null` ou `!frame.Telemetry` → `DIAG: sem telemetria (serviço antigo)`.
  - `frame.Telemetry` e `person == null` → `DIAG: aguardando pessoa`.
  - `person.Diagnostics == null` → `DIAG: sem geometria (replay)`.
  - Senão: linha 1 `DIAG: tronco {Torso:0.00} ({fonte})  kp {Visible}/17  conf {person.Confidence:0.00}  fps {frame.Fps:0}  track {person.Id}`; linha 2 `PUNHOS {a}/{b}  QUADRIS {c}/{d}  COTOVELOS {e}°/{f}°  gesto {person.Gesture}`, usando `—` para `-1.0`. `fonte` é `quadril` para `"hips"`, `fallback` para `"fallback"` e `—` para `"none"`.
  - Valores fora do esperado (`Torso` entre 0 e 0.10, punho abaixo de `0.5`, cotovelo de carga acima de 140°) mudam a cor de `_diagLabel` para laranja; caso contrário, azul.
- `_recordingLabel` usa `frame?.Recording`: `on` → `GRAVANDO {Path.GetFileName(_recordingPath)}`; `full` → `GRAVAÇÃO CHEIA`; `error` → `ERRO AO GRAVAR`; `off`/vazio → `SEM GRAVAÇÃO`.

- [ ] **Step 4: Run the tests to verify they pass**

Run:
`dotnet test "DBZ Project.sln" --nologo --filter "FullyQualifiedName~LandmarkRecordingTests|FullyQualifiedName~DuelPoseProtocolTests"`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add scripts/games/duel/LandmarkRecording.cs scripts/games/duel/GestureTraining.cs GenkiDama.Tests/LandmarkRecordingTests.cs
git commit -m "feat(duel): painel de diagnóstico e gravação no treino"
```

---

### Task 7: Utilitário de fixtures

**Files:**
- Create: `tools/pose_service/landmarks_fixture.py`
- Test: `tools/pose_service/tests/test_landmarks_fixture.py`

**Interfaces:**
- Produces:
  - `build_fixture(records: Sequence[dict], limit: int = 200) -> dict`
  - `main(argv: list[str] | None = None) -> int` (CLI `--input`, `--output`, `--limit`)

- [ ] **Step 1: Write the failing tests**

```python
import unittest

from pose_service.landmarks_fixture import build_fixture

HEADER = {"v": 1, "kind": "header", "keypoint_threshold": 0.3,
          "min_visible_keypoints": 6, "detector": "pose"}


class LandmarkFixtureTests(unittest.TestCase):
    def test_denormalizes_keypoints_and_keeps_raw_flags(self) -> None:
        frame = {
            "v": 1, "t": 1.0, "width": 100, "height": 200,
            "raw": [{
                "keypoints": [[0.5, 0.5], [0.25, 0.75]],
                "scores": [0.9, 0.8],
                "hands_together": False,
                "arms_extended": True,
            }],
            "tracks": [],
        }

        fixture = build_fixture([HEADER, frame])

        self.assertEqual(fixture["threshold"], 0.3)
        self.assertEqual(len(fixture["frames"]), 1)
        self.assertEqual(fixture["frames"][0]["keypoints"], [[50.0, 100.0], [25.0, 150.0]])
        self.assertEqual(fixture["frames"][0]["scores"], [0.9, 0.8])
        self.assertEqual(fixture["frames"][0]["expect"],
                         {"hands_together": False, "arms_extended": True})

    def test_skips_frames_without_real_keypoints(self) -> None:
        frame = {"v": 1, "width": 100, "height": 200,
                 "raw": [{"keypoints": [], "scores": [], "arms_extended": True}],
                 "tracks": []}

        fixture = build_fixture([HEADER, frame])

        self.assertEqual(fixture["frames"], [])

    def test_respects_the_limit(self) -> None:
        frame = {"v": 1, "width": 100, "height": 200,
                 "raw": [{"keypoints": [[0.5, 0.5]], "scores": [0.9],
                          "hands_together": True, "arms_extended": False}],
                 "tracks": []}

        fixture = build_fixture([HEADER, frame, frame, frame], limit=2)

        self.assertEqual(len(fixture["frames"]), 2)
```

- [ ] **Step 2: Run the tests to verify they fail**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_landmarks_fixture -v`

Expected: `ModuleNotFoundError`.

- [ ] **Step 3: Implemente o utilitário**

- `build_fixture` lê `keypoint_threshold` do primeiro registro com `kind == "header"` (default `0.3`).
- Para cada registro de frame, para cada pessoa em `raw` com `keypoints`/`scores` não vazios e mesmo tamanho, desnormaliza `x * width`, `y * height` e acrescenta `{"keypoints": [...], "scores": [...], "expect": {"hands_together": ..., "arms_extended": ...}}`.
- Para ao atingir `limit`; devolve `{"threshold": float, "frames": [...]}`.
- `main` lê JSONL com `json.loads` por linha, chama `build_fixture` e grava JSON indentado em `--output` (ou stdout).

- [ ] **Step 4: Run the tests to verify they pass**

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest pose_service.tests.test_landmarks_fixture -v`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add tools/pose_service/landmarks_fixture.py tools/pose_service/tests/test_landmarks_fixture.py
git commit -m "feat(pose): utilitário de fixtures a partir dos landmarks"
```

---

### Task 8: Smoke, documentação e verificação final

**Files:**
- Modify: `tests/duel_training_smoke_test.sh`
- Modify: `docs/duel.md`
- Test: smokes existentes.

**Interfaces:**
- Consumes: `--record-landmarks` e o painel.
- Produces: cobertura de fumaça para gravação com replay.

- [ ] **Step 1: Atualize o smoke de treino**

No `tests/duel_training_smoke_test.sh`:

- Crie `RECORD="${TMPDIR:-/tmp}/genki-dama-training-landmarks-$$.jsonl"`.
- Passe `--record-landmarks "$RECORD"` ao serviço externo.
- Depois do `wait`, verifique que o arquivo existe, tem pelo menos duas linhas e que a primeira linha contém `"kind":"header"` e a segunda contém `"raw"` ou `"tracks"`.
- Mantenha as verificações atuais de carga/disparo/preview.

- [ ] **Step 2: Rode o smoke para verificar que falha antes do ajuste**

Run:
`./tests/duel_training_smoke_test.sh`

Expected: falha porque o serviço ainda não aceita a flag/arquivo, ou porque o arquivo não é criado.

- [ ] **Step 3: Rode o smoke e ajuste só o necessário**

Run:
`./tests/duel_training_smoke_test.sh`

Expected: `Treino smoke OK.` e arquivo JSONL não vazio.

- [ ] **Step 4: Documente em `docs/duel.md`**

Adicione uma seção curta:

- o que as linhas `DIAG:` e `GRAVANDO` mostram;
- onde ficam os arquivos (`user://pose/landmarks-*.jsonl`);
- que não há imagens, só coordenadas/scores;
- que o limite é 20 MB por sessão;
- que `--record-landmarks` é transiente e não vai para o JSON de configuração;
- como gerar uma fixture: `PYTHONPATH=tools .venv/bin/python -m pose_service.landmarks_fixture --input <jsonl> --output <fixture.json>`.

- [ ] **Step 5: Rode a verificação completa**

Run:
`dotnet test "DBZ Project.sln" --nologo -v q`
Expected: 0 falhas.

Run:
`PYTHONPATH=tools .venv/bin/python -m unittest discover -s tools/pose_service/tests -t tools -p 'test_*.py'`
Expected: OK.

Run:
`./tests/duel_smoke_test.sh`
Expected: `Duelo smoke OK`.

Run:
`./tests/duel_training_smoke_test.sh`
Expected: `Treino smoke OK`.

- [ ] **Step 6: Commit**

```bash
git add tests/duel_training_smoke_test.sh docs/duel.md
git commit -m "test(duel): cobre gravação de landmarks no treino"
```
