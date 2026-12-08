# Duelo — Confronto de Feixes (B) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fazer dois disparos simultâneos virarem uma disputa visual de feixes, com o dano aplicado só no fim.

**Architecture:** `DuelFlow` ganha um estado de confronto puro, com dano adiado em 0,9 s e timeout com precedência. `KamehamehaBeam` ganha feixes mantidos e limpeza; o director consome o `ClashEvent` e anima, sem duplicar feixes curtos.

**Tech Stack:** Godot 4.7 C#/.NET 8.

**Spec:** `docs/superpowers/specs/2026-12-08-duel-increments-design.md`

## Global Constraints

- O confronto não muda `DuelRules.ClashDamage`; só muda **quando** o dano é aplicado.
- `DuelFlow` continua puro (sem nós Godot) e testável.
- Enquanto o confronto está pendente, novos disparos são ignorados.
- Timeout espera o confronto; K.O. no confronto vale como K.O.
- Um commit por tarefa.

## Review Focus

- Dois disparos fora da janela de 0,2 s continuam virando dois danos normais.
- Empate de carga no confronto: zero dano, sem travar o round.
- Disparo novo durante o confronto não cria feixe fantasma.
- Timeout no mesmo frame do fim do confronto usa o HP pós-confronto.
- `KamehamehaBeam.Clear()` no meio de um `Fire` normal não deixa nó órfão.

---

### Task 1: Regras do confronto no `DuelFlow`

**Files:**
- Modify: `scripts/games/duel/DuelFlow.cs`
- Modify: `GenkiDama.Tests/DuelFlowTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public readonly record struct ClashEvent(
      string DuelistA, string DuelistB,
      float ChargeA, float ChargeB,
      string WinnerId, int Damage,
      double StartedAt);

  public const double ClashSeconds = 0.9;
  public bool ClashPending { get; }
  public bool TryTakeClash(out ClashEvent clash);
  ```

- [ ] **Step 1: Write the failing tests**

Adicione em `DuelFlowTests`:

```csharp
[Test]
public void Clash_defers_damage_until_it_resolves()
{
    var flow = StartedFlow();
    flow.RegisterFire(new FireEvent("goku", 0.8f, 10.0, false));
    flow.RegisterFire(new FireEvent("buu", 0.4f, 10.1, false));

    flow.Tick(10.3); // dentro da janela, confronto criado
    Assert.That(flow.ClashPending, Is.True);
    Assert.That(flow.HpB, Is.EqualTo(100));
    Assert.That(flow.TryTakeClash(out ClashEvent clash), Is.True);
    Assert.That(clash.WinnerId, Is.EqualTo("goku"));

    flow.Tick(10.3 + DuelFlow.ClashSeconds + 0.01);
    Assert.That(flow.ClashPending, Is.False);
    Assert.That(flow.HpB, Is.LessThan(100));
}

[Test]
public void Equal_charge_clash_deals_no_damage()
{
    var flow = StartedFlow();
    flow.RegisterFire(new FireEvent("goku", 0.6f, 10.0, false));
    flow.RegisterFire(new FireEvent("buu", 0.6f, 10.05, false));

    flow.Tick(10.3);
    flow.Tick(10.3 + DuelFlow.ClashSeconds + 0.01);
    Assert.That(flow.HpA, Is.EqualTo(100));
    Assert.That(flow.HpB, Is.EqualTo(100));
}

[Test]
public void Fire_during_pending_clash_is_ignored()
{
    var flow = StartedFlow();
    flow.RegisterFire(new FireEvent("goku", 0.8f, 10.0, false));
    flow.RegisterFire(new FireEvent("buu", 0.4f, 10.1, false));
    flow.Tick(10.3);

    flow.RegisterFire(new FireEvent("goku", 1.0f, 10.4, false));
    Assert.That(flow.ClashPending, Is.True);
}

[Test]
public void Timeout_waits_for_pending_clash()
{
    var flow = StartedFlow();
    double t = DuelFlow.CountdownSeconds + 0.01 + DuelRules.RoundSeconds - 0.1;
    flow.RegisterFire(new FireEvent("goku", 0.8f, t, false));
    flow.RegisterFire(new FireEvent("buu", 0.4f, t + 0.05, false));

    flow.Tick(t + 0.3); // criou o confronto e já passou do tempo de round
    Assert.That(flow.Phase, Is.EqualTo(DuelPhase.Fight));
    Assert.That(flow.ClashPending, Is.True);

    flow.Tick(t + 0.3 + DuelFlow.ClashSeconds + 0.01);
    Assert.That(flow.Phase, Is.Not.EqualTo(DuelPhase.Fight));
}
```

`StartedFlow` precisa iniciar e pular o countdown:

```csharp
private static DuelFlow StartedFlow()
{
    var flow = new DuelFlow("goku", "buu");
    flow.StartRound(0.0);
    flow.Tick(DuelFlow.CountdownSeconds + 0.01);
    return flow;
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test "DBZ Project.sln" --nologo -v q`
Expected: FAIL de compilação.

- [ ] **Step 3: Implement**

- `ResolvePending`: se `fires.Count == 2` e a diferença ≤ `ClashWindowSeconds`, calcule vencedor e dano, guarde `_pendingClash`, marque `_clashAvailable = true`, limpe `_pending` e **não** aplique dano.
- `Tick`: antes de `ResolvePending`, se `_pendingClash != null && now - StartedAt >= ClashSeconds`, aplique o dano (se `Damage > 0`) e limpe. Depois siga o fluxo normal (timeout).
- `RegisterFire`: se `ClashPending`, retorne sem registrar.
- `ClashPending => _pendingClash != null`.
- `TryTakeClash`: retorna uma vez, quando `_clashAvailable`; zera a flag.
- `StartRound`/`StartSuddenDeath`: limpem o confronto pendente.
- Sudden death: o dano do confronto pode encerrar o round; a lógica existente de `ApplyDamage` já cobre, mas garanta que o `ApplyDamage` do confronto é chamado uma única vez.

