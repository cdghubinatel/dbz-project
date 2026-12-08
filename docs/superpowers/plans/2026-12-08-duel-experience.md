# Duelo — Experiência (A) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Dar ao duelo um treino de gestos, aviso de carga máxima e juice visual no disparo.

**Architecture:** As flags brutas do gesto passam a ser publicadas no protocolo v2. O treino é uma cena isolada que reusa `DuelPoseSource`/`PosePreview` e uma máquina de estado pura. Carga máxima e juice ficam em helpers puros (`DuelAssist`, `HitStop`) consumidos pelo director, sem áudio.

**Tech Stack:** Godot 4.7 C#/.NET 8; Python 3.10 para o serviço de pose.

**Spec:** `docs/superpowers/specs/2026-12-08-duel-increments-design.md`

## Global Constraints

- Toda mudança no protocolo v2 é **aditiva**; leitores antigos ignoram os campos novos.
- Juice é **visual-only** nesta rodada; nenhum áudio novo.
- `DUEL_AUTOPLAY=1`, `DUEL_KEYS=1`, replay e `DUEL_NO_SERVICE=1` continuam válidos.
- Testes C#: `dotnet test "DBZ Project.sln" --nologo -v q`.
- Testes Python: `PYTHONPATH=tools .venv/bin/python -m unittest discover -s tools/pose_service/tests -t tools -p 'test_*.py'`.
- Um commit por tarefa, com a mensagem indicada.

## Review Focus

- Serviço antigo sem `hands_together`/`arms_extended`: o C# deve ler `false` e não quebrar.
- Jogador fora do enquadramento no treino: mostrar “ENTRE NO ENQUADRAMENTO”, sem exceção.
- `fire_seq` de um track novo: não pode marcar disparo fantasma no treino.
- Carga exatamente em 0,98 conta como cheia; abaixo de 0,60 volta ao texto normal.
- Hit-stop expira sozinho e não deixa `Engine.TimeScale` preso.

---

### Task 1: Flags do gesto no protocolo

**Files:**
- Modify: `tools/pose_service/tracker.py` (`TrackView.to_payload`, `snapshot`)
- Modify: `tools/pose_service/tests/test_protocol.py`
- Modify: `tools/pose_service/tests/test_tracker.py`
- Modify: `scripts/shared/input/DuelPoseProtocol.cs`
- Modify: `GenkiDama.Tests/DuelPoseProtocolTests.cs`
- Modify: `docs/pose-protocol.md`

**Interfaces:**
- Produces: payload v2 com `hands_together: bool` e `arms_extended: bool`; `DuelPerson.HandsTogether` e `DuelPerson.ArmsExtended`.

- [ ] **Step 1: Write the failing Python protocol test**

Em `test_protocol.py`, no `TrackView` do teste de payload, adicione `hands_together=True, arms_extended=False` e:

```python
self.assertIs(payload["people"][0]["hands_together"], True)
self.assertIs(payload["people"][0]["arms_extended"], False)
```

Em `test_tracker.py::test_snapshot_exposes_raw_gesture_flags`, acrescente:

```python
self.assertIs(person.to_payload()["hands_together"], True)
self.assertIs(person.to_payload()["arms_extended"], False)
```

- [ ] **Step 2: Run to verify failure**

Run: `PYTHONPATH=tools .venv/bin/python -m unittest tools.pose_service.tests.test_protocol tools.pose_service.tests.test_tracker -v`
Expected: FAIL com `KeyError: 'hands_together'`.

- [ ] **Step 3: Implement**

Em `tracker.py`, em `TrackView.to_payload`, depois de `fire_charge`:

```python
data["hands_together"] = bool(self.hands_together)
data["arms_extended"] = bool(self.arms_extended)
```

Não mexer no `snapshot`: os campos já existem no `TrackView`.

Em `DuelPoseProtocol.cs`, em `DuelPerson`:

```csharp
[JsonPropertyName("hands_together")]
public bool HandsTogether { get; set; }

[JsonPropertyName("arms_extended")]
public bool ArmsExtended { get; set; }
```

`Parse` não precisa de código extra; `bool` ausente fica `false`.

- [ ] **Step 4: Write the failing C# test**

