# Duelo — Arcade e Torneio (C) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Transformar o duelo num modo arcade de totem: atração, ranking focado em torneios, revanche e torneio local de 4/8 jogadores.

**Architecture:** `DuelLaunch` guarda só a partida atual; `TournamentRuntime` sobrevive ao ida-e-volta entre bracket e duelo. `TournamentState` é puro e testável. `DuelStats` só registra torneios. O menu ganha timer de inatividade para o modo atração.

**Tech Stack:** Godot 4.7 C#/.NET 8.

**Spec:** `docs/superpowers/specs/2026-12-08-duel-increments-design.md`

## Global Constraints

- Ranking focado em torneios: casual e atração **não** contam.
- `DuelLaunch` é limpo depois de lido no `_Ready`; `TournamentRuntime` persiste até o torneio acabar ou o jogador sair do bracket.
- Atração nunca congela no resultado: recomeça sozinha após ~2 s; qualquer input volta ao menu.
- Nomes de torneio aparecem nas etiquetas 3D, HP, assistência e resultado.
- Um commit por tarefa.

## Review Focus

- Entrar no bracket “do zero” não pode herdar um `PendingWinner` antigo.
- Sair do bracket no meio limpa o `TournamentRuntime` (sem vencedor pendente).
- `IdleTimer` dispara uma única vez ao cruzar o limite e reseta com input.
- Torneio de 4 e de 8 jogadores geram todas as partidas e um campeão.
- `TournamentRuntime.CompletionRecorded` evita registrar a mesma conclusão duas vezes.

---

### Task 1: Timer de inatividade

**Files:**
- Create: `scripts/games/duel/IdleTimer.cs`
- Create: `GenkiDama.Tests/IdleTimerTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public sealed class IdleTimer
  {
      public double TimeoutSeconds { get; }
      public double Elapsed { get; }
      public bool Expired { get; }
      public IdleTimer(double timeoutSeconds);
      public bool Tick(double delta); // true uma única vez ao cruzar o limite
      public void Reset();
  }
  ```

- [ ] **Step 1: Write the failing tests**

```csharp
[Test]
public void Tick_returns_true_once_when_timeout_is_reached()
{
    IdleTimer timer = new(20.0);
    Assert.That(timer.Tick(19.0), Is.False);
    Assert.That(timer.Tick(1.0), Is.True);
    Assert.That(timer.Tick(1.0), Is.False);
    Assert.That(timer.Expired, Is.True);
}

[Test]
public void Reset_restarts_the_countdown()
{
    IdleTimer timer = new(5.0);
    timer.Tick(5.0);
    timer.Reset();
    Assert.That(timer.Expired, Is.False);
    Assert.That(timer.Elapsed, Is.EqualTo(0.0).Within(0.001));
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test "DBZ Project.sln" --nologo -v q`
Expected: FAIL de compilação.

- [ ] **Step 3: Implement**

Some `delta` ao `Elapsed`; retorne `true` apenas no tick em que `Elapsed` cruza `TimeoutSeconds`. `Reset` zera `Elapsed` e `Expired`.

- [ ] **Step 4: Run tests and commit**

```bash
dotnet test "DBZ Project.sln" --nologo -v q
git add scripts/games/duel/IdleTimer.cs GenkiDama.Tests/IdleTimerTests.cs
git commit -m "feat(duel): timer de inatividade"
```

---

### Task 2: Estado puro do torneio

**Files:**
- Create: `scripts/games/duel/TournamentState.cs`
- Create: `GenkiDama.Tests/TournamentStateTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public sealed class TournamentMatch
  {
      public int Round { get; }
      public string PlayerA { get; }
      public string PlayerB { get; }
      public string Winner { get; }
      public bool IsReady { get; }
      public bool IsComplete { get; }
  }

  public sealed class TournamentState
  {
      public int PlayerCount { get; }
      public IReadOnlyList<TournamentMatch> Matches { get; }
      public TournamentMatch CurrentMatch { get; }
      public bool IsComplete { get; }
      public string Champion { get; }
      public static TournamentState Create(int playerCount); // 4 ou 8
      public void Advance(string winner);
  }
  ```
