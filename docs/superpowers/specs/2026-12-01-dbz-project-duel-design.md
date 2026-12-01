# Projeto DBZ: seletor de jogos e duelo Kamehameha

- **Data:** 2026-12-01
- **Status:** aprovado em 2026-12-01
- **Escopo:** transformar o projeto em uma plataforma com seletor de jogos e
  adicionar o jogo **Duelo Kamehameha** (Humano × CPU e 2 jogadores), reusando
  o modelo de pose, os personagens e os efeitos existentes.

## 1. Intenção e porquê

Hoje o repositório é um jogo único (Genki Dama): um menino entrega energia, o
serviço de pose conta a plateia e o Godot conduz a batalha. A intenção é que
ele seja **uma das frentes** de um projeto DBZ maior, com mais jogos no futuro.

O novo jogo usa a mesma infraestrutura de visão: o **RTMPose** que já estima 17
keypoints COCO para contar mãos levantadas. No duelo, o gesto vira a mecânica:
o jogador **carrega o Kamehameha** com as mãos em concha junto ao quadril e
**dispara** estendendo os dois braços. A detecção é por pessoa, no mesmo modelo,
sem treinar nem segmentar nada novo.

O duelo terá dois modos com um seletor:

- **Humano × CPU:** uma câmera, uma pessoa. O Kid Buu é controlado por IA.
- **2 jogadores:** uma câmera vê os dois; cada um controla um lutador (Goku à
  esquerda, Kid Buu à direita).

## 2. Objetivos

- Criar um **shell de seleção de jogos** como cena principal, com o Genki Dama
  e o Duelo Kamehameha.
- Reestruturar o projeto em camadas `games/<slug>` e `shared/`, para que o
  próximo jogo não vire mais uma pilha de arquivos soltos.
- Estender o protocolo de pose para v2 com gesto, carga e slot por pessoa,
  mantendo o Genki Dama funcionando sem mudança de comportamento.
- Implementar o loop essencial do duelo: carregar → disparar → dano → melhor de
  3, com confronto de feixes quando os dois disparam juntos.
- Reusar personagens, animações de carga/arremesso, áudio e efeitos existentes.

## 3. Não objetivos

- Não criar um novo modelo de ML nem usar segmentação. O modelo continua sendo
  o RTMPose existente.
- Não implementar duelo em rede/multi-dispositivo. O duelo é local, com uma
  câmera no totem.
- Não implementar defesa, esquiva, atordoamento ou power-ups nesta fase; ficam
  documentados como evolução (seção 11).
- Não alterar a lógica, o balanceamento ou as telas do Genki Dama além do
  necessário para o seletor e a movimentação de arquivos.

## 4. Anti-objetivos

- **Duplicar assets** ou criar um segundo projeto Godot. Os ~306 MB de assets
  seriam copiados e as correções ficariam em dois lugares.
- **Detecção sem histerese**: um gesto que pisca entre estados tornaria o jogo
  injogável. Todo estado de gesto passa pelo tracker/filtro.
- **Acoplar o duelo ao diretor do Genki Dama**: os loops de round são
  diferentes; generalizar o `Main` existente criaria regressões nos dois lados.
- **Depender de botão/touch** para a mecânica principal. Teclado existe apenas
  como depuração de desenvolvimento.

## 5. Restrições

- Câmera frontal e uma pessoa, em geral, de frente para o totem. A profundidade
  é ambígua: "empurrar as mãos para a tela" não muda a posição 2D. Por isso o
  gesto é definido por geometria de keypoints, não por profundidade.
- O serviço publica a 10–15 Hz (padrão 12 Hz). A barra de carga no jogo precisa
  parecer suave a 60 fps; o valor é interpolado localmente entre pacotes.
- Todo o processamento é local; nenhum frame é gravado ou enviado.
- O Godot 4.7.2 Mono e o serviço Python já são as plataformas; nada novo de
  runtime.

## 6. Abordagens consideradas

Quatro decisões foram comparadas e a opção A foi escolhida em todas.

### 6.1 Onde classificar o gesto

- **A (escolhida) — no serviço Python.** A classificação entra no
  `PoseDetector`, reusa tracker e histerese, e o protocolo v2 publica estado
  estável. O Godot consome estado, como já faz hoje.