Em `DuelPoseProtocolTests.cs`, no JSON `V2Frame`, acrescente `"hands_together":true,"arms_extended":false` na primeira pessoa e:

```csharp
Assert.That(first.HandsTogether, Is.True);
Assert.That(first.ArmsExtended, Is.False);
```

Adicione também:

```csharp
[Test]
public void Parse_defaults_missing_gesture_flags_to_false()
{
    const string frame = """{"v":2,"detected":1,"people":[{"id":1}]}""";
    DuelPerson person = DuelPoseProtocol.Parse(frame).People[0];
    Assert.That(person.HandsTogether, Is.False);
    Assert.That(person.ArmsExtended, Is.False);
}
```

- [ ] **Step 5: Run C# tests**

Run: `dotnet test "DBZ Project.sln" --nologo -v q`
Expected: PASS.

- [ ] **Step 6: Document**

Em `docs/pose-protocol.md`, na tabela v2, adicione:

```markdown
| `hands_together` | bool | Pose de carga detectada no frame (diagnóstico/treino). |
| `arms_extended` | bool | Pose de disparo detectada no frame (diagnóstico/treino). |
```

- [ ] **Step 7: Commit**

```bash
git add tools/pose_service/tracker.py tools/pose_service/tests/test_protocol.py tools/pose_service/tests/test_tracker.py scripts/shared/input/DuelPoseProtocol.cs GenkiDama.Tests/DuelPoseProtocolTests.cs docs/pose-protocol.md
git commit -m "feat(pose): publica flags do gesto no protocolo v2"
```

---

### Task 2: Máquina de estado do treino

**Files:**
- Create: `scripts/games/duel/GestureTrainingState.cs`
- Create: `GenkiDama.Tests/GestureTrainingStateTests.cs`

**Interfaces:**
- Consumes: `DuelPerson` (Task 1).
- Produces:
  ```csharp
  public sealed class GestureTrainingState
  {
      public bool InFrame { get; }
      public bool ChargeSeen { get; }
      public bool FireSeen { get; }
      public float Charge { get; }
      public bool Ready { get; }
      public void Observe(DuelPerson person, double now);
      public void Reset();
  }
  ```

- [ ] **Step 1: Write the failing tests**

```csharp
[Test]
public void Hands_together_marks_charge_seen()
{
    GestureTrainingState state = new();
    state.Observe(Person(hands: true, charge: 0.2f), 0.0);
    Assert.That(state.ChargeSeen, Is.True);
    Assert.That(state.Ready, Is.False);
}

[Test]
public void New_track_does_not_emit_phantom_fire()
{
    GestureTrainingState state = new();
    state.Observe(Person(fireSeq: 4), 0.0);
    Assert.That(state.FireSeen, Is.False);
}

[Test]
public void Fire_seq_increment_marks_fire_seen()
{
    GestureTrainingState state = new();
    state.Observe(Person(fireSeq: 0), 0.0);
    state.Observe(Person(fireSeq: 1), 0.1);
    Assert.That(state.FireSeen, Is.True);
}

[Test]
public void No_person_is_out_of_frame_and_ready_needs_both_steps()
{
    GestureTrainingState state = new();
    state.Observe(Person(hands: true), 0.0);
    state.Observe(Person(fireSeq: 1), 0.1);
    Assert.That(state.Ready, Is.True);
    state.Observe(null, 0.2);
    Assert.That(state.InFrame, Is.False);
    Assert.That(state.Ready, Is.True); // progresso não é perdido ao sair do quadro
}
```

Helper no teste:

```csharp
private static DuelPerson Person(bool hands = false, int fireSeq = 0, float charge = 0f) =>
    new() { Id = 1, Slot = "center", Gesture = "idle", FireSeq = fireSeq,
            Charge = charge, HandsTogether = hands };
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test "DBZ Project.sln" --nologo -v q`
Expected: FAIL de compilação (`GestureTrainingState` não existe).

- [ ] **Step 3: Implement**

`Observe(null, _)` zera `InFrame` e `Charge`, mantém `ChargeSeen`/`FireSeen`. No primeiro `person`, adota `FireSeq` como base (não marca disparo). `ChargeSeen` vira verdadeiro com `HandsTogether`, `Gesture == "charging"` ou `Charge > 0`. `FireSeen` vira verdadeiro quando `FireSeq` aumenta. `Ready => ChargeSeen && FireSeen`.

