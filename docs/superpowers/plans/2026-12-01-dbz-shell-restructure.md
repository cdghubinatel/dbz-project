# DBZ Project: Shell de Jogos e Reestruturação — Plano de Implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Transformar o repositório em uma plataforma com seletor de jogos, mover o Genki Dama para `games/genki-dama` e dar a cada jogo sua própria configuração do serviço de pose.

**Architecture:** Um catálogo puro (`GameCatalog`) descreve os jogos e resolve qual abrir. Uma cena `GameSelect` monta um card por jogo e troca de cena. As cenas e scripts existentes são movidos para `scenes/games/<slug>`, `scenes/shared/` e `scripts/games/<slug>`, `scripts/shared/`, sem alterar comportamento. Cada entrada do catálogo carrega o arquivo de configuração do serviço de pose do jogo.

**Tech Stack:** Godot 4.7.2 Mono, C# `net8.0`, NUnit, Python 3 (serviço de pose), Bash.

**Spec:** `docs/superpowers/specs/2026-12-01-dbz-project-duel-design.md`

## Global Constraints

- Responder e documentar em português; identificadores de código em inglês, como no restante do projeto.
- Godot em `/home/lucas/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64`.
- Build com **0 avisos e 0 erros**.
- Toda suíte verde: `dotnet test "DBZ Project.sln"`, `tests/pose_service_test.sh`, `tests/smoke_test.sh`, `tests/network_security_test.sh`.
- `RootNamespace` do C# permanece `GenkiDama` nesta fase.
- Nenhuma mudança de comportamento do Genki Dama além de navegação e configuração.
- High scores antigos podem ser descartados (`user://` muda com o nome).
- Movimentação de arquivos deve preservar os arquivos `.uid` ao lado dos `.cs`.

## Review Focus

- `last_game` inválido, desconhecido ou de jogo desabilitado → o shell abre no primeiro jogo habilitado, nunca em cena vazia.
- Catálogo com id duplicado → `Validate` reporta erro e um teste impede a duplicata.
- Entrada apontando para cena inexistente → `Validate` reporta; o card não é clicável.
- Configuração de pose do jogo ausente → o argumento `--config` só é incluído quando o arquivo existe; o serviço cai no padrão em vez de falhar.
- Entrada de catálogo com `ScenePath` vazio → `Validate` a trata como cena inexistente e o jogo não é iniciável.

---

## Estrutura de arquivos

```text
scenes/
  shell/GameSelect.tscn                     (novo)
  games/genki-dama/                         Main, MainCamera, MainReplay, MainMenu, GameUI
  shared/characters/                        Goku, KidBuu
  shared/effects/                           GenkiDama, ImpactBurst
  shared/world/                             World, KameHouse
scripts/
  games/genki_dama/                         Main, EnergyManager, EnergyGate, AdaptiveGate,
                                            BattlePhase, EnergyMockInput, RandomEvents,
                                            CameraDirector, MainMenu, GameUI
  shared/audio/                             BackgroundMusic, VoiceController, GokuVoiceController,
                                            BuuVoiceController, AudioBuses
  shared/characters/                        GokuController, KidBuuController
  shared/effects/                           GenkiDamaController, FlameAura, ImpactBurst,
                                            DonationParticles
  shared/game/                              GameSettings, HighScores, HighScoreCodec,
                                            PoseServiceManager, KioskMode, GameCatalog
  shared/input/                             InputActions, InputMode, RaisedPersonSource,
                                            PoseRaisedPersonSource, ReplayRaisedPersonSource
  shared/network/                           NetworkPoseServer e auxiliares
  shared/ui/hud/                            HudPanel, KiBar, PhasePips, DragonBallRow,
                                            EnergyVignette, QRCodeDisplay, QRCodeGenerator
  shared/ui/menu/                           MenuBackdrop, MenuOrb
  shared/ui/GameSelect.cs                   (novo)
  shared/world/                             KameHouseSetup
config/pose/genki_dama.json                 (novo)
```

---

### Task 1: Renomear a identidade do projeto

**Files:**
- Modify: `project.godot`
- Rename: `Genki Dama.csproj` → `DBZ Project.csproj`
- Rename: `Genki Dama.sln` → `DBZ Project.sln`
- Modify: `.github/workflows/build.yml`
- Modify: `README.md`

