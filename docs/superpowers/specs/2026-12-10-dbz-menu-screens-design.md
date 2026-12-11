# Telas de menu DBZ: seletor de jogos e menu do Duelo Kamehameha

## 1. Intenção

O menu do Genki Dama define a identidade visual do projeto: scouter, Esferas do
Dragão, aura de ki, painéis chanfrados e tipografia de mangá. O seletor de jogos
e o menu do Duelo Kamehameha ficaram para trás: são colunas centralizadas com
botões genéricos, sem a mesma presença.

Esta rodada eleva as duas telas ao mesmo nível de acabamento, com uma linguagem
visual DBZ Project compartilhada e **sem** a orbe do Genki Dama, que é assinatura
daquele jogo. Cada tela ganha um "herói" visual próprio para não parecer o mesmo
template preenchido com textos diferentes:

- **Seletor de jogos** = terminal de missões: lista de alvos à esquerda, dossiê
  do jogo em foco à direita.
- **Menu do Duelo** = briefing de combate: faixa de energia Kamehameha ao fundo,
  modos de jogo à esquerda e ficha Goku × Kid Buu com detalhes do modo em foco à
  direita.

## 2. Objetivos

- As duas telas atingem o acabamento do menu do Genki Dama (barra de scouter,
  painéis angulares, esferas, foco animado, fundo atmosférico) sem usar a orbe.
- O seletor continua **dirigido pelo `GameCatalog`**: qualquer número de jogos
  habilitados aparece, sem hardcode dos dois jogos atuais.
- No seletor, focar um card atualiza o dossiê à direita com transição curta
  (nome, descrição, emblema, chips e acento do jogo).
- O menu do Duelo mostra os quatro modos com emblemas e uma ficha que descreve o
  modo em foco, além dos recordes já persistidos em `DuelStats`.
- Foco inicial do seletor = último jogo jogado (comportamento atual preservado);
  foco inicial do Duelo = `GameSettings.DuelMode` salvo (`cpu` ou `2p`).
- Navegação de teclado (setas + Enter), hover movendo o foco e atalhos atuais
  (`Esc`, `Q`) continuam valendo. `IdleTimer`/attract do Duelo continua
  disparando a atração após 20 s.
- `ReduceMotion` e `CalmMode` desligam as animações novas sem esconder conteúdo.

## 3. Não-objetivos e anti-objetivos

- Não reutilizar a orbe nem conteúdo específico do Genki Dama nas telas novas.
- Não mudar o esquema do `GameCatalogEntry`, as rotas de cena, o significado de
  `DuelMode` ou o `DuelStats`.
- Não criar novos assets de arte, retratos de personagem, previews 3D ou trilha
  nova. Tudo é procedural ou reaproveita `background.jpg`, fontes e paleta.
- Não criar novas configurações de usuário nem uma tela de ajustes no shell.
- Não refatorar o menu do Genki Dama; a única mudança nele é a `MenuBackdrop`
  aceitar parâmetros novos com os mesmos valores padrão de hoje.
- Anti-objetivo: as duas telas parecerem o mesmo template. Cada uma tem um
  herói compositivo diferente.
- Anti-objetivo: transições que bloqueiam input ou atrasam a abertura de um
  jogo. Fade de saída só acontece depois do clique/Enter.
- Anti-objetivo: quebrar o attract mode, o kiosk mode ou os testes existentes.

## 4. Restrições

- Godot 4.7 + C#, UI montada em código, como já é o padrão do projeto.
- Fontes: `Bangers-Regular.ttf` (títulos) e `Rajdhani-SemiBold/Bold` (corpo).
- Paleta atual: dourado `ffb020`, dourado suave `ffd36a`, laranja `ff7a1a`,
  ciano `54d9ff`, texto `eaf6ff`, apagado `93aac1`, perigo `ff5a3c`.
- A cena inicial do jogo é `scenes/shell/GameSelect.tscn`; o Duelo é aberto pelo
  catálogo em `scenes/games/duel/DuelMenu.tscn`.
- Layout ancorado nas bordas, como o menu atual (não fixar em 1920×1080).
- Lógica nova testável fica em classes puras, sem depender de janela ou árvore
  de cena; testes novos em `GenkiDama.Tests` (NUnit).
- Nada de mudanças em câmera, pose, protocolo ou `GameSettings` além de ler e
  gravar os campos já existentes.

## 5. Abordagens consideradas