- [ ] **Step 4: Run tests**

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add scripts/games/duel/GestureTrainingState.cs GenkiDama.Tests/GestureTrainingStateTests.cs
git commit -m "feat(duel): estado puro do treino de gestos"
```

---

### Task 3: Cena de treino e entrada no menu

**Files:**
- Create: `scripts/games/duel/GestureTraining.cs`
- Create: `scenes/games/duel/GestureTraining.tscn`
- Modify: `scripts/games/duel/DuelMenu.cs`

**Interfaces:**
- Consumes: `GestureTrainingState` (Task 2), `DuelPoseSource`, `PosePreview`, `PoseServiceManager`, `GameCatalog`.
- Produces: cena `res://scenes/games/duel/GestureTraining.tscn`; prints `Treino: carga detectada.`, `Treino: disparo detectado.`, `Treino: pronto.`.

- [ ] **Step 1: Create the scene file**

`GestureTraining.tscn`:

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://scripts/games/duel/GestureTraining.cs" id="1"]

[node name="GestureTraining" type="Node3D"]
script = ExtResource("1")
```

- [ ] **Step 2: Implement `GestureTraining`**

Responsabilidades:
- `_Ready`: monta `World.tscn`, câmera igual à do duelo, um Goku via `Duelist` (`Configure(0.9143f, 0.0f, 6.44f)`), HUD e `PosePreview`.
- Sobe `PoseServiceManager` salvo `DUEL_NO_SERVICE=1`, com `GameCatalog.BuildPoseArgs(GameCatalog.Find("duel")) + " --duel-slots single --control-port 5007 --session-token <token>"`.
- Cria `DuelPoseSource { SessionToken = token }` e `GestureTrainingState`.
- `_Process`: pega o frame, acha `Slot == "center"`, chama `Observe`; atualiza textos; imprime os marcos uma única vez; `ESC` volta ao `DuelMenu`.
- HUD (em código, fontes Bangers/Rajdhani):
  - título “TREINO DE GESTO”;
  - “1. MÃOS JUNTAS NO QUADRIL [✓/—]”;
  - “2. ESTIQUE OS BRAÇOS [✓/—]”;
  - “Carga: NN%”;
  - “ENTRE NO ENQUADRAMENTO” quando `!InFrame`;
  - “PRONTO! VOCÊ DOMINOU O KAMEHAMEHA” quando `Ready`.
- Não grava estatísticas, não tem HP nem rounds.

- [ ] **Step 3: Add the menu entry**

Em `DuelMenu.BuildInterface`, adicione antes do botão de voltar:

```csharp
column.AddChild(
    BuildButton("TREINO DE GESTO", "Aprenda a carregar e disparar", Cyan, "training")
);
```

Em `BuildButton.Pressed`, trate `mode == "training"`:

```csharp
if (mode == "training")
{
    GetTree().ChangeSceneToFile("res://scenes/games/duel/GestureTraining.tscn");
    return;
}
```

Mantenha o fluxo atual para `cpu`/`2p`.

- [ ] **Step 4: Build and run headless**

Run: `dotnet build "DBZ Project.sln" -v q --nologo`
Run: `DUEL_NO_SERVICE=1 "$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" --headless --path . scenes/games/duel/GestureTraining.tscn --quit-after 120`
Expected: sem `SCRIPT ERROR`; imprime o aviso de enquadramento.

- [ ] **Step 5: Commit**

```bash
git add scripts/games/duel/GestureTraining.cs scenes/games/duel/GestureTraining.tscn scripts/games/duel/DuelMenu.cs
git commit -m "feat(duel): cena de treino de gestos"
```

---

### Task 4: Smoke do treino com replay

**Files:**
- Create: `tests/duel_training_smoke_test.sh`
- Modify: `scripts/games/duel/GestureTraining.cs` (prints, se ainda não existirem)

**Interfaces:**
- Consumes: `replays/kamehameha_duel.json`, `DUEL_SESSION_TOKEN`.
- Produces: script que falha se o treino não vir carga nem disparo.

- [ ] **Step 1: Write the script**

Baseado em `tests/duel_smoke_test.sh`:

```bash
#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-training-smoke.log"
TOKEN="training-smoke-$$"