**Interfaces:**
- Consumes: nada.
- Produces: nome de exibição `DBZ Project`; assembly `DBZ Project`; comandos `dotnet build "DBZ Project.sln"` e `dotnet test "DBZ Project.sln"`.

- [ ] **Step 1: Renomear arquivos com git**

```bash
cd /home/lucas/Code/genki-dama
git mv "Genki Dama.csproj" "DBZ Project.csproj"
git mv "Genki Dama.sln" "DBZ Project.sln"
```

- [ ] **Step 2: Atualizar nome e assembly em `project.godot`**

```ini
config/name="DBZ Project"
run/main_scene="res://scenes/ui/menu/MainMenu.tscn"
dotnet/project/assembly_name="DBZ Project"
```

- [ ] **Step 3: Atualizar a solution**

No `DBZ Project.sln`, trocar a linha do projeto para:

```text
Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "DBZ Project", "DBZ Project.csproj", "{7504EAB1-954D-4916-B8F2-C561165C3798}"
```

Trocar as ocorrências restantes de `"Genki Dama"` por `"DBZ Project"` nos comandos, mas **não** tocar em `GenkiDama.Tests` (nome do projeto de testes permanece).

- [ ] **Step 4: Atualizar o CI**

Em `.github/workflows/build.yml`, trocar as referências de restore/teste e `PROJECT_NAME`:

```yaml
  PROJECT_NAME: "DBZ Project"
...
        run: dotnet restore "DBZ Project.sln"
...
        run: dotnet test "DBZ Project.sln" -c Release --no-restore --nologo -v q
```

Manter `EXPORT_NAME: "GenkiDama"` e os nomes de binário, para não quebrar releases existentes.

- [ ] **Step 5: Atualizar README**

Trocar o título para `# DBZ Project`, explicar que o Genki Dama é um dos jogos e atualizar todos os comandos `"Genki Dama.sln"` para `"DBZ Project.sln"`. Não reescrever as seções de conteúdo do Genki Dama nesta tarefa.

- [ ] **Step 6: Verificar build e testes**

```bash
cd /home/lucas/Code/genki-dama
dotnet build "DBZ Project.sln" -v q --nologo
dotnet test "DBZ Project.sln" --nologo
```

Esperado: build com 0 avisos; todos os testes passando.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "chore: renomeia o projeto para DBZ Project"
```

---

### Task 2: Mover o Genki Dama para pastas por jogo e compartilhadas

**Files:**
- Move: `scenes/game/*` → `scenes/games/genki-dama/*`
- Move: `scenes/ui/menu/MainMenu.tscn` → `scenes/games/genki-dama/MainMenu.tscn`
- Move: `scenes/ui/hud/GameUI.tscn` → `scenes/games/genki-dama/GameUI.tscn`
- Move: `scenes/characters/*` → `scenes/shared/characters/*`
- Move: `scenes/effects/*` → `scenes/shared/effects/*`
- Move: `scenes/world/*` → `scenes/shared/world/*`
- Move: `scripts/game/*` → `scripts/games/genki_dama/*` ou `scripts/shared/game/*`
- Move: `scripts/ui/menu/*` → `scripts/games/genki_dama/` ou `scripts/shared/ui/menu/`
- Move: `scripts/ui/hud/*` → `scripts/games/genki_dama/` ou `scripts/shared/ui/hud/`
- Move: `scripts/{audio,characters,effects,input,network,world}/*` → `scripts/shared/<área>/*`
- Modify: `scenes/**/*.tscn`, `scripts/**/*.cs`, `tests/NetworkProbe.tscn`, `project.godot`

**Interfaces:**
- Consumes: identidade da Task 1.
- Produces: os caminhos definitivos abaixo. Tasks seguintes usam exclusivamente estes caminhos.

- [ ] **Step 1: Criar diretórios e mover com git**

```bash
cd /home/lucas/Code/genki-dama
mkdir -p scenes/games/genki-dama scenes/shared/characters scenes/shared/effects scenes/shared/world

git mv scenes/game/Main.tscn scenes/game/MainCamera.tscn scenes/game/MainReplay.tscn scenes/games/genki-dama/
git mv scenes/ui/menu/MainMenu.tscn scenes/games/genki-dama/MainMenu.tscn
git mv scenes/ui/hud/GameUI.tscn scenes/games/genki-dama/GameUI.tscn
git mv scenes/characters/Goku.tscn scenes/characters/KidBuu.tscn scenes/shared/characters/
git mv scenes/effects/GenkiDama.tscn scenes/effects/ImpactBurst.tscn scenes/shared/effects/
git mv scenes/world/World.tscn scenes/world/KameHouse.tscn scenes/shared/world/