- Jogadores são `JOGADOR 1..N`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test]
public void Four_player_bracket_advances_to_a_champion()
{
    TournamentState state = TournamentState.Create(4);
    Assert.That(state.Matches, Has.Count.EqualTo(3));

    Assert.That(state.CurrentMatch.PlayerA, Is.EqualTo("JOGADOR 1"));
    Assert.That(state.CurrentMatch.PlayerB, Is.EqualTo("JOGADOR 2"));
    state.Advance("JOGADOR 1");

    Assert.That(state.CurrentMatch.PlayerA, Is.EqualTo("JOGADOR 3"));
    state.Advance("JOGADOR 3");

    Assert.That(state.CurrentMatch.PlayerA, Is.EqualTo("JOGADOR 1"));
    Assert.That(state.CurrentMatch.PlayerB, Is.EqualTo("JOGADOR 3"));
    state.Advance("JOGADOR 1");

    Assert.That(state.IsComplete, Is.True);
    Assert.That(state.Champion, Is.EqualTo("JOGADOR 1"));
}

[Test]
public void Eight_player_bracket_has_seven_matches()
{
    TournamentState state = TournamentState.Create(8);
    Assert.That(state.Matches, Has.Count.EqualTo(7));
}

[Test]
public void Invalid_winner_is_rejected()
{
    TournamentState state = TournamentState.Create(4);
    Assert.Throws<ArgumentException>(() => state.Advance("JOGADOR 4"));
}
```

- [ ] **Step 2: Run to verify failure**

Expected: FAIL de compilação.

- [ ] **Step 3: Implement**

Monte as partidas em ordem de round. Rodada 0 pareia 1×2, 3×4, etc. Rodadas seguintes começam vazias e recebem os vencedores quando as duas partidas alimentadoras terminam. `CurrentMatch` é a primeira partida pronta e sem vencedor. `Advance` valida que o vencedor está na partida atual, grava e preenche a próxima quando possível. `Champion` é o vencedor da final. Rejeite `playerCount` diferente de 4/8.

- [ ] **Step 4: Run tests and commit**

```bash
git add scripts/games/duel/TournamentState.cs GenkiDama.Tests/TournamentStateTests.cs
git commit -m "feat(duel): estado puro do torneio"
```

---

### Task 3: Contexto de lançamento e runtime do torneio

**Files:**
- Create: `scripts/games/duel/DuelLaunch.cs`
- Create: `scripts/games/duel/TournamentRuntime.cs`
- Create: `GenkiDama.Tests/DuelLaunchTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public enum DuelLaunchMode { Casual, Attract, Tournament }

  public static class DuelLaunch
  {
      public static DuelLaunchMode Mode { get; }
      public static string PlayerALabel { get; }
      public static string PlayerBLabel { get; }
      public static string ReturnScene { get; }
      public static void StartCasual();
      public static void StartAttract();
      public static void StartTournament(string a, string b, string returnScene);
      public static void Clear(); // volta para Casual e zera rótulos
  }

  public static class TournamentRuntime
  {
      public static TournamentState Active { get; }
      public static string PendingWinner { get; }
      public static bool CompletionRecorded { get; }
      public static void Start(TournamentState state);
      public static void SetPendingWinner(string player);
      public static string TakePendingWinner();
      public static void MarkCompletionRecorded();
      public static void Clear();
  }
  ```

- [ ] **Step 1: Write the failing tests**

```csharp
[SetUp]
public void SetUp()
{
    DuelLaunch.Clear();
    TournamentRuntime.Clear();
}

[Test]
public void Clear_returns_to_casual_and_drops_labels()
{
    DuelLaunch.StartTournament("JOGADOR 1", "JOGADOR 2", "res://bracket.tscn");
    DuelLaunch.Clear();
    Assert.That(DuelLaunch.Mode, Is.EqualTo(DuelLaunchMode.Casual));
    Assert.That(DuelLaunch.PlayerALabel, Is.Empty);
}

[Test]
public void Pending_winner_is_consumed_once()
{
    TournamentRuntime.Start(TournamentState.Create(4));
    TournamentRuntime.SetPendingWinner("JOGADOR 1");
    Assert.That(TournamentRuntime.TakePendingWinner(), Is.EqualTo("JOGADOR 1"));
    Assert.That(TournamentRuntime.TakePendingWinner(), Is.Null);
}

[Test]
public void Clear_drops_tournament_and_completion_flag()
{
    TournamentRuntime.Start(TournamentState.Create(4));
    TournamentRuntime.SetPendingWinner("JOGADOR 1");
    TournamentRuntime.MarkCompletionRecorded();
    TournamentRuntime.Clear();
    Assert.That(TournamentRuntime.Active, Is.Null);
    Assert.That(TournamentRuntime.PendingWinner, Is.Null);
    Assert.That(TournamentRuntime.CompletionRecorded, Is.False);
}