- [ ] **Step 4: Run tests**

Run: `dotnet test "DBZ Project.sln" --nologo -v q`
Expected: PASS, incluindo os testes antigos de confronto imediato (ajuste-os se assumiam dano na hora).

- [ ] **Step 5: Commit**

```bash
git add scripts/games/duel/DuelFlow.cs GenkiDama.Tests/DuelFlowTests.cs
git commit -m "feat(duel): confronto de feixes com dano adiado"
```

---

### Task 2: Feixes mantidos e limpeza no `KamehamehaBeam`

**Files:**
- Modify: `scripts/games/duel/KamehamehaBeam.cs`

**Interfaces:**
- Produces:
  ```csharp
  public void Clear();
  public void StartClash(
      Vector3 fromA, Vector3 fromB,
      float chargeA, float chargeB,
      bool winnerIsA, float duration);
  ```

- [ ] **Step 1: Refactor `Fire` into a reusable helper**

Extraia a criação do holder/feixe para `private Node3D CreateSegment(Vector3 from, Vector3 to, float charge, Color tint)` e mantenha `Fire(...)` com o tween atual de fade/free. Guarde os holders ativos numa `List<Node3D>`.

- [ ] **Step 2: Implement `Clear()`**

Percorre a lista, dá `QueueFree` nos holders válidos, limpa a lista e zera referências.

- [ ] **Step 3: Implement `StartClash`**

- `meet = (fromA + fromB) * 0.5f`, deslocado na direção do perdedor por `0.35f * (chargeWinner - chargeLoser)` no eixo entre A e B.
- Crie dois segmentos: A→meet e B→meet, com as cargas respectivas.
- Crie um orbe no `meet` (esfera emissiva + `OmniLight3D`), com pulso de escala via tween.
- Adicione partículas simples (`CpuParticles3D`) no encontro.
- Tween um leve deslocamento do ponto de encontro na direção do vencedor e, ao fim de `duration`, `Clear()`.

- [ ] **Step 4: Build and headless**

Run: `dotnet build "DBZ Project.sln" -v q --nologo`
Run: `./tests/duel_smoke_test.sh`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add scripts/games/duel/KamehamehaBeam.cs
git commit -m "feat(duel): feixes mantidos e visual de confronto"
```

---

### Task 3: Integração no director

**Files:**
- Modify: `scripts/games/duel/DuelDirector.cs`

**Interfaces:**
- Consumes: `DuelFlow.ClashPending`, `TryTakeClash`, `KamehamehaBeam.Clear/StartClash`.
- Produces: confronto visível em partida real e autoplay.

- [ ] **Step 1: Skip fires while pending**

Em `_Process`, antes de `ConsumeFire`:

```csharp
if (_flow.ClashPending)
{
    _inputA.ResetPending();
    _inputB.ResetPending();
}
else
{
    ConsumeFire("goku", _goku, _buu, _inputA);
    ConsumeFire("buu", _buu, _goku, _inputB);
}
```

- [ ] **Step 2: Play the clash**

Depois de `_flow.Tick(_clock)` e `HandlePhaseChange`:

```csharp
if (_flow.TryTakeClash(out ClashEvent clash))
{
    Vector3 fromA = _goku.GlobalPosition + Vector3.Up * _goku.ChestHeight;
    Vector3 fromB = _buu.GlobalPosition + Vector3.Up * _buu.ChestHeight;
    _beam.Clear();
    _beam.StartClash(
        fromA, fromB,
        clash.ChargeA, clash.ChargeB,
        clash.WinnerId == "goku",
        (float)DuelFlow.ClashSeconds);
    _hud.SetCenter("CONFRONTO!");
    _hud.SetHint("DISPUTA DE KI");
    GD.Print($"Duel: confronto {clash.ChargeA:0.00} x {clash.ChargeB:0.00}.");
}
```

- [ ] **Step 3: Sync damage after resolution**

`SyncDamage` já roda todo frame e detecta a queda de HP; o impacto, o hit-stop e o número de dano acontecem quando o flow aplicar o dano, no fim do confronto. Confirme que o `SpawnImpact` não é chamado duas vezes.

- [ ] **Step 4: Headless autoplay**

Run:
```bash
DUEL_AUTOPLAY=1 "$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" \
  --headless --path . scenes/games/duel/Duel.tscn --quit-after 6000
```
Expected: logs de `Duel: confronto` e nenhum `SCRIPT ERROR`.

- [ ] **Step 5: Run full tests and commit**

```bash
dotnet test "DBZ Project.sln" --nologo -v q
git add scripts/games/duel/DuelDirector.cs
git commit -m "feat(duel): director anima o confronto e adia o dano"
```

---

### Task 4: Documentação e verificação

**Files:**
- Modify: `docs/duel.md`
- Modify: `docs/roadmap.md`

- [ ] **Step 1: Document**

Em `docs/duel.md`, na seção de regras, explique que o confronto agora tem uma disputa de ~0,9 s e que o dano é aplicado no fim. Em `docs/roadmap.md`, marque B como concluída.

- [ ] **Step 2: Verification**

```bash
dotnet test "DBZ Project.sln" --nologo -v q
./tests/duel_smoke_test.sh
```

- [ ] **Step 3: Commit**

```bash
git add docs/duel.md docs/roadmap.md
git commit -m "docs: confronto de feixes"
```