mkdir -p scripts/games/genki_dama scripts/shared/game scripts/shared/ui/menu scripts/shared/ui/hud
git mv scripts/game/Main.cs scripts/game/Main.cs.uid \
       scripts/game/EnergyManager.cs scripts/game/EnergyManager.cs.uid \
       scripts/game/EnergyGate.cs scripts/game/EnergyGate.cs.uid \
       scripts/game/AdaptiveGate.cs scripts/game/AdaptiveGate.cs.uid \
       scripts/game/BattlePhase.cs scripts/game/BattlePhase.cs.uid \
       scripts/game/EnergyMockInput.cs scripts/game/EnergyMockInput.cs.uid \
       scripts/game/CameraDirector.cs scripts/game/CameraDirector.cs.uid \
       scripts/game/RandomEvents.cs scripts/game/RandomEvents.cs.uid \
       scripts/games/genki_dama/

git mv scripts/ui/menu/MainMenu.cs scripts/ui/menu/MainMenu.cs.uid scripts/games/genki_dama/
git mv scripts/ui/hud/GameUI.cs scripts/ui/hud/GameUI.cs.uid scripts/games/genki_dama/

git mv scripts/game/GameSettings.cs scripts/game/GameSettings.cs.uid \
       scripts/game/HighScores.cs scripts/game/HighScores.cs.uid \
       scripts/game/HighScoreCodec.cs scripts/game/HighScoreCodec.cs.uid \
       scripts/game/PoseServiceManager.cs scripts/game/PoseServiceManager.cs.uid \
       scripts/game/KioskMode.cs scripts/game/KioskMode.cs.uid \
       scripts/shared/game/