[Test]
public void Completion_flag_is_sticky_until_clear()
{
    TournamentRuntime.Start(TournamentState.Create(4));
    Assert.That(TournamentRuntime.CompletionRecorded, Is.False);
    TournamentRuntime.MarkCompletionRecorded();
    Assert.That(TournamentRuntime.CompletionRecorded, Is.True);
}
```

- [ ] **Step 2: Run to verify failure**

Expected: FAIL de compilação.

- [ ] **Step 3: Implement**

`DuelLaunch` é só armazenamento estático; não conhece cenas. `TournamentRuntime` guarda o estado ativo, o vencedor pendente e a flag de conclusão registrada.

- [ ] **Step 4: Run tests and commit**

```bash
git add scripts/games/duel/DuelLaunch.cs scripts/games/duel/TournamentRuntime.cs GenkiDama.Tests/DuelLaunchTests.cs
git commit -m "feat(duel): contexto de lançamento e runtime do torneio"
```

---

### Task 4: Modo atração

**Files:**
- Modify: `scripts/games/duel/DuelMenu.cs`
- Modify: `scripts/games/duel/DuelDirector.cs`
- Modify: `scripts/games/duel/DuelHud.cs`

**Interfaces:**
- Consumes: `IdleTimer` (Task 1), `DuelLaunch` (Task 3).
- Produces: `DuelHud.SetAttract(bool visible)`.

- [ ] **Step 1: Menu idle timer**

- Em `DuelMenu`, crie `private readonly IdleTimer _idle = new(20.0);`.
- `_Process(delta)`: se `_idle.Tick(delta)`, `DuelLaunch.StartAttract(); GetTree().ChangeSceneToFile(DuelScene);`.
- Em `_UnhandledInput` e `_Input`, chame `_idle.Reset()` em qualquer evento de tecla/mouse.
- `SetProcess(true)` no `_Ready`.

- [ ] **Step 2: Attract in the director**

- `_Ready`: leia `DuelLaunch.Mode`, rótulos e `ReturnScene` para campos; chame `DuelLaunch.Clear()`.
- `bool _attract = _launchMode == DuelLaunchMode.Attract;`.
- `BuildInputs`: se `_attract`, dois `CpuDuelistInput` e retorne antes de subir o serviço.
- `BuildHud`: `_hud.SetPreviewEnabled(!_attract)`; `_hud.SetAttract(_attract)`.
- `_UnhandledInput`: se `_attract` e já passaram 0,5 s do `_Ready`, qualquer tecla/clique → `GetTree().ChangeSceneToFile(MenuScene)`.
- `_Process`: em atração, `_autoplay` deve ser verdadeiro para a partida começar sem câmera.

- [ ] **Step 3: HUD overlay**

Em `DuelHud`, crie um `Label` central “MODO ATRAÇÃO — PRESSIONE QUALQUER TECLA” escondido por padrão; `SetAttract(bool)` mostra/esconde e esconde as barras de jogador quando visível (ou mantém; escolha visual). Não bloqueie a HUD de HP.

- [ ] **Step 4: Attract result loop**

Em `DuelDirector`, no `MatchResult`:
- Se `_attract`: após 2 s, `DuelLaunch.StartAttract(); GetTree().ReloadCurrentScene();`.
- Qualquer input antes disso volta ao `DuelMenu` (regra do Step 2).

- [ ] **Step 5: Build and headless**

Run: `dotnet build "DBZ Project.sln" -v q --nologo`
Run: `DUEL_AUTOPLAY=1 "$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" --headless --path . scenes/games/duel/Duel.tscn --quit-after 6000`
Expected: sem `SCRIPT ERROR`.

- [ ] **Step 6: Commit**

```bash
git add scripts/games/duel/DuelMenu.cs scripts/games/duel/DuelDirector.cs scripts/games/duel/DuelHud.cs
git commit -m "feat(duel): modo atração no menu"
```

---

### Task 5: Ranking focado em torneios

**Files:**
- Create: `scripts/games/duel/DuelStats.cs`
- Create: `GenkiDama.Tests/DuelStatsTests.cs`
- Modify: `scripts/games/duel/DuelMenu.cs`

**Interfaces:**
- Produces:
  ```csharp
  public struct DuelStatsData
  {
      public int TournamentsCompleted;
      public int TournamentMatches;
      public float BestCharge;
  }

  public static class DuelStatsCodec
  {
      public static string Serialize(DuelStatsData data);
      public static DuelStatsData Deserialize(string json);
  }

  public static class DuelStats
  {
      public static DuelStatsData Data { get; }
      public static void EnsureLoaded();
      public static void RecordTournamentMatch(float bestCharge);
      public static void RecordTournamentCompleted();
      public static void Save();

      // Puros, para teste:
      public static DuelStatsData ApplyMatch(DuelStatsData data, float bestCharge);
      public static DuelStatsData ApplyCompleted(DuelStatsData data);
  }
  ```

- [ ] **Step 1: Write the failing codec tests**

```csharp
[Test]
public void Codec_round_trips_values()
{
    var data = new DuelStatsData
    {
        TournamentsCompleted = 2,
        TournamentMatches = 9,
        BestCharge = 0.96f,
    };
    DuelStatsData parsed = DuelStatsCodec.Deserialize(DuelStatsCodec.Serialize(data));
    Assert.That(parsed.TournamentsCompleted, Is.EqualTo(2));
    Assert.That(parsed.TournamentMatches, Is.EqualTo(9));
    Assert.That(parsed.BestCharge, Is.EqualTo(0.96f).Within(0.001f));
}