"$GODOT_BIN" --headless --path "$ROOT" \
  scenes/games/duel/GestureTraining.tscn --quit-after 1200 \
  >"$LOG" 2>&1 &
GODOT_PID=$!

cleanup() {
  kill "${SERVICE_PID:-}" 2>/dev/null || true
  wait "${SERVICE_PID:-}" 2>/dev/null || true
  kill "$GODOT_PID" 2>/dev/null || true
  wait "$GODOT_PID" 2>/dev/null || true
}
trap cleanup EXIT

sleep 1
PYTHONPATH=tools python3 tools/run_pose_service.py \
  --source none --detector replay --replay replays/kamehameha_duel.json \
  --duel-slots single --fps 24 --duration 30 --no-control \
  --session-token "$TOKEN" --quiet >/tmp/genki-dama-training-service.log 2>&1 &
SERVICE_PID=$!

wait "$GODOT_PID"
grep -q "Treino: carga detectada" "$LOG"
grep -q "Treino: disparo detectado" "$LOG"
if grep -qE "^(ERROR|SCRIPT ERROR)" "$LOG"; then exit 1; fi
echo "Treino smoke OK."
```

Torne executável: `chmod +x tests/duel_training_smoke_test.sh`.

- [ ] **Step 2: Run**

Run: `./tests/duel_training_smoke_test.sh`
Expected: `Treino smoke OK.`

- [ ] **Step 3: Commit**

```bash
git add tests/duel_training_smoke_test.sh
git commit -m "test(duel): smoke do treino de gestos"
```

---

### Task 5: Aviso de carga máxima

**Files:**
- Create: `scripts/games/duel/DuelAssist.cs`
- Create: `GenkiDama.Tests/DuelAssistTests.cs`
- Modify: `scripts/games/duel/DuelDirector.cs`
- Modify: `scripts/games/duel/DuelHud.cs`
- Modify: `scripts/games/duel/Duelist.cs`

**Interfaces:**
- Produces:
  ```csharp
  public static class DuelAssist
  {
      public const float FullCharge = 0.98f;
      public static bool IsFullCharge(float charge);
      public static string Text(string player, IDuelistInput input, string character);
      public static Color Color(IDuelistInput input);
  }
  ```

- [ ] **Step 1: Write the failing tests**

```csharp
[Test]
public void Full_charge_text_asks_to_fire()
{
    IDuelistInput input = new FakeInput { Charge = 0.99f };
    Assert.That(DuelAssist.IsFullCharge(0.99f), Is.True);
    Assert.That(DuelAssist.Text("P1", input, "GOKU"), Does.Contain("CARGA MÁXIMA"));
}

[Test]
public void Below_threshold_keeps_normal_charge_text()
{
    IDuelistInput input = new FakeInput { Charge = 0.60f };
    Assert.That(DuelAssist.IsFullCharge(0.60f), Is.False);
    Assert.That(DuelAssist.Text("P1", input, "GOKU"), Does.Contain("ESTIQUE"));
}