- **B — no Godot a partir de keypoints.** O serviço publicaria os 17 pontos e o
  C# classificaria. Descarta a histerese pronta, aumenta o pacote e duplica a
  lógica de visão em outra linguagem.
- **C — híbrido.** Complexidade sem ganho.

**Por quê A:** a regra geométrica fica ao lado do modelo, no mesmo lugar onde
"mão levantada" já é calculada, e o jogo continua fino.

### 6.2 Estrutura da cena de duelo

- **A (escolhida) — uma cena, dois duelistas.** `DuelDirector` conduz o round;
  cada lutador é um `Duelist`. No modo CPU, um duelista recebe um controlador de
  IA; no modo 2 jogadores, os dois recebem a fonte de pose. HUD, rounds e
  efeitos são compartilhados.
- **B — duas cenas separadas.** Duplica a lógica de combate.
- **C — generalizar o `Main`.** Acopla os dois jogos.

### 6.3 Reestruturação do projeto

- **A (escolhida) — mover agora.** `scenes/games/<slug>/`,
  `scenes/shared/`, `scripts/games/<slug>/` e `scripts/shared/<área>/`.
  Há apenas 12 referências a `res://scenes/game`, então o custo é baixo.
- **B — deixar o Genki Dama onde está.** Menos churn agora, dívida depois.
- **C — projetos separados.** Descartado por duplicar assets.

### 6.4 Protocolo

- **A (escolhida) — v2 aditivo na mesma porta 5005.** Campos v1 continuam
  iguais; `gesture`, `charge`, `fire_seq` e `slot` entram por pessoa. O parser
  C# aceita v1 e v2 e ignora campos desconhecidos.
- **B — porta separada.** Dobra a configuração de câmera/serviço.

## 7. Decisões de arquitetura

### 7.1 Nome e identidade

- `project.godot` → `config/name = "DBZ Project"`.
- Cena principal → `res://scenes/shell/GameSelect.tscn`.
- Arquivos de build renomeados para `DBZ Project.csproj` e `DBZ Project.sln`
  (CI, README e scripts atualizados).
- `RootNamespace` do C# **permanece `GenkiDama` nesta fase**, para não fazer um
  rename mecânico de todas as classes e testes. A limpeza de namespace pode ser
  feita depois, isolada.
- O `user://` muda com o nome do projeto; os high scores atuais são dados de
  teste e podem ser descartados (autorizado).

### 7.2 Estrutura de pastas alvo

```text
scenes/
  shell/                  GameSelect.tscn
  games/
    genki-dama/           Main.tscn, MainCamera.tscn, MainReplay.tscn, MainMenu.tscn, GameUI.tscn
    duel/                 DuelMenu.tscn, Duel.tscn
  shared/
    characters/           Goku.tscn, KidBuu.tscn
    effects/              GenkiDama.tscn, ImpactBurst.tscn, KamehamehaBeam.tscn
    world/                World.tscn, KameHouse.tscn
    ui/                   HudPanel.tscn e componentes reutilizáveis
scripts/
  games/
    genki_dama/           Main, EnergyManager, EnergyGate, AdaptiveGate, BattlePhase,
                          EnergyMockInput, RandomEvents, CameraDirector, MainMenu, GameUI
    duel/                 DuelDirector, Duelist, PoseDuelistController,
                          CpuDuelistController, DuelHud, KamehamehaBeam, DuelRules
  shared/
    audio/                BackgroundMusic, VoiceController, GokuVoiceController, BuuVoiceController
    characters/           GokuController, KidBuuController
    effects/              GenkiDamaController, FlameAura, ImpactBurst, DonationParticles
    input/                InputActions, InputMode, RaisedPersonSource, PoseRaisedPersonSource,
                          ReplayRaisedPersonSource, DuelPoseSource
    network/              NetworkPoseServer e auxiliares
    game/                 GameSettings, HighScores, PoseServiceManager, KioskMode
    ui/                   HudPanel, QRCodeDisplay, QRCodeGenerator, MenuOrb, MenuBackdrop,
                          GameCatalog, GameSelect
    world/                KameHouseSetup
tests/                    smoke, pose, rede, duelo
tools/pose_service/       serviço de pose (inalterado na estrutura)
```