[Test]
public void Codec_defaults_missing_fields_to_zero()
{
    DuelStatsData parsed = DuelStatsCodec.Deserialize("{}");
    Assert.That(parsed.TournamentsCompleted, Is.EqualTo(0));
    Assert.That(parsed.TournamentMatches, Is.EqualTo(0));
    Assert.That(parsed.BestCharge, Is.EqualTo(0.0f));
}

[Test]
public void Tournament_match_counts_and_raises_best_charge()
{
    DuelStatsData data = DuelStats.ApplyMatch(default, 0.7f);
    data = DuelStats.ApplyMatch(data, 0.5f);
    Assert.That(data.TournamentMatches, Is.EqualTo(2));
    Assert.That(data.BestCharge, Is.EqualTo(0.7f).Within(0.001f));
}

[Test]
public void Completed_tournament_increments_only_the_completed_count()
{
    DuelStatsData data = DuelStats.ApplyCompleted(DuelStats.ApplyMatch(default, 0.9f));
    Assert.That(data.TournamentsCompleted, Is.EqualTo(1));
    Assert.That(data.TournamentMatches, Is.EqualTo(1));
}
```

- [ ] **Step 2: Run to verify failure**

Expected: FAIL de compilação.

- [ ] **Step 3: Implement**

- `DuelStatsCodec` usa `System.Text.Json` com propriedades `tournaments_completed`, `tournament_matches`, `best_charge`.
- `DuelStats` carrega de `user://duel_stats.json` no primeiro uso, grava a cada registro. Use `FileAccess`/`Json` do Godot, como o resto do projeto.
- `RecordTournamentMatch`: `TournamentMatches++`, `BestCharge = Math.Max(BestCharge, clamp(bestCharge))`.
- `RecordTournamentCompleted`: `TournamentsCompleted++`.
- Nada de casual/atração.

- [ ] **Step 4: Show in the menu**

Em `DuelMenu._Ready`, chame `DuelStats.EnsureLoaded()` e adicione um label:

```
TORNEIOS 2 // LUTAS 9 // MELHOR CARGA 96%
```

Atualize ao voltar de um torneio (o `_Ready` recarrega).

- [ ] **Step 5: Run tests and commit**

```bash
dotnet test "DBZ Project.sln" --nologo -v q
git add scripts/games/duel/DuelStats.cs GenkiDama.Tests/DuelStatsTests.cs scripts/games/duel/DuelMenu.cs
git commit -m "feat(duel): ranking focado em torneios"
```

---

### Task 6: Revanche rápida

**Files:**
- Modify: `scripts/games/duel/DuelDirector.cs`
- Modify: `scripts/games/duel/DuelHud.cs`

- [ ] **Step 1: Implement**

- No `MatchResult` casual (nem atração, nem torneio):
  - `_hud.SetHint("ENTER PARA REVANCHE // VOLTANDO AO MENU...")`.
  - Se `Input.IsActionJustPressed("ui_accept")`, `GetTree().ReloadCurrentScene()`.
  - O timer de 3,5 s continua indo ao `MenuScene` se ninguém apertar.
- Não mostrar revanche em atração/torneio.

- [ ] **Step 2: Build and headless**

Run: `./tests/duel_smoke_test.sh`
Expected: PASS (o autoplay não aperta ENTER).

- [ ] **Step 3: Commit**