| Opção | O que é | Por que não / por que sim |
|---|---|---|
| 1. Kit compartilhado com o mesmo layout nas duas telas | Extrair shell + card e usar a mesma composição nos dois menus | Consistente e barato, mas as telas ficam "o mesmo template com textos diferentes" |
| 2. Kit compartilhado + herói próprio por tela | Shell, cards e emblemas comuns; seletor vira terminal de missões e Duelo vira briefing de combate | **Escolhida.** Entrega o "incrementado" sem repetir o Genki Dama e mantém custo controlado |
| 3. Só polir os cards atuais | Corrigir hover/focus, trocar botões por `HudPanel`, adicionar topo/rodapé | Rápido, mas não muda a percepção de acabamento |

Decisão do usuário: opção **2**.

## 6. Desenho

### 6.1 Kit compartilhado (`scripts/shared/ui/menu/`)

Novos componentes, todos com `MouseFilter = Ignore` quando decorativos:

- **`MenuTheme.cs`** — estático. Paleta única (`Gold`, `GoldSoft`, `Orange`,
  `Cyan`, `Text`, `Muted`, `Danger`) e carregamento/cache das três fontes. As
  telas novas não repetem constantes de cor nem `GD.Load<FontFile>`.
- **`MenuCard.cs`** — `Button` rico: índice (`01`), emblema, título, subtítulo,
  borda de acento e seta. Encapsula styleboxes normal/hover/pressed/focus,
  animação de foco (seta desliza, borda acende) e hover→`GrabFocus()`.
  Campos públicos simples (`Index`, `Title`, `Subtitle`, `Accent`, `Emblem`)
  definidos antes de entrar na árvore; constrói os filhos em `_Ready`.
  Filhos com `MouseFilter = Ignore` para o botão receber o clique.
- **`Emblem.cs`** — `Control` procedural (`_Draw`) com `Kind`, `Accent` e
  `ReduceMotion`. Desenhos geométricos, não retratos:
  - `GenkiDama`: orbe em camadas + elipses de anéis + faíscas.
  - `Kamehameha`: onda/chevron largo com núcleo branco e halo ciano.
  - `Versus`: dois chevrons opostos com clarão no encontro.
  - `Duo`: dois orbes ligados por uma linha de energia.
  - `Training`: alvo concêntrico com retículo.
  - `Tournament`: chave de torneio (linhas + nós).
  - `Back`: chevron apontando para a esquerda.
  - `System`: retículo/radar de scouter.
  O desenho é leve (poucas dezenas de primitivas) e só anima um pulso lento
  quando `ReduceMotion` está desligado.
- **`EnergyBand.cs`** — `Control` decorativo para o Duelo. Desenha 3–4 fitas
  horizontais onduladas em ciano/branco/dourado, com brilho aditivo barato e
  `ReduceMotion` congelando a fase. Fica atrás dos painéis.
- **`MenuTopBar.cs`** — barra superior de scouter configurável: chip esquerdo
  (ponto de status + texto) e leitura à direita (rótulo + valor em Bangers).
  Usada pelo seletor e pelo Duelo. O ponto é **decorativo** (pulso lento, sem
  HTTP): as telas novas não replicam o polling de pose do menu do Genki Dama,
  e os rótulos não usam "SENSOR" para não sugerir um estado de serviço falso.
- **`MenuHintBar.cs`** — rodapé de atalhos no formato `TECLA AÇÃO`, com os
  mesmos "keycaps" do menu atual, mais copyright opcional à direita. Reaproveita
  `DragonBallRow` quando a tela quiser as sete esferas.
- **`MenuFade.cs`** — `ColorRect` de transição com `FadeOut(Action)` e
  `FadeIn()`. Usado pelos dois menus antes de `ChangeSceneToFile`.

Ajuste em **`MenuBackdrop.cs`**: expor `GlowCenter` (normalizado, padrão
`(0.775, 0.48)`), `GlowTint` (padrão dourado) e `GlowStrength` (padrão 1). Com
os padrões atuais o menu do Genki Dama não muda; o seletor posiciona o brilho
atrás do dossiê e o Duelo atrás da faixa de energia.

**Direção de arte decidida:** o seletor usa o cenário da Kame House com
`MenuBackdrop`; o Duelo usa o mesmo cenário com tint mais quente e a
`EnergyBand` como herói. O vocabulário é o mesmo; o enquadramento não.

### 6.2 Seletor de jogos — `GameSelect.cs`

Composição (ancorada; valores de referência em tela cheia):

