# Telas de Menu DBZ (Seletor + Duelo) — Plano de Implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Elevar o seletor de jogos e o menu do Duelo Kamehameha ao acabamento do menu do Genki Dama, com um kit visual DBZ compartilhado, dossiê/ficha por foco e sem a orbe.

**Architecture:** Modelos puros (`GameSelectModel`, `GameSelectPreview`, `DuelMenuModes`) dirigem duas telas montadas em código. Um kit em `scripts/shared/ui/menu/` fornece tema, card, emblemas procedurais, barra de topo, rodapé, faixa de energia e fade. As duas telas consomem o kit e mantêm rotas, persistência e atalhos atuais.

**Tech Stack:** Godot 4.7, C# / .NET 8, NUnit, scripts de smoke headless (`tests/`).

**Spec:** `docs/superpowers/specs/2026-12-10-dbz-menu-screens-design.md`

## Global Constraints

- Godot 4.7 + C#; UI montada em código; nada de cena nova além das existentes.
- Sem orbe e sem conteúdo específico do Genki Dama nas telas novas.
- Sem assets novos: usar `background.jpg`, `Bangers-Regular.ttf`, `Rajdhani-SemiBold/Bold.ttf` e desenho procedural.
- Paleta: dourado `ffb020`, dourado suave `ffd36a`, laranja `ff7a1a`, ciano `54d9ff`, texto `eaf6ff`, apagado `93aac1`, perigo `ff5a3c`.
- Textos de interface em português, no tom do menu atual.
- Teclado primeiro (setas + Enter), hover move o foco, `Esc`/`Q` como hoje.
- `GameSettings.LastGameId` e `GameSettings.DuelMode` só são gravados depois de `ChangeSceneToFile` retornar `Ok`.
- `ReduceMotion` ou `CalmMode` desligam as animações novas sem esconder conteúdo.
- Nada de mudanças em câmera, pose, protocolo, `GameCatalogEntry` ou `GameSettings` além de ler/gravar campos existentes.
- Verificação padrão: `dotnet build "DBZ Project.sln" -v q --nologo`, `dotnet test "DBZ Project.sln" --nologo`, `tests/shell_smoke_test.sh`, `tests/duel_menu_smoke_test.sh`.
- O menu do Genki Dama deve continuar visualmente idêntico; `MenuBackdrop` só ganha parâmetros com os padrões atuais.

## Review Focus

1. **Catálogo vazio, sem jogos habilitados ou com cena faltando:** o seletor mostra o estado vazio, esconde o dossiê e continua navegável sem exceção. Teste em Task 1 (`Build_*`) e estado vazio em Task 5.
2. **Jogo novo com id fora do mapa de dossiê:** card e dossiê usam fallback genérico (`System`, ciano, chips vazios) sem quebrar. Teste em Task 1.
3. **`DuelMode` salvo inválido (`""`, `"training"`, `"lixo"`):** o Duelo foca `cpu` e nunca abre a cena errada. Teste em Task 2.
4. **Falha de `ChangeSceneToFile`:** a tela permanece, o fade é desfeito, o erro é logado e `LastGameId`/`DuelMode` não são regravados. Verificação manual em Tasks 5 e 6.
5. **`ReduceMotion`/`CalmMode` ligados ou foco trocado rapidamente:** nenhuma animação nova roda, todo texto/estado continua visível e o dossiê/ficha não fica em estado intermediário (matar o tween anterior). Verificação manual em Tasks 5–7.

## File Structure

**Criar**

- `scripts/shared/ui/menu/MenuEmblemKind.cs` — enum de emblemas (sem dependência de Godot).
- `scripts/shared/ui/menu/GameSelectPreview.cs` — dados de dossiê por jogo + fallback.
- `scripts/shared/ui/menu/GameSelectModel.cs` — filtro do catálogo e junção `entry` + preview.
- `scripts/shared/ui/menu/MenuTheme.cs` — paleta e fontes cacheadas.
- `scripts/shared/ui/menu/Emblem.cs` — emblemas procedurais.
- `scripts/shared/ui/menu/MenuCard.cs` — botão rico com índice, emblema, foco animado.
- `scripts/shared/ui/menu/MenuTopBar.cs` — barra de scouter (chip esquerdo + leitura direita).
- `scripts/shared/ui/menu/MenuHintBar.cs` — dicas de teclado, esferas e copyright.
- `scripts/shared/ui/menu/MenuFade.cs` — fade de transição.
- `scripts/shared/ui/menu/EnergyBand.cs` — faixa de energia Kamehameha.
- `scripts/games/duel/DuelMenuModes.cs` — modos do Duelo (rota, persistência, textos).
- `GenkiDama.Tests/GameSelectPreviewTests.cs`
- `GenkiDama.Tests/DuelMenuModesTests.cs`
- `tests/duel_menu_smoke_test.sh`

**Modificar**

- `scripts/shared/ui/menu/MenuBackdrop.cs` — parâmetros de brilho com padrões atuais.
- `scripts/shared/ui/GameSelect.cs` — reescrever com o kit + dossiê.
- `scripts/games/duel/DuelMenu.cs` — reescrever com o kit + ficha.
- `README.md` — seções do seletor e do menu do Duelo, novo smoke.

---

### Task 1: Modelos puros do seletor

**Files:**
- Create: `scripts/shared/ui/menu/MenuEmblemKind.cs`
- Create: `scripts/shared/ui/menu/GameSelectPreview.cs`
- Create: `scripts/shared/ui/menu/GameSelectModel.cs`
- Test: `GenkiDama.Tests/GameSelectPreviewTests.cs`