```bash
git add scripts/games/duel/DuelDirector.cs scripts/games/duel/DuelHud.cs
git commit -m "feat(duel): revanche rápida no resultado"
```

---

### Task 7: Cena de bracket e integração do torneio

**Files:**
- Create: `scripts/games/duel/TournamentBracket.cs`
- Create: `scenes/games/duel/TournamentBracket.tscn`
- Modify: `scripts/games/duel/DuelMenu.cs`
- Modify: `scripts/games/duel/DuelDirector.cs`
- Modify: `scripts/games/duel/DuelHud.cs`

**Interfaces:**
- Consumes: `TournamentState`, `TournamentRuntime`, `DuelLaunch`, `DuelStats`.
- Produces: fluxo completo bracket → duelo → bracket → campeão.

- [ ] **Step 1: Create the scene**

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://scripts/games/duel/TournamentBracket.cs" id="1"]

[node name="TournamentBracket" type="Control"]
script = ExtResource("1")
```

- [ ] **Step 2: Implement the bracket**

- `_Ready`:
  - `DuelStats.EnsureLoaded()`.
  - `SetAnchorsAndOffsetsPreset(FullRect)`, fundo escuro, fontes Bangers/Rajdhani.
  - Se `TournamentRuntime.Active == null`: título “TORNEIO LOCAL”, botões “4 JOGADORES” e “8 JOGADORES”, e um “VOLTAR”.
  - Se ativo: consuma `PendingWinner` (se houver) com `Active.Advance(...)`; se `Active.IsComplete`: mostre o campeão, registre `DuelStats.RecordTournamentCompleted()` uma única vez (via `CompletionRecorded`) e ofereça “NOVO TORNEIO”.
  - Senão: desenhe as partidas (rodada, jogadores, vencedor), destaque `CurrentMatch` e mostre “COMEÇAR LUTA”.
- “COMEÇAR LUTA”: `DuelLaunch.StartTournament(current.PlayerA, current.PlayerB, SceneFilePath); GetTree().ChangeSceneToFile(DuelScene);`.
- `ESC`: `TournamentRuntime.Clear();` e volta ao `DuelMenu`.

- [ ] **Step 3: Menu entry**

Em `DuelMenu`, adicione o botão “TORNEIO LOCAL” e trate `mode == "tournament"` → abre `TournamentBracket.tscn`.

- [ ] **Step 4: Director integration**

- Leia `DuelLaunch` no `_Ready` para `_launchMode`, `_playerALabel`, `_playerBLabel`, `_returnScene` e limpe.
- `BuildInputs`: torneio força `twoPlayers = true` (dois `PoseDuelistInput`), mesmo que `GameSettings.DuelMode` seja `cpu`.
- `BuildFighters`: use `_playerALabel`/`_playerBLabel` nas etiquetas; casual mantém GOKU/KID BUU.
- `DuelHud.SetPlayerNames(a, b)` atualiza os rótulos de HP; `HandlePhaseChange` usa os nomes no resultado.
- Em torneio, cada disparo válido atualiza `_maxCharge` com a maior carga dos dois inputs.
- No `MatchResult` de torneio:
  - vencedor = `WinsA > WinsB ? _playerALabel : _playerBLabel`;
  - `DuelStats.RecordTournamentMatch(_maxCharge);`
  - `TournamentRuntime.SetPendingWinner(vencedor);`
  - após 2,5 s, `GetTree().ChangeSceneToFile(_returnScene);`
- Não registre estatística de torneio fora do modo torneio.

- [ ] **Step 5: Build and run a short headless bracket**

Run: `dotnet build "DBZ Project.sln" -v q --nologo`
Run: `"$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" --headless --path . scenes/games/duel/TournamentBracket.tscn --quit-after 180`
Expected: sem `SCRIPT ERROR`.

- [ ] **Step 6: Commit**

```bash
git add scripts/games/duel/TournamentBracket.cs scenes/games/duel/TournamentBracket.tscn scripts/games/duel/DuelMenu.cs scripts/games/duel/DuelDirector.cs scripts/games/duel/DuelHud.cs
git commit -m "feat(duel): torneio local de 4 e 8 jogadores"
```

---

### Task 8: Documentação e verificação final

**Files:**
- Modify: `docs/duel.md`
- Modify: `docs/roadmap.md`

- [ ] **Step 1: Document**

Em `docs/duel.md`, documente atração, ranking, revanche e torneio. Em `docs/roadmap.md`, marque C como concluída e mantenha defesa/esquiva nos próximos passos.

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
git commit -m "docs: modo atração, ranking e torneio"
```