[Test]
public void Full_charge_threshold_is_inclusive()
{
    Assert.That(DuelAssist.IsFullCharge(0.98f), Is.True);
    Assert.That(DuelAssist.IsFullCharge(0.97f), Is.False);
}
```

`FakeInput` implementa `IDuelistInput` com `OutOfFrame=false`, `Charge`, `Update` vazio, `TryConsumeFire` falso e `ResetPending` vazio.

- [ ] **Step 2: Run to verify failure**

Expected: FAIL de compilação.

- [ ] **Step 3: Implement and wire**

- Mova `AssistText`/`AssistColor` do `DuelDirector` para `DuelAssist`, usando `DuelAssist.FullCharge` antes de `MinCharge`.
- `DuelDirector` passa a chamar `DuelAssist.Text/Color`.
- `DuelHud.Update`: se `charge >= DuelAssist.FullCharge` e ainda não estava cheia, inicia um tween de `modulate` repetido na barra; se cair abaixo de `FullCharge - 0.05`, mata o tween e restaura. Guarde o tween por jogador.
- `Duelist.SetCharge`: se `charge >= DuelAssist.FullCharge`, inicia um tween de escala repetido no orbe; abaixo do limiar, mata e restaura a escala.

- [ ] **Step 4: Run tests and headless**

Run: `dotnet test "DBZ Project.sln" --nologo -v q`
Run: `DUEL_AUTOPLAY=1 "$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" --headless --path . scenes/games/duel/Duel.tscn --quit-after 600`
Expected: PASS e sem `SCRIPT ERROR`.

- [ ] **Step 5: Commit**

```bash
git add scripts/games/duel/DuelAssist.cs GenkiDama.Tests/DuelAssistTests.cs scripts/games/duel/DuelDirector.cs scripts/games/duel/DuelHud.cs scripts/games/duel/Duelist.cs
git commit -m "feat(duel): aviso de carga máxima"
```

---

### Task 6: Juice visual do disparo

**Files:**
- Create: `scripts/games/duel/HitStop.cs`
- Create: `GenkiDama.Tests/HitStopTests.cs`
- Modify: `scripts/games/duel/DuelDirector.cs`

**Interfaces:**
- Produces:
  ```csharp
  public sealed class HitStop
  {
      public const double Duration = 0.06;
      public bool Active { get; }
      public void Trigger(double now);
      public bool Expired(double now);
  }
  ```
- Director guarda `_camera`, `_cameraBase`, `_shakeUntil`, `_shakeStrength`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test]
public void Hit_stop_expires_after_duration()
{
    HitStop stop = new();
    stop.Trigger(10.0);
    Assert.That(stop.Active, Is.True);
    Assert.That(stop.Expired(10.0 + HitStop.Duration + 0.001), Is.True);
    Assert.That(stop.Active, Is.False);
}
```

- [ ] **Step 2: Run to verify failure**

Expected: FAIL de compilação.

- [ ] **Step 3: Implement**

- `DuelDirector.SpawnImpact`: além do burst, chama `_hitStop.Trigger(now)`, `Engine.TimeScale = 0.05`, e agenda o restauro por `Time.GetTicksMsec` (não por `delta`).
- `_Process`: no início, se `_hitStop.Expired(nowReal)` e `Engine.TimeScale != 1.0`, restaura.
- `_ExitTree`: restaura `Engine.TimeScale = 1.0`.
- `DamageNumber(target, amount)`: `Label3D` no peito, billboard, sobe 0.6 e some em 0.7 s via tween; `QueueFree`.
- Tremor: `_cameraBase = _camera.Position`; em `_Process`, se `now < _shakeUntil`, aplica `HOffset/VOffset` aleatórios com amplitude decaindo e restaura ao fim.
- Limite o tremor/hit-stop no autoplay para não engasgar o headless (ex.: só metade da força).

- [ ] **Step 4: Run tests and smoke**

Run: `dotnet test "DBZ Project.sln" --nologo -v q`
Run: `./tests/duel_smoke_test.sh`
Expected: ambos PASS.

- [ ] **Step 5: Commit**

```bash
git add scripts/games/duel/HitStop.cs GenkiDama.Tests/HitStopTests.cs scripts/games/duel/DuelDirector.cs
git commit -m "feat(duel): hit-stop, tremor e números de dano"
```

---

### Task 7: Documentação e verificação final

**Files:**
- Modify: `docs/duel.md`
- Modify: `docs/roadmap.md`

- [ ] **Step 1: Document**

Em `docs/duel.md`, na seção de feedback visual, acrescente o treino, o aviso de carga máxima e o juice. Em `docs/roadmap.md`, marque A como concluída e mantenha defesa/esquiva nos próximos passos.

- [ ] **Step 2: Run everything**

```bash
dotnet test "DBZ Project.sln" --nologo -v q
PYTHONPATH=tools .venv/bin/python -m unittest discover -s tools/pose_service/tests -t tools -p 'test_*.py'
./tests/duel_smoke_test.sh
./tests/duel_training_smoke_test.sh
```

Expected: tudo verde.

- [ ] **Step 3: Commit**

```bash
git add docs/duel.md docs/roadmap.md
git commit -m "docs: treino, carga máxima e juice do duelo"
```