**Interfaces:**
- Consumes: `GameCatalogEntry` (`Id`, `Title`, `Description`, `ScenePath`, `Enabled`, `PoseConfigPath`).
- Produces:
  - `public enum MenuEmblemKind { GenkiDama, Kamehameha, Versus, Duo, Training, Tournament, Back, System }`
  - `public sealed record GameSelectPreviewData(string Kicker, MenuEmblemKind Emblem, string AccentHex, string[] Chips);`
  - `public static GameSelectPreviewData GameSelectPreview.For(GameCatalogEntry entry);`
  - `public sealed record GameSelectGame(GameCatalogEntry Entry, GameSelectPreviewData Preview);`
  - `public static IReadOnlyList<GameSelectGame> GameSelectModel.Build(IEnumerable<GameCatalogEntry> entries, Func<string, bool> sceneExists);`

- [ ] **Step 1: Write the failing tests**

```csharp
using NUnit.Framework;
using System.Collections.Generic;
using System.Linq;

namespace GenkiDama.Tests;

[TestFixture]
public class GameSelectPreviewTests
{
    private static GameCatalogEntry Entry(
        string id,
        bool enabled = true,
        string scene = "res://a.tscn"
    ) => new(id, id.ToUpperInvariant(), "desc", scene, enabled, "res://config/pose/test.json");

    [Test]
    public void For_known_games_returns_dossier_data()
    {
        var genki = GameSelectPreview.For(Entry("genki-dama"));
        var duel = GameSelectPreview.For(Entry("duel"));

        Assert.That(genki.Kicker, Is.EqualTo("MISSÃO DE SOBREVIVÊNCIA"));
        Assert.That(genki.Emblem, Is.EqualTo(MenuEmblemKind.GenkiDama));
        Assert.That(genki.AccentHex, Is.EqualTo("ffb020"));
        Assert.That(genki.Chips, Is.EqualTo(new[] { "COOP", "CÂMERA/TECLADO", "7 ESFERAS" }));

        Assert.That(duel.Kicker, Is.EqualTo("DUELO 1 × 1"));
        Assert.That(duel.Emblem, Is.EqualTo(MenuEmblemKind.Kamehameha));
        Assert.That(duel.AccentHex, Is.EqualTo("ff7a1a"));
        Assert.That(duel.Chips, Is.EqualTo(new[] { "GESTO", "CPU OU 2P", "TORNEIO" }));
    }

    [Test]
    public void For_unknown_or_null_game_falls_back_without_throwing()
    {
        foreach (GameCatalogEntry? entry in new[] { Entry("novo-jogo"), null })
        {
            var preview = GameSelectPreview.For(entry!);

            Assert.That(preview.Kicker, Is.EqualTo("JOGO"));
            Assert.That(preview.Emblem, Is.EqualTo(MenuEmblemKind.System));
            Assert.That(preview.AccentHex, Is.EqualTo("54d9ff"));
            Assert.That(preview.Chips, Is.Empty);
        }
    }

    [Test]
    public void Build_filters_invalid_entries_and_keeps_order()
    {
        var entries = new[]
        {
            Entry("a"),
            Entry("a"),                      // duplicado
            Entry("off", enabled: false),
            Entry("missing", scene: "res://missing.tscn"),
            Entry(""),                       // id vazio
            Entry("b"),
        };

        var games = GameSelectModel.Build(entries, scene => scene != "res://missing.tscn");

        Assert.That(games.Select(game => game.Entry.Id), Is.EqualTo(new[] { "a", "b" }));
        Assert.That(games[0].Preview.Kicker, Is.EqualTo("JOGO"));
    }

    [Test]
    public void Build_with_no_visible_games_returns_empty()
    {
        var games = GameSelectModel.Build(
            new[] { Entry("off", enabled: false), Entry("missing", scene: "res://missing.tscn") },
            _ => false
        );

        Assert.That(games, Is.Empty);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test GenkiDama.Tests/GenkiDama.Tests.csproj --filter FullyQualifiedName~GameSelectPreviewTests -v q --nologo`

Expected: FAIL na compilação com `CS0246` para `GameSelectPreview`/`GameSelectModel`/`MenuEmblemKind`.

- [ ] **Step 3: Implement the models**

`MenuEmblemKind.cs`: só o enum público acima, sem `using Godot`.

`GameSelectPreview.cs`: `For` devolve os valores da tabela do spec; compara `entry?.Id` com os ids `genki-dama` e `duel`; qualquer outro caso (inclusive `null`) devolve `new("JOGO", MenuEmblemKind.System, "54d9ff", System.Array.Empty<string>())`.