for area in audio characters effects input network world; do
  mkdir -p "scripts/shared/$area"
  git mv "scripts/$area"/* "scripts/shared/$area/"
done

git mv scripts/ui/menu/MenuBackdrop.cs scripts/ui/menu/MenuBackdrop.cs.uid \
       scripts/ui/menu/MenuOrb.cs scripts/ui/menu/MenuOrb.cs.uid \
       scripts/shared/ui/menu/

git mv scripts/ui/hud/HudPanel.cs scripts/ui/hud/HudPanel.cs.uid \
       scripts/ui/hud/KiBar.cs scripts/ui/hud/KiBar.cs.uid \
       scripts/ui/hud/PhasePips.cs scripts/ui/hud/PhasePips.cs.uid \
       scripts/ui/hud/DragonBallRow.cs scripts/ui/hud/DragonBallRow.cs.uid \
       scripts/ui/hud/EnergyVignette.cs scripts/ui/hud/EnergyVignette.cs.uid \
       scripts/ui/hud/QRCodeDisplay.cs scripts/ui/hud/QRCodeDisplay.cs.uid \
       scripts/ui/hud/QRCodeGenerator.cs scripts/ui/hud/QRCodeGenerator.cs.uid \
       scripts/shared/ui/hud/
```

Se `scripts/core` estiver vazio, removê-lo; se tiver arquivos, movê-los para `scripts/shared/core/`.

- [ ] **Step 2: Reescrever caminhos de cena**

Aplicar este mapa a `scenes/**/*.tscn`, `scripts/**/*.cs`, `tests/*.tscn` e `project.godot`:

| De | Para |
|---|---|
| `res://scenes/game/` | `res://scenes/games/genki-dama/` |
| `res://scenes/ui/menu/MainMenu.tscn` | `res://scenes/games/genki-dama/MainMenu.tscn` |
| `res://scenes/ui/hud/GameUI.tscn` | `res://scenes/games/genki-dama/GameUI.tscn` |
| `res://scenes/characters/` | `res://scenes/shared/characters/` |
| `res://scenes/effects/` | `res://scenes/shared/effects/` |
| `res://scenes/world/` | `res://scenes/shared/world/` |
| `res://scripts/game/Main.cs` | `res://scripts/games/genki_dama/Main.cs` |
| `res://scripts/game/EnergyManager.cs` | `res://scripts/games/genki_dama/EnergyManager.cs` |
| `res://scripts/game/EnergyMockInput.cs` | `res://scripts/games/genki_dama/EnergyMockInput.cs` |
| `res://scripts/game/CameraDirector.cs` | `res://scripts/games/genki_dama/CameraDirector.cs` |
| `res://scripts/game/PoseServiceManager.cs` | `res://scripts/shared/game/PoseServiceManager.cs` |
| `res://scripts/audio/` | `res://scripts/shared/audio/` |
| `res://scripts/characters/` | `res://scripts/shared/characters/` |
| `res://scripts/effects/` | `res://scripts/shared/effects/` |
| `res://scripts/input/` | `res://scripts/shared/input/` |
| `res://scripts/network/` | `res://scripts/shared/network/` |
| `res://scripts/ui/hud/GameUI.cs` | `res://scripts/games/genki_dama/GameUI.cs` |
| `res://scripts/ui/hud/` | `res://scripts/shared/ui/hud/` |
| `res://scripts/ui/menu/MainMenu.cs` | `res://scripts/games/genki_dama/MainMenu.cs` |
| `res://scripts/ui/menu/` | `res://scripts/shared/ui/menu/` |
| `res://scripts/world/` | `res://scripts/shared/world/` |

Ordem importa: aplicar os caminhos mais específicos antes dos prefixos.

- [ ] **Step 3: Ajustar constantes de cena no C#**

Em `scripts/games/genki_dama/Main.cs` e `scripts/shared/ui/hud/GameUI.cs`:

```csharp
private const string MenuScene = "res://scenes/games/genki-dama/MainMenu.tscn";
```

Em `scripts/games/genki_dama/MainMenu.cs`:

```csharp
private const string CameraGameScene = "res://scenes/games/genki-dama/MainCamera.tscn";
private const string KeyboardGameScene = "res://scenes/games/genki-dama/Main.tscn";
```

- [ ] **Step 4: Apontar a cena principal para o novo menu**

Em `project.godot`:

```ini
run/main_scene="res://scenes/games/genki-dama/MainMenu.tscn"
```

- [ ] **Step 5: Verificar que nada referencia caminhos antigos**

```bash
cd /home/lucas/Code/genki-dama
grep -rn "res://scenes/game/\|res://scenes/ui/\|res://scenes/characters/\|res://scenes/effects/\|res://scenes/world/\|res://scripts/game/\|res://scripts/ui/" \
  --include=*.tscn --include=*.cs --include=*.godot --include=*.sh --include=*.md . \
  | grep -v "^./.venv" | grep -v "^./docs/superpowers"
```

Esperado: nenhuma saída.

- [ ] **Step 6: Build, testes e smoke**

```bash
dotnet build "DBZ Project.sln" -v q --nologo
dotnet test "DBZ Project.sln" --nologo
bash tests/smoke_test.sh
bash tests/pose_service_test.sh
```

Esperado: tudo verde.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "refactor: reorganiza cenas e scripts por jogo e área compartilhada"
```

---

### Task 3: Catálogo de jogos (puro e testável)

**Files:**
- Create: `scripts/shared/game/GameCatalog.cs`
- Test: `GenkiDama.Tests/GameCatalogTests.cs`

**Interfaces:**
- Consumes: nada.
- Produces:
  - `public sealed record GameCatalogEntry(string Id, string Title, string Description, string ScenePath, bool Enabled, string PoseConfigPath)`
  - `public static IReadOnlyList<GameCatalogEntry> GameCatalog.All`
  - `public static GameCatalogEntry GameCatalog.Find(string id)` — retorna `null` se não existir.
  - `public static GameCatalogEntry GameCatalog.ResolveLast(string lastGameId)` — último jogo se habilitado e existente; senão o primeiro habilitado.
  - `public static IReadOnlyList<string> GameCatalog.Validate(IEnumerable<GameCatalogEntry> entries, Func<string, bool> sceneExists)`
  - `public static GameCatalogEntry GameCatalog.ResolveLast(string lastGameId, IEnumerable<GameCatalogEntry> entries)`
  - `public static string GameCatalog.BuildPoseArgs(GameCatalogEntry entry, Func<string, bool> configExists)`

- [ ] **Step 1: Escrever os testes que falham**

`GenkiDama.Tests/GameCatalogTests.cs`:

```csharp
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GenkiDama.Tests;

[TestFixture]
public class GameCatalogTests
{
    private static GameCatalogEntry Entry(string id, bool enabled = true, string scene = "res://a.tscn") =>
        new(id, id.ToUpperInvariant(), "desc", scene, enabled, "");

    [Test]
    public void All_has_unique_ids()
    {
        var ids = GameCatalog.All.Select(entry => entry.Id).ToArray();
        Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Length));
    }

    [Test]
    public void ResolveLast_falls_back_when_id_is_unknown_or_disabled()
    {
        var entries = new[] { Entry("a"), Entry("b", enabled: false) };

        Assert.That(GameCatalog.ResolveLast("b", entries).Id, Is.EqualTo("a"));
        Assert.That(GameCatalog.ResolveLast("zzz", entries).Id, Is.EqualTo("a"));
        Assert.That(GameCatalog.ResolveLast(null, entries).Id, Is.EqualTo("a"));
        Assert.That(GameCatalog.ResolveLast("a", entries).Id, Is.EqualTo("a"));
    }

    [Test]
    public void Validate_reports_duplicates_missing_scenes_and_empty_enabled()
    {
        var entries = new[] { Entry("a", scene: "res://missing.tscn"), Entry("a"), Entry("empty", scene: "") };

        var problems = GameCatalog.Validate(entries, _ => false);

        Assert.That(problems.Any(problem => problem.Contains("duplicado")), Is.True);
        Assert.That(problems.Any(problem => problem.Contains("não existe")), Is.True);
        Assert.That(problems.Count(problem => problem.Contains("não existe")), Is.GreaterThanOrEqualTo(2));
    }

    [Test]
    public void Validate_reports_when_no_game_is_enabled()
    {
        var problems = GameCatalog.Validate(new[] { Entry("a", enabled: false) }, _ => true);
        Assert.That(problems.Any(problem => problem.Contains("habilitado")), Is.True);
    }

    [Test]
    public void BuildPoseArgs_includes_config_only_when_file_exists()
    {
        var entry = Entry("a");

        string withConfig = GameCatalog.BuildPoseArgs(entry, _ => true);
        string withoutConfig = GameCatalog.BuildPoseArgs(entry, _ => false);

        Assert.That(withConfig, Does.Contain("--detector pose"));
        Assert.That(withConfig, Does.Contain("--config"));
        Assert.That(withoutConfig, Does.Not.Contain("--config"));
    }
}
```

- [ ] **Step 2: Rodar e ver falhar**

```bash
dotnet test "DBZ Project.sln" --filter GameCatalogTests --nologo
```

Esperado: erro de compilação `GameCatalog` não existe.

- [ ] **Step 3: Implementar `GameCatalog`**

Regras:
- `All` contém `genki-dama` com `ScenePath = "res://scenes/games/genki-dama/MainMenu.tscn"`, `PoseConfigPath = "res://config/pose/genki_dama.json"`, `Enabled = true`.
- `ResolveLast` ignora id nulo/vazio, inexistente ou desabilitado.
- `Validate` recebe as entradas como parâmetro para ser puro; inclui checagens de id duplicado, cena inexistente (`sceneExists`), nenhum jogo habilitado.
- `BuildPoseArgs` devolve `"--detector pose --camera-index 0 --pose-mode lightweight"` e acrescenta `--config "<PoseConfigPath>"` apenas quando `PoseConfigPath` não é vazio **e** `configExists(PoseConfigPath)` é verdadeiro. Não decidir existência de arquivo dentro da classe.

Sobrecargas sem parâmetro (`ResolveLast(string)`, `Validate()`, `BuildPoseArgs(entry)`) delegam para `All` e `Godot.FileAccess.FileExists`, usadas pela UI.

- [ ] **Step 4: Rodar e ver passar**

```bash
dotnet test "DBZ Project.sln" --filter GameCatalogTests --nologo
```

Esperado: 5 testes aprovados.

- [ ] **Step 5: Commit**

```bash
git add scripts/shared/game/GameCatalog.cs GenkiDama.Tests/GameCatalogTests.cs
git commit -m "feat: adiciona catálogo de jogos"
```

---

### Task 4: Persistir o último jogo jogado

**Files:**
- Modify: `scripts/shared/game/GameSettings.cs`
- Test: `GenkiDama.Tests/GameCatalogTests.cs` (já cobre a resolução; persistência é coberta no smoke da Task 5)

**Interfaces:**
- Consumes: `GameCatalog.ResolveLast`.
- Produces: `public static string GameSettings.LastGameId` — persistido em `[games] last_game` dentro de `user://settings.cfg`.

- [ ] **Step 1: Adicionar o campo e a persistência**

Em `GameSettings`:
- declarar `public static string LastGameId = "";`
- em `Load()`, ler `config.GetValue("games", "last_game", LastGameId).AsString()`;
- em `Save()`, gravar `config.SetValue("games", "last_game", LastGameId ?? "")`;
- em `ResetToDefaults()`, zerar `LastGameId`.

- [ ] **Step 2: Verificar build**

```bash
dotnet build "DBZ Project.sln" -v q --nologo
```

Esperado: 0 avisos.

- [ ] **Step 3: Commit**

```bash
git add scripts/shared/game/GameSettings.cs
git commit -m "feat: persiste o último jogo escolhido"
```

---

### Task 5: Cena de seleção de jogos e retorno ao shell

**Files:**
- Create: `scenes/shell/GameSelect.tscn`
- Create: `scripts/shared/ui/GameSelect.cs`
- Modify: `project.godot`
- Modify: `scripts/games/genki_dama/MainMenu.cs`
- Test: `tests/shell_smoke_test.sh` (novo script de integração)

**Interfaces:**
- Consumes: `GameCatalog.All`, `GameCatalog.ResolveLast`, `GameCatalog.Validate`, `GameSettings.LastGameId`.
- Produces: cena principal `res://scenes/shell/GameSelect.tscn`; botão `VOLTAR AOS JOGOS` no menu do Genki Dama.

- [ ] **Step 1: Criar a cena mínima**

`scenes/shell/GameSelect.tscn`:

```text
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://scripts/shared/ui/GameSelect.cs" id="1_select"]

[node name="GameSelect" type="Control"]
layout_mode = 3
anchors_preset = 15
anchor_right = 1.0
anchor_bottom = 1.0
script = ExtResource("1_select")
```

- [ ] **Step 2: Implementar `GameSelect`**

Comportamento:
- `_Ready()`: `GameSettings.EnsureLoaded()`, valida o catálogo com `FileAccess.FileExists`; se houver problemas, `GD.PushError` para cada um e desabilita os cards inválidos.
- Monta um `VBoxContainer` centralizado com um `Button` por entrada habilitada e com cena existente. O texto do botão é `Title` + `Description`.
- Foco inicial no jogo resolvido por `GameCatalog.ResolveLast(GameSettings.LastGameId)`.
- Ao pressionar: `GameSettings.LastGameId = entry.Id; GameSettings.Save();` e `GetTree().ChangeSceneToFile(entry.ScenePath)`.
- Reaproveita `MenuBackdrop` para o fundo, sem depender do `MainMenu`.
- `ui_cancel` não faz nada (é a raiz).

- [ ] **Step 3: Apontar a cena principal para o shell**

```ini
run/main_scene="res://scenes/shell/GameSelect.tscn"
```

- [ ] **Step 4: Adicionar o retorno ao shell no menu do Genki Dama**

Em `MainMenu.BuildMenuButtons`, adicionar um sexto botão:

```csharp
BuildMenuButton(
    menu,
    "06",
    "VOLTAR AOS JOGOS",
    "Escolher outro jogo do projeto DBZ",
    Muted,
    () =>
    {
        GameSettings.LastGameId = "genki-dama";
        GameSettings.Save();
        GetTree().ChangeSceneToFile("res://scenes/shell/GameSelect.tscn");
    }
);
```

Não alterar os índices 01–05 existentes.

- [ ] **Step 5: Criar o teste de fumaça do shell**

`tests/shell_smoke_test.sh` deve:
- rodar o Godot headless com `--quit-after 5` na cena `res://scenes/shell/GameSelect.tscn`;
- falhar se a saída contiver `ERROR` ou `SCRIPT ERROR`;
- seguir o estilo de `tests/smoke_test.sh` para localizar o binário e a raiz.

- [ ] **Step 6: Rodar o teste**

```bash
bash tests/shell_smoke_test.sh
```

Esperado: exit 0, sem erros de script.

- [ ] **Step 7: Rodar o smoke existente do Genki Dama**

```bash
bash tests/smoke_test.sh
```

Esperado: exit 0. (O smoke ainda abre o menu do Genki Dama diretamente; ele continua válido.)

- [ ] **Step 8: Commit**

```bash
git add scenes/shell scripts/shared/ui/GameSelect.cs project.godot \
        scripts/games/genki_dama/MainMenu.cs tests/shell_smoke_test.sh
git commit -m "feat: adiciona seletor de jogos e retorno ao shell"
```

---

### Task 6: Configuração de pose por jogo

**Files:**
- Create: `config/pose/genki_dama.json`
- Create: `config/pose/duel.json`
- Modify: `scripts/games/genki_dama/MainMenu.cs`
- Modify: `scripts/games/genki_dama/Main.cs`
- Modify: `docs/network-security.md` (se citar caminho de config)
- Test: coberto por `GameCatalogTests` (`BuildPoseArgs`).

**Interfaces:**
- Consumes: `GameCatalog.BuildPoseArgs`.
- Produces: arquivos de configuração por jogo; `PoseServiceManager.PoseServiceArgs` construído a partir do catálogo.

- [ ] **Step 1: Criar os arquivos de configuração**

Use **apenas campos que já existem em `ServiceConfig`**. `duel_slots` ainda não existe: será adicionado no plano do protocolo v2.

`config/pose/genki_dama.json`:

```json
{
  "source": "camera",
  "detector": "pose",
  "camera_index": 0,
  "pose_mode": "lightweight",
  "roi": [0.0, 0.0, 1.0, 1.0]
}
```

`config/pose/duel.json`: idêntico ao anterior nesta fase. O plano do duelo acrescenta `duel_slots` a ele.

- [ ] **Step 2: Usar a configuração no menu do Genki Dama**

Em `MainMenu.SetupPoseServiceManager` e `EnsurePoseServiceRunning`, substituir a string fixa por:

```csharp
GameCatalogEntry entry = GameCatalog.Find("genki-dama");
PoseServiceArgs = GameCatalog.BuildPoseArgs(entry);
```

mantendo `--detector pose --camera-index 0 --pose-mode lightweight` como base quando o arquivo de config não existir.

- [ ] **Step 3: Verificar build e smoke**

```bash
dotnet build "DBZ Project.sln" -v q --nologo
bash tests/smoke_test.sh
bash tests/shell_smoke_test.sh
```

Esperado: tudo verde.

- [ ] **Step 4: Verificar que o serviço aceita os arquivos**

```bash
.venv/bin/python tools/run_pose_service.py --config config/pose/genki_dama.json --print-config
.venv/bin/python tools/run_pose_service.py --config config/pose/duel.json --print-config
```

Esperado: imprime a configuração efetiva e sai com 0.

- [ ] **Step 5: Commit**

```bash
git add config scripts/games/genki_dama/MainMenu.cs
git commit -m "feat: configura o serviço de pose por jogo"
```

---

### Task 7: Documentação

**Files:**
- Modify: `README.md`
- Modify: `docs/network-security.md`

**Interfaces:**
- Consumes: tudo acima.
- Produces: documentação do shell, da estrutura de pastas e da config por jogo.

- [ ] **Step 1: Documentar o shell e a estrutura**

No README:
- explicar que `GameSelect` é a cena inicial e que novos jogos entram no `GameCatalog`;
- mostrar a árvore de pastas `scenes/games`, `scenes/shared`, `scripts/games`, `scripts/shared`;
- listar `config/pose/*.json` e como a calibração de ROI é salva por jogo;
- manter as seções do Genki Dama, ajustando caminhos citados.

- [ ] **Step 2: Atualizar o doc de rede**

Em `docs/network-security.md`, se houver caminho de configuração citado, apontar para o arquivo por jogo em vez do caminho global.

- [ ] **Step 3: Rodar a checagem final completa**

```bash
dotnet build "DBZ Project.sln" -v q --nologo
dotnet test "DBZ Project.sln" --nologo
bash tests/pose_service_test.sh
bash tests/smoke_test.sh
bash tests/shell_smoke_test.sh
bash tests/network_security_test.sh
```

Esperado: 0 avisos, todas as suítes verdes.

- [ ] **Step 4: Commit**

```bash
git add README.md docs/network-security.md
git commit -m "docs: seletor de jogos e configuração de pose por jogo"
```