```
┌ topo: ● BIBLIOTECA // DBZ PROJECT      JOGOS DISPONÍVEIS 02 ┐
│  SELECIONE UMA MISSÃO          ╭──────────────────────────╮  │
│  kicker + título               │  [emblema grande]        │  │
│                                │  MISSÃO SELECIONADA      │  │
│  ┌ card do jogo 01 ────────┐   │  GENKI DAMA              │  │
│  │ 01 [emblema] TÍTULO   › │   │  descrição completa      │  │
│  └─────────────────────────┘   │  [chip] [chip] [chip]    │  │
│  ┌ card do jogo 02 ────────┐   │                          │  │
│  │ 02 [emblema] TÍTULO   › │   │  ENTER  ABRIR MISSÃO     │  │
│  └─────────────────────────┘   ╰──────────────────────────╯  │
│  ●●●●●●●  sete esferas                                       │
│  ↑↓ NAVEGAR   ENTER INICIAR   Q SAIR                         │
└──────────────────────────────────────────────────────────────┘
```

Comportamento:

- Lista montada a partir de `GameCatalog.All` com o mesmo filtro atual (id não
  vazio, sem duplicata, habilitado, cena existente). Cards em `VBoxContainer`
  dentro de um `ScrollContainer` no painel `HudPanel`, um por jogo; ícone e
  acento vêm de `GameSelectPreview`. Com muitas entradas, o foco de teclado rola
  a lista para manter o card visível (`ensure_control_visible`), então o painel
  nunca transborda.
- Card do seletor: título = `entry.Title`, subtítulo = `entry.Description` em
  uma linha com reticências (como hoje); o texto completo fica no dossiê.
- `_initial = GameCatalog.ResolveLast(GameSettings.LastGameId)` define o foco e
  o dossiê iniciais; se não houver jogo, mostra a mensagem de catálogo vazio e
  esconde o dossiê.
- `FocusEntered` de um card chama `ShowPreview(entry)`: atualiza emblema, kicker,
  título, descrição, chips, acento do painel e a dica "ENTER ABRIR". A troca usa
  tween de 0,15 s (fade + 10 px de deslize); com `ReduceMotion`/`CalmMode`,
  aplica direto.
- `Pressed` chama o caminho atual `Open(entry)`: fade de saída (0,3 s), abre
  `entry.ScenePath` e só grava `GameSettings.LastGameId` se a troca de cena
  retornar `Ok` (mesma ordem de hoje). Falha de cena mantém a tela, desfaz o fade
  e registra erro como hoje.
- Rodapé: dicas `↑↓ NAVEGAR`, `ENTER INICIAR`, `Q SAIR` e as sete esferas acesas.
- `Esc` no seletor não faz nada (é a raiz); `Q` sai como hoje.

**`GameSelectPreview`** (classe pura, testável): dado um `GameCatalogEntry`,
devolve `Kicker`, `EmblemKind`, `Accent` (cor) e `Chips` (2–3 strings curtas).
Mapa por id com fallback genérico:

| id | kicker | emblema | acento | chips |
|---|---|---|---|---|
| `genki-dama` | MISSÃO DE SOBREVIVÊNCIA | GenkiDama | dourado | COOP · CÂMERA/TECLADO · 7 ESFERAS |
| `duel` | DUELO 1 × 1 | Kamehameha | laranja | GESTO · CPU OU 2P · TORNEIO |
| desconhecido | JOGO | System | ciano | (vazio) |

O fallback garante que um jogo novo apareça sem edição da tela; só perde o
dossiê específico até ganhar uma entrada no mapa.

### 6.3 Menu do Duelo — `DuelMenu.cs`

Composição:

```
┌ topo: ● ARENA // DUELO KAMEHAMEHA        MELHOR CARGA 87% ┐
│                                                              │
│  DBZ PROJECT // DUELO KAMEHAMEHA   ╭──────────────────────╮  │
│  ESCOLHA O DESAFIO                 │ GOKU  ×  KID BUU     │  │
│                                    │ [ficha do confronto] │  │
│  ┌ 01 [VS] HUMANO × CPU ───────┐   │                      │  │
│  │ 02 [duo] 2 JOGADORES ──────┐ │   │ MODO EM FOCO         │  │
│  │ 03 [alvo] TREINO DE GESTO ─┐ │   │ título + descrição   │  │
│  │ 04 [chave] TORNEIO LOCAL ──┐ │   │ [tag] [tag]          │  │
│  │ 05 [‹] VOLTAR AOS JOGOS ───┐ │   │                      │  │
│                                    │ TORNEIOS 3 · LUTAS 12│  │
│  ●●●●●●●                          │ MELHOR CARGA 92%     │  │
│  ↑↓ NAVEGAR  ENTER CONFIRMAR  ESC │                      │  │
└──────────────────────────────────────────────────────────────┘
```

Comportamento:

- Fundo: `background.jpg` + tint quente, `MenuBackdrop` com brilho reposicionado
  e `EnergyBand` atrás dos painéis. Sem orbe.
- Cards vêm de **`DuelMenuModes`** (classe pura): id, título, subtítulo,
  descrição longa, tags, emblema, acento, rota e se persiste em `DuelMode`.
  Ids: `cpu`, `2p`, `training`, `tournament`, `back`.
- Foco inicial: `GameSettings.DuelMode` resolvido por `DuelMenuModes.Resolve`
  (`cpu` padrão; qualquer outro valor cai em `cpu`). Focar um card atualiza a
  ficha com transição curta (mesmo padrão do seletor).
- `cpu`/`2p`: abre `Duel.tscn` via `MenuFade` e só grava
  `GameSettings.DuelMode` + `Save()` se a troca de cena retornar `Ok` (mesma
  ordem de hoje). Falha desfaz o fade e mantém o menu.
- `training` → `GestureTraining.tscn`; `tournament` →
  `TournamentBracket.tscn`; `back` → `GameSelect.tscn`. Nenhum grava `DuelMode`.
- `DuelStats` aparece na ficha lateral: torneios concluídos, lutas de torneio e
  melhor carga, com fallback `—` quando zerado.
- `IdleTimer` de 20 s continua: `DuelLaunch.StartAttract()` +
  `Duel.tscn`. Input reset no `_Input` e no retorno de foco continua.
- `Esc` volta ao seletor; `Q` aqui não existe hoje e continua não existindo.

### 6.4 Fluxos preservados

- `GameSelect` continua sendo a cena inicial e o único ponto que grava
  `LastGameId` ao abrir um jogo.
- Rotas, nomes de cena e semântica de `DuelMode` idênticos aos atuais.
- Kiosk mode, attract do Duelo, `GameSettings.EnsureLoaded`, `DuelStats.EnsureLoaded`
  e o log de argumentos de pose do seletor permanecem.
- Áudio: `GameSelect` e `DuelMenu` passam a ter `BackgroundMusic` com fade-in
  (mesma faixa, volume abaixo do Genki Dama), para não cair em silêncio. A trilha
  **reinicia a cada troca de cena** (cada tela tem seu player, como o menu do
  Genki Dama hoje); não entra autoload nem player persistente nesta rodada. O
  menu do Genki Dama continua como está.

### 6.5 Testes

Testes puros novos em `GenkiDama.Tests`:

- `GameSelectPreviewTests`
  - ids atuais (`genki-dama`, `duel`) têm emblema/acento/chips esperados;
  - id desconhecido recebe fallback `System` com ciano e chips vazios, sem
    exceção;
  - todo jogo habilitado do `GameCatalog` tem emblema válido.
- `DuelMenuModesTests`
  - `Resolve("2p")` devolve o card `2p`; `Resolve("lixo")` devolve `cpu`;
  - só `cpu` e `2p` persistem modo e abrem `Duel.tscn`;
  - `training`, `tournament` e `back` apontam para as cenas existentes;
  - `back` não é um modo jogável.

Verificação: `dotnet build` e `dotnet test GenkiDama.Tests` verdes; smoke manual
com `F5` (seletor → Genki Dama → voltar; seletor → Duelo → cada modo; Esc;
attract após 20 s; foco por teclado e mouse).

### 6.6 Critérios de aceite

- Seletor e Duelo usam topo, painéis, cards e rodapé do kit, com emblemas
  procedurais e sem orbe.
- Focar um jogo no seletor atualiza o dossiê; Enter abre o jogo em foco.
- Focar um modo no Duelo atualiza a ficha; Enter abre a cena correta e
  `GameSettings.DuelMode` só muda em `cpu`/`2p`.
- Adicionar um jogo ao catálogo (habilitado) faz aparecer um card e um dossiê
  genérico sem tocar no `GameSelect.cs`.
- `ReduceMotion`/`CalmMode` param as animações novas; nenhum texto fica oculto.
- Testes existentes e novos passam; menu do Genki Dama visualmente inalterado.

## 7. O que fica a cargo de quem implementa

- Geometria exata dos emblemas, espaçamentos finos e curvas de tween.
- Textos finais dos chips e das descrições longas dos modos (seguindo o tom da
  tabela do dossiê e do menu atual).
- Se a `EnergyBand` fica no topo, no meio ou na diagonal, desde que atrás dos
  painéis e legível.
- Volumes exatos da música no shell e o tempo do fade.
- Ajuste fino do layout em janelas menores que a referência, mantendo as
  âncoras.