`GameSelectModel.cs`: `Build` percorre a lista na ordem, ignora `null`, ids vazios/brancos, entradas desabilitadas, cenas que não existem (`sceneExists == null || !sceneExists(entry.ScenePath)`) e ids repetidos (primeiro vence, `StringComparer.Ordinal`); para cada aceita, cria `new GameSelectGame(entry, GameSelectPreview.For(entry))`. Sem `using Godot`.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test GenkiDama.Tests/GenkiDama.Tests.csproj --filter FullyQualifiedName~GameSelectPreviewTests -v q --nologo`

Expected: PASS (4 testes).

- [ ] **Step 5: Commit**

```bash
git add scripts/shared/ui/menu/MenuEmblemKind.cs scripts/shared/ui/menu/GameSelectPreview.cs scripts/shared/ui/menu/GameSelectModel.cs GenkiDama.Tests/GameSelectPreviewTests.cs
git commit -m "feat: add game select dossier models"
```

---

### Task 2: Modelo puro dos modos do Duelo

**Files:**
- Create: `scripts/games/duel/DuelMenuModes.cs`
- Test: `GenkiDama.Tests/DuelMenuModesTests.cs`

**Interfaces:**
- Consumes: `MenuEmblemKind` (Task 1).
- Produces:
  - `public sealed record DuelMenuMode(string Id, string Index, string Title, string Subtitle, string Description, string[] Tags, MenuEmblemKind Emblem, string AccentHex, string ScenePath, bool Playable, bool PersistsMode);`
  - `public static class DuelMenuModes` com `All`, `Find(string id)`, `Resolve(string savedMode)` e constantes `DuelScene`, `TrainingScene`, `TournamentScene`, `ShellScene`.

- [ ] **Step 1: Write the failing tests**

```csharp
using NUnit.Framework;
using System.Linq;

namespace GenkiDama.Tests;

[TestFixture]
public class DuelMenuModesTests
{
    [Test]
    public void Resolve_returns_saved_playable_mode_or_cpu()
    {
        Assert.That(DuelMenuModes.Resolve("2p").Id, Is.EqualTo("2p"));
        Assert.That(DuelMenuModes.Resolve("cpu").Id, Is.EqualTo("cpu"));

        foreach (string saved in new[] { "", null!, "training", "tournament", "back", "lixo" })
            Assert.That(DuelMenuModes.Resolve(saved).Id, Is.EqualTo("cpu"));
    }

    [Test]
    public void Only_cpu_and_2p_are_playable_and_persist_mode()
    {
        var playable = DuelMenuModes.All.Where(mode => mode.Playable).Select(mode => mode.Id).ToArray();
        var persisting = DuelMenuModes.All.Where(mode => mode.PersistsMode).Select(mode => mode.Id).ToArray();

        Assert.That(playable, Is.EqualTo(new[] { "cpu", "2p" }));
        Assert.That(persisting, Is.EqualTo(new[] { "cpu", "2p" }));
        Assert.That(DuelMenuModes.Find("back")!.Playable, Is.False);
    }

    [Test]
    public void Routes_point_to_expected_scenes()
    {
        Assert.That(DuelMenuModes.Find("cpu")!.ScenePath, Is.EqualTo(DuelMenuModes.DuelScene));
        Assert.That(DuelMenuModes.Find("2p")!.ScenePath, Is.EqualTo(DuelMenuModes.DuelScene));
        Assert.That(DuelMenuModes.Find("training")!.ScenePath, Is.EqualTo(DuelMenuModes.TrainingScene));
        Assert.That(DuelMenuModes.Find("tournament")!.ScenePath, Is.EqualTo(DuelMenuModes.TournamentScene));
        Assert.That(DuelMenuModes.Find("back")!.ScenePath, Is.EqualTo(DuelMenuModes.ShellScene));

        Assert.That(DuelMenuModes.DuelScene, Is.EqualTo("res://scenes/games/duel/Duel.tscn"));
        Assert.That(DuelMenuModes.TrainingScene, Is.EqualTo("res://scenes/games/duel/GestureTraining.tscn"));
        Assert.That(DuelMenuModes.TournamentScene, Is.EqualTo("res://scenes/games/duel/TournamentBracket.tscn"));
        Assert.That(DuelMenuModes.ShellScene, Is.EqualTo("res://scenes/shell/GameSelect.tscn"));
    }