Regra: **compartilhado por padrão**; só vai para `games/<slug>` o que for
específico daquele jogo. A movimentação é um commit próprio, sem mudança de
comportamento, validada por build + testes + smoke.

### 7.3 Shell de seleção de jogos

- `GameCatalog` (C# puro, testável) lista os jogos: `id`, `título`, `descrição`,
  `cena`, `habilitado`.
- `GameSelect` monta um card por jogo, reusando `MenuBackdrop`/`MenuOrb`.
- `GameSettings.LastGameId` persiste a última escolha.
- O menu do Genki Dama ganha **VOLTAR** para o shell; o `Main` continua voltando
  para o menu do Genki Dama.
- Novos jogos entram apenas adicionando uma entrada ao catálogo e as cenas.

**Ciclo de vida do serviço de pose por jogo.** Cada menu de jogo cria o seu
`PoseServiceManager` e o encerra ao sair da cena, como já acontece hoje. O que
muda é a configuração: o `PoseServiceArgs` vem do `GameCatalog`, que aponta para
o arquivo de configuração do jogo. Ao trocar de jogo pelo shell, a cena anterior
é liberada, o processo antigo morre e o novo jogo sobe o serviço com os seus
argumentos. Não há rota HTTP nova de configuração; o `ServiceConfig` continua
lido no startup. O duelo sobe com `--duel-slots single` (CPU) ou `--duel-slots
left_right` (2 jogadores); o Genki Dama sobe com `--duel-slots off`.

**Perfis de ROI por jogo.** A ROI calibrada hoje é a da plateia do Genki Dama e
não serve para o enquadramento de duas pessoas. Cada jogo tem seu perfil
persistido (`user://roi-genki_dama.json`, `user://roi-duel.json`); se o perfil do
jogo não existir, o operador calibra na primeira execução. Trocar de jogo troca
de perfil, sem recalibrar sempre.

### 7.4 Protocolo v2

Transporte continua UDP `127.0.0.1:5005`, JSON UTF-8, 10–15 Hz.

```json
{
  "v": 2,
  "seq": 1042,
  "status": "ok",
  "detected": 2,
  "raised": 0,
  "fps": 12.4,
  "people": [
    {
      "id": 7,
      "slot": "left",
      "gesture": "charging",
      "charge": 0.42,
      "fire_seq": 1,
      "conf": 0.91,
      "box": [0.31, 0.42, 0.12, 0.46]
    }
  ]
}
```

Campos por pessoa:

| Campo | Tipo | Descrição |
|---|---|---|
| `id` | int | Track estável do serviço. |
| `slot` | string | `center`, `left` ou `right`. |
| `gesture` | string | `idle`, `charging`, `firing` ou `fizzle` (disparo sem carga mínima). |
| `charge` | float | 0..1; no pacote em que `fire_seq` sobe, é a carga usada no disparo. |
| `fire_seq` | int | Incrementa a cada disparo reconhecido. O jogo age na mudança. |
| `conf` | float | Confiança do track (já existe). |
| `box` | float[4] | Caixa normalizada (já existe). |

- O topo mantém `detected`/`raised` para o Genki Dama.
- `PoseRaisedPersonSource` passa a aceitar `v` 1 e 2; v2 é lido ignorando os
  campos novos. O Genki Dama não muda.
- `fire_seq` existe para o jogo não depender de capturar o instante exato do
  gesto em 12 Hz: ele compara o contador com o último valor visto.
- Perda de um pacote UDP com a borda de disparo é um risco aceito (loopback,
  perda desprezível). O `charge` do disparo vai no mesmo pacote do incremento.

### 7.5 Gesto: geometria e máquina de estados

Unidades relativas à altura da pessoa `H = max_y − min_y` dos keypoints
visíveis, com os índices COCO já usados em `pose.py`.

**Pose de carga (`charging`):**

- ambos os punhos visíveis (score ≥ `keypoint_threshold`);
- `dist(wrist_l, wrist_r) ≤ 0.35 · H` (mãos juntas/concha);
- ambos os punhos na faixa do quadril:
  `shoulder_y + 0.15·H ≤ wrist_y ≤ hip_y + 0.15·H`;
- braços dobrados: `dist(wrist, shoulder) ≤ 0.55 · H` nos dois lados.

**Pose de disparo (`firing`):**

- ambos os punhos visíveis;
- `dist(wrist_l, wrist_r) ≥ 0.35 · H` (mãos separadas);
- punhos na altura do peito/ombro:
  `shoulder_y − 0.25·H ≤ wrist_y ≤ hip_y`;
- braços estendidos: `dist(wrist, shoulder) ≥ 0.55 · H` nos dois lados e ângulo
  do cotovelo ≥ 150°.

Prioridade: `firing` > `charging` > `idle`. A troca de estado exige
`duel_gesture_on_frames` frames consecutivos (padrão 3) para entrar e
`duel_gesture_off_frames` (padrão 5) para sair, no mesmo espírito de
`raised_on_frames`/`raised_off_frames`.

**Carga e disparo:**

- enquanto `charging`, `charge += dt / duel_charge_seconds` (padrão 2,0 s para
  100%), limitado a 1;
- fora de `charging`, `charge -= dt · duel_charge_decay_per_second` (padrão
  0,15), limitado a 0;
- **carga mínima para disparar: `duel_min_charge` (padrão 0,25).** Abaixo disso,
  o gesto de disparo não incrementa `fire_seq`; o pacote publica
  `gesture: "fizzle"` e o jogo aplica 0 de dano e 1 s de cooldown. Isso impede a
  estratégia de estender o braço sem carregar;
- **carregar durante a contagem é permitido.** A carga acumula sempre que a pose
  é mantida, inclusive nos 3 s de "CARREGUE!". Como vale para os dois lados, é
  simétrico, cria tensão na abertura do round e dispensa o jogo de avisar a fase
  ao serviço;
- na borda de entrada em `firing`: `fire_seq += 1`, o pacote carrega o `charge`
  atual e o serviço zera a carga depois de publicá-lo;
- `firing` permanece por `duel_fire_hold_seconds` (padrão 0,4 s), para o jogo
  conseguir ler o estado mesmo em 60 fps.

**Slots:**

- `duel_slots = "single"`: publica apenas o melhor track (maior área ×
  confiança) com `slot: "center"`.
- `duel_slots = "left_right"`: atribui por metade da ROI, com zona morta de 3%
  no centro e mantendo o slot anterior enquanto o track não cruzar. Publica no
  máximo um track por slot, preferindo a maior área.
- `duel_slots = "off"`: sem slots (Genki Dama); o serviço ainda pode calcular
  gesto, mas o campo `slot` é omitido.

Configuração nova no `ServiceConfig`:

| Campo | Padrão | Efeito |
|---|---|---|
| `duel_slots` | `"off"` | `off`, `single` ou `left_right`. |
| `duel_charge_seconds` | `2.0` | Tempo de carga cheia. |
| `duel_charge_decay_per_second` | `0.15` | Decaimento fora da pose. |
| `duel_gesture_on_frames` | `3` | Frames para entrar no gesto. |
| `duel_gesture_off_frames` | `5` | Frames para sair do gesto. |
| `duel_fire_hold_seconds` | `0.4` | Tempo que `firing` permanece ativo. |
| `duel_min_charge` | `0.25` | Carga mínima para o disparo valer; abaixo disso é `fizzle`. |

### 7.6 Duelo no Godot

**Cena `Duel.tscn`:** reusa `World.tscn`, `Goku.tscn`, `KidBuu.tscn` e
`ImpactBurst.tscn`. Adiciona `KamehamehaBeam.tscn` (cilindro esticado com
material emissivo + partículas, duração ~0,8 s).

**Animação dos duelistas.** Só o Goku tem pose de carga/arremesso procedural
(`GokuController.StartCharging`/`PlayThrow`). O Kid Buu só tem idle, caminhada,
salto e overlays de guarda. Para não inventar um clipe novo:

- extrai-se o posicionamento procedural de ossos do `GokuController` para um
  helper compartilhado (`ChargePose`), parametrizado por lado/ângulos;
- o `KidBuuController` ganha poses procedurais próprias de carga e disparo,
  seguindo o mesmo helper, mantendo o estilo do personagem;
- o feixe do Buu sai do **brilho no peito** que ele já tem; o do Goku sai das
  mãos. O `KamehamehaBeam` recebe o ponto de origem como `Node3D` por duelista.

**Nós:**

- `DuelDirector`: dono do round, do placar e das transições.
- `Duelist` (Goku e Kid Buu): HP, carga exibida, estado e `Fire()`.
- `PoseDuelistController`: lê o `DuelPoseSource`, mapeia `slot` → duelista e
  dispara quando `fire_seq` muda.
- `CpuDuelistController`: IA simples — carrega, dispara ao atingir um limiar
  sorteado (0,55–0,95) e reage ao disparo do jogador com atraso.
- `DuelHud`: duas barras de HP, duas barras de carga, pips de round, avisos
  ("CARREGUE!", "PROCURE A CÂMERA").

**Regras (classe pura `DuelRules`, testável em C#):**

- HP máximo 100.
- Dano de um disparo: `10 + 40 · carga` (20 a 50 com a carga mínima de 0,25).
- Disparo abaixo da carga mínima (`fizzle`): 0 de dano, 1 s de cooldown.
- Cooldown de disparo: 0,6 s.
- Confronto: se os dois dispararem dentro de 0,2 s, compara as cargas; o maior
  causa `round((c_maior − c_menor) · 40)` de dano ao menor; empate zera o dano e
  ambos recuam.
- Round termina com HP ≤ 0 ou ao fim de 45 s (vence quem tiver mais HP; empate
  conta para os dois).
- **Melhor de 3 com encerramento antecipado:** o confronto acaba assim que um
  duelista chega a 2 vitórias.
- **Empate 2–2 após três rounds:** joga-se **um round extra de morte súbita**,
  que termina no primeiro dano causado; quem o causou vence o confronto.
- **Jogador fora do quadro continua vulnerável.** O feixe do oponente ainda
  acerta: sair do enquadramento não é esquiva. O ausente não carrega, não dispara
  e não pode ser alvo de slot, mas leva dano normalmente. Isso fecha a brecha de
  "fugir do quadro para empatar no tempo".
- Ao final, tela de vencedor e retorno ao menu do duelo.

**Fluxo do round:** `intro` → `countdown` (3 s, "CARREGUE!") → `fight` →
`ko`/`timeout` → `round_result` → próximo round ou `match_result`.

**Modos:**

- **CPU:** `PoseDuelistController` controla Goku com `slot: "center"`;
  `CpuDuelistController` controla Kid Buu. O jogador pode se mover livremente
  no quadro.
- **2 jogadores:** os dois `Duelist` usam `PoseDuelistController`; slot `left`
  → Goku, `right` → Kid Buu. Se um jogador sai do quadro, a barra dele mostra
  "PROCURE A CÂMERA", ele não carrega nem dispara, mas continua levando dano do
  oponente.

### 7.7 CLI, replay e depuração

- `--detector replay` passa a aceitar um replay de duelo. O schema do replay
  ganha **flags brutas por pessoa** (`hands_together`, `arms_extended`) em vez de
  estados finais; o replay alimenta o mesmo detector/tracker/histerese do modo
  real. Assim o teste de integração exercita a máquina de estados Python de
  verdade, não uma injeção de estado.
- A geometria recebe essas flags como se fossem o resultado da classificação dos
  keypoints: `hands_together` mapeia para a checagem de `charging` e
  `arms_extended` para a de `firing`. Carga, `fire_seq`, `fizzle` e slots são
  calculados pelo mesmo código do modo câmera.
- Novo replay `replays/kamehameha_duel.json` com dois tracks e uma sequência
  carga → disparo → confronto.
- Um modo de teclado **apenas para desenvolvimento** no duelo (tecla para
  carregar/disparar), atrás de flag, para depurar a cena sem câmera.

## 8. Testes e verificação

### Python

- Geometria: `charging`, `firing` e `idle` para poses sintéticas; casos de
  keypoints ausentes e pessoas de alturas diferentes.
- Máquina de estados: histerese de entrada/saída, acúmulo e decaimento de
  carga, incremento de `fire_seq` na borda, `firing` com hold, `fizzle` abaixo da
  carga mínima e carga acumulando durante a contagem.
- Slots: `single` escolhe o maior track; `left_right` respeita a metade e a
  zona morta; troca de lado.
- Protocolo v2: campos obrigatórios, clamps, `v1` preservado quando aplicável.
- Replay de duelo: as flags brutas passam por histerese e produzem a mesma
  sequência de `gesture`/`fire_seq` que o modo câmera.

### C#

- `PoseProtocol`/`DuelPoseSource`: parsing de v1 e v2, campos ausentes,
  `fire_seq` e slots inválidos.
- `DuelRules`: dano por carga, `fizzle` (sem carga mínima), confronto (maior,
  menor, empate), cooldown, fim de round por KO e por tempo, encerramento
  antecipado em 2 vitórias, morte súbita em 2–2 e dano a jogador fora do quadro.
- `GameCatalog`: ids únicos, cenas existentes, jogo habilitado.
- `GameSettings`: persistência do último jogo e do perfil de ROI por jogo.

### Integração

- `tests/duel_smoke_test.sh`: sobe o serviço em replay de duelo e a cena
  `Duel.tscn` em headless; verifica round, dano e tela de resultado.
- Testes existentes (`smoke_test`, `network_security_test`,
  `pose_service_test`) continuam verdes após a reestruturação.

### Critérios de aceite

- Genki Dama com comportamento idêntico ao atual.
- Duelo jogável de ponta a ponta nos dois modos com replay e com câmera real.
- Build com 0 avisos; todas as suítes verdes.
- README e docs atualizados com o seletor, o protocolo v2 e como calibrar o
  gesto.

## 9. Riscos e mitigações

| Risco | Mitigação |
|---|---|
| Gesto frontal confunde carga e disparo por causa da profundidade. | Geometria baseada em distâncias relativas; tela de tutorial com a pose; replay para calibrar; ajuste por configuração. |
| Histerese insuficiente deixa o gesto tremendo. | Frames de entrada/saída configuráveis e testes com sequências ruidosas. |
| Serviço a 12 Hz deixa a barra travada. | Interpolação local no Godot; `fire_seq` para eventos. |
| IDs de track trocam entre os dois jogadores. | Slot ancorado na metade da ROI, zona morta e histórico do track. |
| Movimentação de arquivos quebrar cenas/UIDs. | Commit isolado, `git mv` + reescrita de caminhos, suíte completa antes de seguir. |
| Animação de carga do Goku não casar com o gesto. | Reuso aceito nesta fase; ajuste de pose é polimento posterior. |
| Buu ficar sem animação de carga. | Poses procedurais via helper compartilhado; feixe sai do brilho no peito. |
| Jogador fugir do quadro para não perder. | Fora do quadro continua vulnerável; regra coberta por teste. |
| Serviço com configuração errada ao trocar de jogo. | `GameSelect` reinicia o serviço com os argumentos do jogo; perfil de ROI separado por jogo. |
| Licenciamento dos assets de DBZ. | Risco já conhecido do projeto; fora do escopo desta entrega, mas registrado. |

## 10. O que fica para o plano de implementação

- Ordem exata dos commits e arquivos de cada etapa.
- Assinaturas das classes e nomes finais dos nós.
- Conteúdo do tutorial de pose e textos da HUD.
- Valores iniciais de balanceamento além dos citados (ajustáveis em `@Export`).
- Procedimento de calibração da câmera/ROI para o duelo.

## 11. Evoluções documentadas

**Clássico (fase 2):**

- Gesto de defesa (braços cruzados) que reduz o dano.
- Confronto de feixes com animação de disputa e resultado mais elaborado.
- Aviso visual/sonoro de carga completa.

**Completo (fase 3):**

- Esquiva por inclinação do corpo.
- Atordoamento e janela de contra-ataque.
- Power-ups (Kaio-ken, transformação) com custo de carga.
- Modo torneio com múltiplos oponentes e ranking local.

Cada evolução é um novo incremento sobre o protocolo v2; nada acima exige mudar
o modelo de pose.