    [Test]
    public void All_has_five_unique_modes_and_find_rejects_unknown()
    {
        Assert.That(DuelMenuModes.All.Select(mode => mode.Id).Distinct().Count(), Is.EqualTo(5));
        Assert.That(DuelMenuModes.Find("lixo"), Is.Null);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test GenkiDama.Tests/GenkiDama.Tests.csproj --filter FullyQualifiedName~DuelMenuModesTests -v q --nologo`

Expected: FAIL com `CS0246` para `DuelMenuModes`.

- [ ] **Step 3: Implement `DuelMenuModes`**

Valores fixos (id, índice, título, subtítulo, emblema, acento, rota, playable/persists):

| Id | Idx | Título | Subtítulo | Emblema | Acento | Rota | Playable/Persists |
|---|---|---|---|---|---|---|---|
| `cpu` | 01 | `HUMANO × CPU` | `Você carrega e dispara; Kid Buu responde` | Versus | `ffb020` | `DuelScene` | true/true |
| `2p` | 02 | `2 JOGADORES` | `Um de cada lado do enquadramento` | Duo | `54d9ff` | `DuelScene` | true/true |
| `training` | 03 | `TREINO DE GESTO` | `Aprenda a carregar e disparar` | Training | `54d9ff` | `TrainingScene` | false/false |
| `tournament` | 04 | `TORNEIO LOCAL` | `Chave de 4 ou 8 jogadores` | Tournament | `ffd36a` | `TournamentScene` | false/false |
| `back` | 05 | `VOLTAR AOS JOGOS` | `Escolher outro jogo do projeto` | Back | `93aac1` | `ShellScene` | false/false |

`Description` e `Tags` (usados na ficha): `cpu` — "Enfrente o Kid Buu sozinho. Carregue o Kamehameha e dispare no momento certo." / `["1 JOGADOR", "CPU"]`; `2p` — "Dois jogadores no mesmo enquadramento disputam a carga frente a frente." / `["LOCAL", "2 JOGADORES"]`; `training` — "Repita o gesto de carga e disparo sem perder partida; ideal para estrear no totem." / `["SEM PRESSÃO", "APRENDIZADO"]`; `tournament` — "Chave local de 4 ou 8 jogadores, com confrontos eliminatórios até a final." / `["4–8 JOGADORES", "CHAVE"]`; `back` — "Volte ao terminal de missões e escolha outro jogo do DBZ Project." / `Array.Empty<string>()`.

`Find` usa `StringComparer.Ordinal` e devolve `null` para desconhecido. `Resolve` devolve `Find(savedMode)` quando `Playable`, senão o modo `cpu`.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test GenkiDama.Tests/GenkiDama.Tests.csproj --filter FullyQualifiedName~DuelMenuModesTests -v q --nologo`

Expected: PASS (4 testes).

- [ ] **Step 5: Commit**

```bash
git add scripts/games/duel/DuelMenuModes.cs GenkiDama.Tests/DuelMenuModesTests.cs
git commit -m "feat: add duel menu mode model"
```

---

### Task 3: Kit visual — tema, emblema e card

**Files:**
- Create: `scripts/shared/ui/menu/MenuTheme.cs`
- Create: `scripts/shared/ui/menu/Emblem.cs`
- Create: `scripts/shared/ui/menu/MenuCard.cs`

**Interfaces:**
- Consumes: `MenuEmblemKind` (Task 1).
- Produces:
  - `public static class MenuTheme` com `Gold`, `GoldSoft`, `Orange`, `Cyan`, `Text`, `Muted`, `Danger` (Color) e `Title`, `Body`, `BodyBold` (`Font`, carregados sob demanda de `res://assets/fonts/...`).
  - `public partial class Emblem : Control` com campos `Kind` (`MenuEmblemKind`), `Accent` (`Color`), `ReduceMotion` (`bool`).
  - `public partial class MenuCard : Button` com campos `Index`, `Title`, `Subtitle` (string), `Accent` (`Color`), `EmblemKind` (`MenuEmblemKind`), `ReduceMotion` (`bool`).

- [ ] **Step 1: Implement `MenuTheme`**

Cores exatamente como no spec. Fontes em propriedades lazy com cache (`_title ??= GD.Load<FontFile>(...)`), evitando `GD.Load` repetido. Sem lógica de layout.

- [ ] **Step 2: Implement `Emblem`**

`_Ready`: `MouseFilter = Ignore`, `Resized += QueueRedraw`, `SetProcess(true)`. `_Process` acumula `_time` e `QueueRedraw` (com `ReduceMotion`, desenha sem animar/ainda desenha). `_Draw` centraliza em `Size * 0.5f`, raio `min(Size.X, Size.Y) * 0.42f` e desenha por `Kind`:

- `GenkiDama`: círculos concêntricos (núcleo claro → borda azul), 2 elipses de anel, 6 faíscas curtas.
- `Kamehameha`: chevron largo apontando para a direita (3 camadas: halo do acento, preenchimento ciano, núcleo branco) + 3 linhas de velocidade.
- `Versus`: dois chevrons opostos (esquerda/direita) e um clarão circular no encontro.
- `Duo`: dois círculos ligados por uma linha de energia.
- `Training`: 3 anéis concêntricos + retículo (4 traços).
- `Tournament`: chave de 8 nós em três colunas ligados por linhas (linhas + pontos).
- `Back`: chevron para a esquerda em 3 traços.
- `System`: retículo de scouter com arcos e 3 pontos.

Pulso lento (`0.5 + 0.5*sin(_time*1.4)`) só no brilho externo, anulado com `ReduceMotion`. Todos os desenhos usam `Accent` e variações de alfa; sem texturas.

- [ ] **Step 3: Implement `MenuCard`**

`_Ready`: `Text = ""`, `FocusMode = All`, `MouseDefaultCursorShape = PointingHand`, `CustomMinimumSize = new Vector2(0, 84)`, `SizeFlagsHorizontal = ExpandFill`; constrói os filhos:

- `ColorRect` de borda esquerda (3 px) com `Accent` a 0,62.
- `HBoxContainer` com margens (20/18/8/8): `Label` índice (Bangers 26, `Accent`), `Emblem` 48×48 (mesmo `Accent`/`Kind`/`ReduceMotion`), `VBoxContainer` (título Rajdhani Bold 22 `Text`; subtítulo Rajdhani SemiBold 12 `Muted` com `TextOverrunBehavior.TrimEllipsis`), `Label` seta "›" Bangers 32 com alpha 0,45.
- Styleboxes `normal/hover/pressed/focus`: fundo `(0.018,0.034,0.062,0.78)`, borda esquerda `Accent` e bordas finas brancas 0,08; `hover`/`focus` com fundo `(0.10,0.055,0.020,0.94)`, borda de acento mais forte e sombra de 8–12 px. Todos os filhos com `MouseFilter = Ignore`.
- `FocusEntered` → tween de 0,15 s: seta vai para alpha 1 e desloca +2 px; guarda o tween e mata o anterior. `FocusExited` → volta ao repouso. `MouseEntered` → `GrabFocus()`.
- `FocusEntered`/`FocusExited` não alteram `Accent` (o card mantém sua cor).

- [ ] **Step 4: Build**

Run: `dotnet build "DBZ Project.sln" -v q --nologo`

Expected: build OK, sem warnings novos.

- [ ] **Step 5: Commit**

```bash
git add scripts/shared/ui/menu/MenuTheme.cs scripts/shared/ui/menu/Emblem.cs scripts/shared/ui/menu/MenuCard.cs
git commit -m "feat: add DBZ menu visual kit (theme, emblem, card)"
```

---

### Task 4: Kit visual — chrome e faixa de energia

**Files:**
- Create: `scripts/shared/ui/menu/MenuTopBar.cs`
- Create: `scripts/shared/ui/menu/MenuHintBar.cs`
- Create: `scripts/shared/ui/menu/MenuFade.cs`
- Create: `scripts/shared/ui/menu/EnergyBand.cs`
- Modify: `scripts/shared/ui/menu/MenuBackdrop.cs`

**Interfaces:**
- Consumes: `MenuTheme`, `DragonBallRow`.
- Produces:
  - `MenuTopBar` com `LeftText`, `RightLabel`, `RightValue` (string), `Accent` (Color), `ReduceMotion` (bool).
  - `MenuHintBar` com `Hints` (`(string Key, string Action)[]`), `Copyright` (string), `ShowDragonBalls` (bool), `BallsWidth` (float).
  - `MenuFade` (extends `ColorRect`) com `FadeOut(Action done)` e `FadeIn()`.
  - `EnergyBand` com `Accent`, `Secondary` (Color) e `ReduceMotion` (bool).
  - `MenuBackdrop` ganha `ShowGlow` (bool, padrão `true`), `GlowCenter` (`Vector2`, padrão `(0.775f, 0.48f)`), `GlowTint` (`Color`, padrão `ffb020`) e `GlowStrength` (float, padrão `1f`).

- [ ] **Step 1: Implement `MenuTopBar`**

Control full-width de 44 px no topo, decorativo (`MouseFilter = Ignore`). Chip esquerdo em `(96, 38)` com `PanelContainer` (fundo escuro, borda 1 px do acento): `●` (10 px, acento, pulso em `_Process` anulado por `ReduceMotion`) + `LeftText` (Rajdhani Bold 12). Direita ancorada à direita com offsets `-470..-96`: `RightLabel` (12, `Muted`) + `RightValue` (Bangers 30, `Accent`). Use `MenuTheme`.

- [ ] **Step 2: Implement `MenuHintBar`**

Control full-rect decorativo (`MouseFilter = Ignore`). Ancora no rodapé esquerdo (`96..780`, `-118..-20`): se `ShowDragonBalls`, adiciona `DragonBallRow` com largura `BallsWidth`, altura 36, e chama `SetProgress(1f)`; abaixo, `HBoxContainer` com um "keycap" por `Hints[i]` (PanelContainer escuro, borda dourada 0,45; tecla Rajdhani Bold 11 `GoldSoft`; ação Rajdhani 11 `Muted`). `Copyright` vai ancorado no canto inferior direito (`-560..-96`, `-44..-20`), 10 px, `Muted` a 0,7, alinhado à direita.

- [ ] **Step 3: Implement `MenuFade`**

`_Ready`: âncoras full-rect, `Color = transparente`, `MouseFilter = Ignore`. `FadeOut(Action done)`: `MouseFilter = Stop`; tween de `color:a` até 1 em 0,3 s (Cubic/In) e `TweenCallback(Callable.From(done))`. `FadeIn()`: tween até 0 em 0,25 s e, no fim, `MouseFilter = Ignore`.

- [ ] **Step 4: Implement `EnergyBand`**

Control decorativo (`MouseFilter = Ignore`, `Resized += QueueRedraw`, `_Process` só anima quando `!ReduceMotion`). `_Draw`: 4 fitas horizontais atravessando a largura, cada uma uma `DrawPolyline` com 32 segmentos e deslocamento vertical senoidal; camadas de halo (`Accent` alpha 0,05–0,10) e núcleo branco-azulado (alpha 0,25–0,45). Inclinar o conjunto em ~-8° com `DrawSetTransform` e restaurar. Sem alocações por frame além dos arrays de pontos.

- [ ] **Step 5: Parameterize `MenuBackdrop`**

Adicionar os campos com os padrões atuais e usá-los em `DrawBackdropGlow`: centro = `new Vector2(size.X * GlowCenter.X, size.Y * GlowCenter.Y)`; multiplicar todos os alfas por `GlowStrength`; usar `GlowTint` nos círculos que hoje são dourados (manter o azul base como está). Com os padrões, o desenho deve ser idêntico ao atual. `if (!ShowGlow) return;`.

- [ ] **Step 6: Build + smoke do seletor atual**

Run:

```bash
dotnet build "DBZ Project.sln" -v q --nologo
./tests/shell_smoke_test.sh
```

Expected: build OK; "Shell smoke OK" (o `GameSelect.cs` ainda é o antigo e usa `MenuBackdrop`).

- [ ] **Step 7: Commit**

```bash
git add scripts/shared/ui/menu/MenuTopBar.cs scripts/shared/ui/menu/MenuHintBar.cs scripts/shared/ui/menu/MenuFade.cs scripts/shared/ui/menu/EnergyBand.cs scripts/shared/ui/menu/MenuBackdrop.cs
git commit -m "feat: add menu chrome, energy band and fade"
```

---

### Task 5: Seletor de jogos (terminal de missões)

**Files:**
- Modify: `scripts/shared/ui/GameSelect.cs` (reescrever corpo, mantendo a cena)
- Test: `tests/shell_smoke_test.sh` (já existente; não alterar a menos que o log mude)

**Interfaces:**
- Consumes: `GameSelectModel.Build`, `GameSelectGame`, `GameSelectPreviewData`, `MenuTheme`, `MenuCard`, `Emblem`, `MenuTopBar`, `MenuHintBar`, `MenuFade`, `MenuBackdrop.Glow*`, `HudPanel`, `BackgroundMusic`, `GameSettings`, `GameCatalog`.
- Produces: nenhuma API nova; a cena segue `res://scenes/shell/GameSelect.tscn`.

- [ ] **Step 1: Reescrever `_Ready` e o cabeçalho**

Manter `GameSettings.EnsureLoaded()`, `GameCatalog.Validate()` com `GD.PushError`, o log de `BuildPoseArgs` para `_initial` e o log final `GD.Print($"GameSelect: {count} jogo(s) disponível(is).")` (o smoke depende dele). Substituir os `GD.Load<FontFile>` por `MenuTheme`.

Calcular `_games = GameSelectModel.Build(GameCatalog.All, FileAccess.FileExists)` e `_initial = GameCatalog.ResolveLast(GameSettings.LastGameId)`. Construir:

- fundo `ColorRect` + `TextureRect` `background.jpg` (KeepAspectCovered) + tint azul escuro 0,42 + `MenuBackdrop` com `GlowCenter = (0.74f, 0.5f)` e `GlowTint = MenuTheme.Gold`.
- `MenuTopBar { LeftText = "BIBLIOTECA // DBZ PROJECT", RightLabel = "JOGOS DISPONÍVEIS", RightValue = count.ToString("00"), Accent = MenuTheme.Gold }`.
- coluna esquerda ancorada em `96..760`, centralizada verticalmente: kicker "DBZ PROJECT // TERMINAL DE MISSÕES" (12, ciano), título "ESCOLHA SUA BATALHA" (Bangers 64, dourado, outline 10), régua dourada e painel `HudPanel` com `ScrollContainer` + `VBoxContainer` de cards.
- dossiê à direita ancorado em `-830..-96`, `-330..330`: `HudPanel _dossier` (Cut 22) com `MarginContainer` 32/28 contendo um `Control _previewBody`; dentro dele, um `VBoxContainer _previewColumn` ancorado full-rect (é o `_previewColumn` que o tween move).
- `MenuHintBar { Hints = [("↑↓","NAVEGAR"), ("ENTER","INICIAR"), ("Q","SAIR")], ShowDragonBalls = true, BallsWidth = 374, Copyright = "FAN PROJECT // GODOT 4.7 + C# // SEM FINS COMERCIAIS" }`.
- `MenuFade` e `BackgroundMusic { StreamPath = "res://assets/audio/music/dbz_soundtrack.mp3", TargetVolumeDb = -15f, FadeInSeconds = 2.5f, Loop = true }`.

- [ ] **Step 2: Montar dossiê e cards**

Dossiê (dentro de `_previewColumn`): kicker (12, acento), `Emblem` 120×120, título (Bangers 44), descrição (Rajdhani 16, `AutowrapMode.WordSmart`), linha de chips (cada chip é `PanelContainer` com borda do acento e label Rajdhani Bold 11), espaçador e a dica "ENTER // ABRIR MISSÃO" (Rajdhani Bold 12, acento).

Para cada `GameSelectGame`: cria `MenuCard { Index = (i+1).ToString("00"), Title = entry.Title, Subtitle = entry.Description, Accent = new Color(preview.AccentHex), EmblemKind = preview.Emblem, ReduceMotion = GameSettings.ReduceMotion || GameSettings.CalmMode }`; `FocusEntered += () => ShowPreview(game)`; `Pressed += () => Open(game.Entry)`. Guardar em `Dictionary<string, MenuCard> _cards`.

Se `_games.Count == 0`: esconde `_dossier`, mostra no painel esquerdo a mensagem "NENHUM JOGO DISPONÍVEL // VERIFIQUE O CATÁLOGO" (Rajdhani Bold 18, `Danger`) e não foca nada.

- [ ] **Step 3: Implementar `ShowPreview` e foco inicial**

`ShowPreview(GameSelectGame game)`: se `_previewTween` existir e for válido, `Kill()`. Aplica no `_dossier`: `Accent = accent` e chama `_dossier.QueueRedraw()` (`HudPanel` só redesenha em `Resized`), kicker, título, descrição, emblema (`Kind`/`Accent` + `QueueRedraw()` no `Emblem`) e reconstrói os chips. Sem animação quando `GameSettings.ReduceMotion || GameSettings.CalmMode`; senão, `_previewColumn.Modulate = (1,1,1,0.25f)`, `_previewColumn.Position = new Vector2(-10, 0)`, tween de 0,15 s para alpha 1 e posição `(0,0)` (Cubic/Out). `_previewTween = tween`.

`CallDeferred(FocusInitial)`: procura em `_games` o jogo cujo `Entry.Id` é `_initial?.Id`; se não achar, usa `_games[0]`. Se houver jogo, foca o card correspondente em `_cards`, chama `ShowPreview` explicitamente (não depender do sinal) e, se o card não estiver visível, rola o `ScrollContainer` até ele (`EnsureControlVisible`).

- [ ] **Step 4: Implementar `Open` com save-on-success**

```csharp
private void Open(GameCatalogEntry entry)
{
    if (_transitioning || entry == null)
        return;

    _transitioning = true;
    _fade.FadeOut(() =>
    {
        Error error = GetTree().ChangeSceneToFile(entry.ScenePath);

        if (error == Error.Ok)
        {
            GameSettings.LastGameId = entry.Id;
            GameSettings.Save();
            return;
        }

        GD.PushError($"GameSelect: falha ao abrir '{entry.Id}': {error}");
        _transitioning = false;
        _fade.FadeIn();
    });
}
```

`_UnhandledInput` mantém `Q` → `GetTree().Quit()`. `Esc` é ignorado na raiz.

- [ ] **Step 5: Build + smoke + verificação manual**

Run:

```bash
dotnet build "DBZ Project.sln" -v q --nologo
./tests/shell_smoke_test.sh
```

Expected: build OK; "Shell smoke OK"; log contém `GameSelect: N jogo(s) disponível(is).` e `--config`.

Manual (com display, `F5`): setas trocam o card e o dossiê acompanha sem piscar; Enter abre o jogo; mouse sobre o card foca; `Q` sai; catálogo vazio (remover temporariamente `Enabled`) mostra o estado vazio sem erro e depois reverter. Confirmar que `LastGameId` só muda após abrir com sucesso. Com `ReduceMotion` ligado, a troca de dossiê é instantânea e todo o texto aparece.

- [ ] **Step 6: Commit**

```bash
git add scripts/shared/ui/GameSelect.cs
git commit -m "feat: rebuild game selector as mission terminal"
```

---

### Task 6: Menu do Duelo (briefing de combate)

**Files:**
- Modify: `scripts/games/duel/DuelMenu.cs` (reescrever corpo, mantendo a cena)
- Create: `tests/duel_menu_smoke_test.sh`

**Interfaces:**
- Consumes: `DuelMenuModes`, `DuelMenuMode`, kit visual, `DuelStats`, `DuelLaunch`, `IdleTimer`, `GameSettings`, `MenuFade`, `BackgroundMusic`.
- Produces: log `DuelMenu: 5 modos carregados.` (usado pelo novo smoke); rotas e `DuelMode` inalterados.

- [ ] **Step 1: Escrever o smoke test do menu**

`tests/duel_menu_smoke_test.sh` (executável, mesmo padrão de `shell_smoke_test.sh`):

```bash
#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64}"
LOG="${TMPDIR:-/tmp}/genki-dama-duel-menu-smoke.log"

echo "== Build =="
dotnet build "$PROJECT_ROOT/DBZ Project.sln" -v q --nologo

echo "== Menu do Duelo headless =="
"$GODOT_BIN" \
  --headless \
  --path "$PROJECT_ROOT" \
  scenes/games/duel/DuelMenu.tscn \
  --quit-after 300 \
  2>&1 | tee "$LOG"

grep -q "DuelMenu: 5 modos carregados" "$LOG"

if grep -qE "^(ERROR|SCRIPT ERROR)" "$LOG"; then
  echo "Duel menu smoke falhou: erros de script no log." >&2
  exit 1
fi

echo "Duel menu smoke OK: ficha e modos montados sem erros."
```

Rodar `chmod +x tests/duel_menu_smoke_test.sh`.

- [ ] **Step 2: Reescrever `_Ready`, música e fundo**

Manter `GameSettings.EnsureLoaded()`, `DuelStats.EnsureLoaded()`, `_idle = new(20.0)`, `_Process` do attract, `_Input`/`_Notification` de reset e `Esc` no `_UnhandledInput` (agora com fade e guarda `_transitioning`). Remover os `GD.Load<FontFile>` (usar `MenuTheme`) e os `BuildButton` antigos.

Adicionar: fundo `background.jpg` + tint quente `(0.05,0.03,0.015,0.38)` + `MenuBackdrop { GlowCenter = (0.72f, 0.44f), GlowTint = MenuTheme.Orange, GlowStrength = 0.85f }` + `EnergyBand { Accent = MenuTheme.Cyan, Secondary = MenuTheme.Gold, ReduceMotion = ... }` ancorada no terço central; `MenuFade`; `BackgroundMusic` (-15 dB, fade 2,5 s).

- [ ] **Step 3: Montar coluna de modos e ficha**

Coluna esquerda `96..760`, centralizada: kicker "DBZ PROJECT // DUELO KAMEHAMEHA" (12, ciano), título "ESCOLHA O DESAFIO" (Bangers 64, dourado), e um `MenuCard` por `DuelMenuModes.All` (índice/título/subtítulo/acento/emblema do modo). `FocusEntered += () => ShowMode(mode)`, `Pressed += () => Activate(mode)`. Guardar `Dictionary<string, MenuCard> _cards`.

Ficha à direita `-830..-96`, `-330..330`: `HudPanel _dossier` cujo `Accent` segue o modo focado; `MarginContainer` 32/28 contendo um `Control _modeBody`; dentro dele, um `VBoxContainer _modeColumn` ancorado full-rect (é o `_modeColumn` que o tween move). Conteúdo: cabeçalho "GOKU × KID BUU" (Bangers 38) com `Emblem` Versus 64 à esquerda, divisor, kicker "MODO EM FOCO", título do modo (Bangers 34), descrição (Rajdhani 15, `WordSmart`), linha de tags (chips), espaçador e a linha de recordes `TORNEIOS {n} // LUTAS {n} // MELHOR CARGA {n}%` (com `—` quando zero), em Rajdhani Bold 12 `Muted`.

`MenuTopBar { LeftText = "ARENA // DUELO KAMEHAMEHA", RightLabel = "MELHOR CARGA", RightValue = BestChargeText(), Accent = MenuTheme.Orange }`. `MenuHintBar { Hints = [("↑↓","NAVEGAR"), ("ENTER","CONFIRMAR"), ("ESC","VOLTAR")], ShowDragonBalls = true }`.

`GD.Print($"DuelMenu: {DuelMenuModes.All.Count} modos carregados.")` no fim de `BuildInterface`.

- [ ] **Step 4: Foco inicial, `ShowMode` e `Activate`**

Foco inicial: `DuelMenuModes.Resolve(GameSettings.DuelMode)`; `CallDeferred` foca o card correspondente e chama `ShowMode` explicitamente. `ShowMode(mode)`: mata `_modeTween`, aplica `_dossier.Accent = new Color(mode.AccentHex)` e `_dossier.QueueRedraw()`, título, descrição, tags e emblema (`Kind`/`Accent` + `QueueRedraw()` no `Emblem`); sem tween com `ReduceMotion/CalmMode`, senão `_modeColumn.Modulate` 0,25→1 e `_modeColumn.Position` `(-10,0)`→`(0,0)` em 0,15 s.

`Activate(mode)`:

```csharp
private void Activate(DuelMenuMode mode)
{
    if (_transitioning || mode == null)
        return;

    _transitioning = true;
    _fade.FadeOut(() =>
    {
        Error error = GetTree().ChangeSceneToFile(mode.ScenePath);

        if (error == Error.Ok)
        {
            if (mode.PersistsMode)
            {
                GameSettings.DuelMode = mode.Id;
                GameSettings.Save();
            }
            return;
        }

        GD.PushError($"DuelMenu: falha ao abrir '{mode.Id}': {error}");
        _transitioning = false;
        _fade.FadeIn();
    });
}
```

`Esc` no `_UnhandledInput`: se `!_transitioning`, `_transitioning = true; _fade.FadeOut(() => GetTree().ChangeSceneToFile(DuelMenuModes.ShellScene));` (sem gravar nada). O attract do `_Process` continua chamando `DuelLaunch.StartAttract()` e `Duel.tscn` diretamente.

- [ ] **Step 5: Build + smoke + verificação manual**

Run:

```bash
dotnet build "DBZ Project.sln" -v q --nologo
./tests/duel_menu_smoke_test.sh
```

Expected: build OK; "Duel menu smoke OK"; log contém `DuelMenu: 5 modos carregados.` e nenhum `ERROR`/`SCRIPT ERROR`.

Manual (com display): abrir o menu pelo seletor; setas trocam foco e a ficha descreve o modo; Enter em `HUMANO × CPU` e `2 JOGADORES` abre o duelo e grava `DuelMode`; `TREINO` e `TORNEIO` abrem as cenas certas sem gravar; `VOLTAR` e `Esc` voltam ao seletor; deixar 20 s parado dispara a atração; hover foca os cards.

- [ ] **Step 6: Commit**

```bash
git add scripts/games/duel/DuelMenu.cs tests/duel_menu_smoke_test.sh
git commit -m "feat: rebuild duel menu as combat briefing"
```

---

### Task 7: Integração, documentação e verificação final

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Atualizar o README**

Na seção "Seletor de jogos": descrever o terminal de missões (topo, lista com scroll, dossiê por foco, emblemas, esferas) e o fallback para jogos novos. Criar/atualizar a seção do menu do Duelo: modos, ficha Goku × Kid Buu, recordes, atalhos e o attract. Na seção Testes, citar `tests/duel_menu_smoke_test.sh` junto do `shell_smoke_test.sh`. Não documentar detalhes internos de componentes.

- [ ] **Step 2: Rodar a verificação completa**

```bash
dotnet build "DBZ Project.sln" -v q --nologo
dotnet test "DBZ Project.sln" --nologo
./tests/shell_smoke_test.sh
./tests/duel_menu_smoke_test.sh
```

Expected: build OK; todos os testes verdes; ambos os smokes OK.

- [ ] **Step 3: Verificação manual final**

Com display, abrir o jogo em `F5` e percorrer: seletor → Genki Dama → voltar → Duelo → cada modo → voltar; `Esc` no Duelo; attract de 20 s; alternar `ReduceMotion` em Configurações e repetir a navegação do seletor; segurar a seta para trocar de card rápido e confirmar que o dossiê/ficha termina no modo focado. Confirmar que o menu do Genki Dama continua igual (orbe, painéis, esferas).

- [ ] **Step 4: Commit**

```bash
git add README.md
git commit -m "docs: describe new DBZ menu screens"
```

---

## Self-Review

- **Cobertura do spec:** kit (Tasks 3–4), seletor (Tasks 1, 5), Duelo (Tasks 2, 6), parâmetros da `MenuBackdrop` (Task 4), modelos testáveis e critérios de aceite (Tasks 1–2, 5–7), README/smoke (Tasks 6–7).
- **Tipos:** `MenuEmblemKind`/`GameSelectPreviewData`/`GameSelectGame` definidos na Task 1 e consumidos nas Tasks 3–5; `DuelMenuMode` na Task 2 e consumida na Task 6; `MenuTheme`, `MenuCard`, `Emblem`, `MenuTopBar`, `MenuHintBar`, `MenuFade`, `EnergyBand` produzem os campos que as telas usam.
- **Review Focus:** itens 1–3 têm teste nas Tasks 1–2; itens 4–5 têm verificação manual explícita nas Tasks 5–7.
- **Proporção:** o plano fixa nomes, assinaturas, valores e testes; os corpos ficam com quem implementa.
