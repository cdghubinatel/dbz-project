# Incrementos do Duelo: experiência, confronto de feixes e arcade

## 1. Intenção

O duelo já tem o laço principal (carga, disparo, dano, rounds, CPU/2P), mas a
experiência ainda é crua: o jogador não tem onde aprender o gesto, o disparo não
tem peso, e o modo arcade/totem não existe. Esta rodada entrega três frentes:

- **A. Experiência:** treino de gestos, aviso de carga completa e juice do
  disparo.
- **B. Confronto de feixes:** quando os dois disparam juntos, os feixes se
  encontram e disputam antes do resultado.
- **C. Arcade/totem:** modo atração, ranking do duelo, revanche rápida e
  torneio local de 4 ou 8 jogadores.

Defesa com braços cruzados e esquiva por inclinação ficam registradas no
`docs/roadmap.md` como próximos passos e **não** entram aqui.

## 2. Objetivos

- Um jogador novo consegue aprender carga e disparo sem perder uma partida.
- O disparo comunica força: carga cheia, impacto, hit-stop, tremor e dano.
- Dois disparos simultâneos viram uma cena de disputa, não só um número.
- O jogo se sustenta sozinho num totem: atração, ranking e torneio local.
- Tudo continua funcionando sem câmera (`DUEL_AUTOPLAY`, replay e teclado).

## 3. Não-objetivos e anti-objetivos

- Não mexer no modelo de pose, no tracker, nem na calibração de ROI.
- Não adicionar defesa, esquiva, atordoamento ou power-ups.
- Não criar áudio novo; o juice é visual nesta rodada.
- Não persistir o chaveamento do torneio entre execuções (uma sessão por
  torneio).
- Não permitir nomes digitados: jogadores são “JOGADOR 1..8”.
- Anti-objetivo: quebrar o Genki Dama ou o protocolo v1. Toda mudança no
  protocolo v2 é aditiva e o C# mantém fallback.

## 4. Restrições

- Godot 4.7 C#, .NET 8; cenas montadas em código onde já é o padrão.
- O protocolo v2 é aditivo: campos novos são opcionais no C#.
- O serviço Python continua sendo a única fonte de gesto.
- `DUEL_AUTOPLAY=1`, `DUEL_KEYS=1` e replay continuam válidos.
- Testes C# puros (NUnit) e Python (unittest) não podem depender de janela.
- Commit por incremento, com testes antes da implementação quando o
  comportamento for novo.

## 5. Abordagens consideradas

| Frente | Opções | Escolha e motivo |
|---|---|---|
| Treino | (a) cena nova `GestureTraining.tscn`; (b) modo dentro da `Duel.tscn` | **(a)**. Isola o treino das regras de round/IA e não arrisca o fluxo da partida. |
| Juice | (a) tweens e câmera no director; (b) framework novo de VFX | **(a)**. O efeito é curto e local; um framework seria custo sem retorno. |
| Confronto | (a) estado no `DuelFlow` com dano adiado; (b) animação no director com dano imediato | **(a)**. O HP cai depois da cena, que é o que dá tensão; as regras continuam puras e testáveis. |
| Atração | (a) contexto estático de lançamento; (b) variável de ambiente ou cena duplicada | **(a)**. `DUEL_AUTOPLAY` é global e vaza entre execuções; duplicar a cena duplica manutenção. |
| Ranking | (a) novo `DuelStats`/`DuelStatsCodec` focado em torneios; (b) reaproveitar `HighScoreEntry` | **(a)**. O formato atual é específico do Genki Dama e o ranking escolhido destaca torneios. |
| Torneio | (a) estado puro em memória + cena de bracket; (b) persistência em disco/JSON desde já | **(a)**. Uma sessão por torneio é suficiente; persistência pode vir depois. |

## 6. Desenho por incremento

### 6.1 Protocolo: flags do gesto (pré-requisito do treino)

`TrackView` já guarda `hands_together`/`arms_extended` para diagnóstico. Elas
passam a ser publicadas no payload v2:

```json
{"id":1,"slot":"center","gesture":"charging","charge":0.42,
 "fire_seq":0,"fire_charge":0.0,"hands_together":true,"arms_extended":false}
```

- `TrackView.to_payload` inclui os dois booleanos.
- `DuelPerson` ganha `HandsTogether`/`ArmsExtended` (`false` quando ausentes).
- Nenhuma mudança de versão; o Genki Dama ignora os campos.

### 6.2 Treino de gestos

**Cena:** `scenes/games/duel/GestureTraining.tscn` → `GestureTraining.cs`.

**Entrada:** botão “TREINO DE GESTO” no `DuelMenu`.

**Montagem:** mundo (`World.tscn`), câmera fixa, Goku parado, HUD em código
(fonte Bangers/Rajdhani) e `PosePreview` no canto. Sobe o serviço com
`--duel-slots single`, igual ao modo CPU, e usa `DuelPoseSource` com token de
sessão.

**Tela:**

```
TREINO DE GESTO
1. MÃOS JUNTAS NO QUADRIL       [✓/—]
2. ESTIQUE OS BRAÇOS            [✓/—]
Carga: 47%   Gestos: mãos✓ braços—

[preview da câmera]
```

- `hands_together` liga o item 1; `charge > 0` mostra a barra.
- `arms_extended` liga o item 2.
- Um disparo válido (`fire_seq` muda) marca “DISPARO! ✓” e, quando os dois
  itens já foram vistos, mostra “PRONTO! VOCÊ DOMINOU O KAMEHAMEHA”.
- Sem pessoa no slot `center`: “ENTRE NO ENQUADRAMENTO”.
- `ESC` volta ao `DuelMenu`. Não há HP, rounds nem dano.
- O treino não grava estatísticas.

### 6.3 Aviso de carga completa

- `DuelDirector.AssistText`: com `charge >= 0.98`, o texto vira
  “CARGA MÁXIMA — DISPARE!” e a cor fica dourada.
- `DuelHud`: a barra de carga daquele jogador pulsa (tween de `modulate`) ao
  cruzar o limiar; o pulso é cancelado ao disparar.
- `Duelist`: o orbe de carga pulsa no mesmo limiar.
- Sem áudio nesta rodada.

### 6.4 Juice do disparo

Tudo no `DuelDirector`/`Duelist`, sem nós novos de cena:

- **Hit-stop:** ao aplicar dano, `Engine.TimeScale = 0.05` por ~60 ms de tempo
  real (relógio via `Time.GetTicksMsec`, não `delta`), depois volta a 1.0.
- **Tremor de câmera:** `Camera3D.HOffset/VOffset` com amplitude proporcional à
  carga e decaimento em ~0,25 s.
- **Número de dano:** `Label3D` no peito do alvo, sobe e some em ~0,7 s.
- **Impacto:** o `ImpactBurst` existente continua; dispara junto do hit-stop.
- Autoplay e treino também se beneficiam, mas o hit-stop é limitado para não
  engasgar o headless.

### 6.5 Confronto de feixes

**Regras (`DuelFlow`):**

- Dois disparos dentro de `DuelRules.ClashWindowSeconds` deixam de aplicar dano
  imediatamente.
- O flow expõe um `ClashEvent`:
  ```
  ClashEvent(duelistA, duelistB, chargeA, chargeB, winnerId, damage, startedAt)
  ```
- `damage = DuelRules.ClashDamage(...)`; empate → `damage = 0`.
- O dano é aplicado em `Tick` quando `now - startedAt >= ClashSeconds` (0.9 s).
- Enquanto o confronto está pendente, novos disparos são ignorados.
- Se o confronto causar K.O., o fim de round acontece na resolução, não no
  início.
- `DuelFlow` ganha `TryTakeClash(out ClashEvent)` para o director consumir uma
  vez; o flow continua puro e testável.

**Visual (`KamehamehaBeam`):**

- Refatorar `Fire` para usar um helper que cria o feixe e devolve o `Node3D`.
- Novo `StartClash(fromA, fromB, chargeA, chargeB, winnerIsA, duration)`:
  - cria dois feixes até um ponto de encontro no meio;
  - o ponto desliza na direção do perdedor conforme a diferença de carga;
  - um orbe de energia pulsa no encontro, com luz e partículas;
  - ao fim, os feixes e o orbe somem.
- `DuelDirector` consome o `ClashEvent`, chama `StartClash` e deixa o flow
  aplicar o dano no tempo certo.

**Feedback imediato vs. feixes duplicados:** cada disparo continua tocando o
feixe curto na hora (sem atrasar o feedback normal). Quando o confronto começa,
`KamehamehaBeam.Clear()` remove os feixes curtos ainda vivos e `StartClash`
cria os dois feixes mantidos. Enquanto `DuelFlow.ClashPending` for verdadeiro,
o director não consome novos disparos (os inputs pendentes são descartados),
evitando tiros fantasma durante a cena.

**Timeout durante o confronto:** o confronto tem precedência. `Tick` resolve o
confronto pendente antes de checar o tempo de round; o timeout usa o HP depois
do confronto. Se o confronto causar K.O., o round termina por K.O., não por
tempo.

### 6.6 Modo atração

- `DuelMenu` mede inatividade (sem tecla/clique) por **20 s**.
- Ao estourar: `DuelLaunch.StartAttract()` (contexto estático) e abre
  `Duel.tscn`.
- No modo atração, `DuelDirector` usa dois `CpuDuelistInput` e **não** sobe o
  serviço de pose. Exibe um overlay “MODO ATRAÇÃO — PRESSIONE QUALQUER TECLA”.
- Quando a partida de atração chega ao resultado, ela **não congela**: mostra o
  resultado por ~2 s e recomeça outra luta CPU × CPU automaticamente. Qualquer
  tecla/clique volta ao `DuelMenu`.
- Um guard de ~0,5 s evita que a mesma tecla que iniciou o modo o encerre.
- O timer de inatividade reinicia sempre que o menu ganha foco.

### 6.7 Ranking e revanche

**`DuelStats` (puro) + `DuelStatsCodec`:**

```
TournamentsCompleted, TournamentMatches, BestCharge
```

- Persistido em `user://duel_stats.json`.
- **Semântica escolhida: foco em torneios.**
  - Partidas casuais (CPU ou 2P) **não** contam.
  - Atração não conta.
  - `TournamentsCompleted` incrementa quando qualquer torneio chega ao campeão.
  - `TournamentMatches` conta cada luta disputada dentro de torneios.
  - `BestCharge` é a maior carga de um disparo válido feito por input humano
    **em partidas de torneio**.
- `DuelMenu` mostra um resumo enxuto (“TORNEIOS 2 // LUTAS 9 // MELHOR CARGA
  96%”).
- Tela de resultado de torneio mostra o resumo; casual mantém o resultado atual.

**Revanche:**

- Na tela de resultado, `ENTER` reinicia o duelo com o mesmo modo e contexto.
- Sem input, o timer atual (3,5 s) continua voltando ao menu/bracket.
- Em atração e torneio a revanche não aparece; cada um tem seu fluxo.

### 6.8 Torneio local

**Estado (`TournamentState`, puro):**

- Criado com 4 ou 8 jogadores: `JOGADOR 1..N`.
- Chave sequencial simples (1×2, 3×4, ...), avançando até a final.
- `CurrentMatch`, `Advance(winner)`, `IsComplete`, `Champion`.
- Sem persistência: fechar o jogo encerra o torneio.
- Testes cobrem 4 e 8 jogadores, virada de round, campeão e empate não
  permitido (o duelo sempre tem vencedor; morte súbita decide empate).

**Cena `TournamentBracket.tscn` → `TournamentBracket.cs`:**

- Sem torneio ativo: botões “4 JOGADORES” e “8 JOGADORES”.
- Com torneio: mostra as partidas, destaca a atual e o botão “COMEÇAR LUTA”.
- Ao começar: `DuelLaunch.StartTournament(playerA, playerB)`, modo 2P, e abre
  `Duel.tscn`.
- Ao voltar do duelo: registra o vencedor e avança; se acabou, mostra o campeão
  e um botão “NOVO TORNEIO”.
- `ESC` volta ao `DuelMenu`.
- A navegação é por teclado/clique, como os outros menus.

**Contexto entre cenas:**

- `DuelLaunch` (estático) guarda **só o contexto da partida atual**:
  `Mode` (`casual`, `attract`, `tournament`), `PlayerALabel`, `PlayerBLabel`,
  `ReturnScene`. O director copia esses valores no `_Ready` e chama
  `DuelLaunch.Clear()` em seguida, para nada vazar para a próxima partida.
- `TournamentRuntime` (estático, separado) guarda o torneio em andamento:
  `Active` (`TournamentState`), `PendingWinner` e `PendingWinnerIndex`.
  Ele sobrevive ao ida-e-volta entre bracket e duelo e só é limpo quando o
  torneio termina ou o jogador sai do bracket.
- O bracket distingue “aberto do zero” de “voltando de uma luta” por
  `TournamentRuntime.Active != null`; se houver `PendingWinner`, consome e
  avança antes de desenhar.

**Integração com o duelo:**

- `DuelDirector.BuildInputs`: atração → CPUs; torneio → 2P por pose; casual →
  comportamento atual.
- Etiquetas 3D, rótulos de HP da HUD, textos de assistência e resultado usam os
  nomes do contexto. Casual mantém “GOKU”/“KID BUU”.
- `MatchResult`: torneio → grava o vencedor em `TournamentRuntime.PendingWinner`
  e vai para o bracket após 2,5 s; atração → recomeça outra luta após ~2 s (ou
  menu no primeiro input); casual → menu/revanche.

## 7. Compatibilidade

- Protocolo v2 aditivo: `hands_together`/`arms_extended` novos; leitores
  antigos ignoram.
- Nenhum campo existente muda de significado.
- O Genki Dama e o replay continuam idênticos.
- `DuelLaunch` é estático e resetado ao entrar/sair de cada modo para não vazar
  contexto entre partidas.

## 8. Testes

**C# puro:**

- `DuelFlow`: confronto adia o dano, resolve no tempo, empate não dá dano,
  disparo novo durante o confronto é ignorado, K.O. no fim do confronto.
- `TournamentState`: 4 e 8 jogadores, avanço, campeão, sequência de partidas.
- `DuelStatsCodec`: round-trip, campos ausentes, versão futura.
- `DuelStats`: só torneio registra; casual/atração não alteram nada; melhor
  carga só sobe com disparo válido humano em torneio.
- `DuelPoseProtocol`: flags novas, ausência → `false`.
- `PoseDuelistInput`: inalterado, mas a suíte continua verde.

**Python:**

- Payload inclui `hands_together`/`arms_extended`.
- Testes existentes de protocolo/tracker/serviço continuam verdes.

**Smoke/headless:**

- `tests/duel_smoke_test.sh` continua passando (autoplay).
- Um smoke novo do treino (`tests/duel_training_smoke_test.sh`) sobe o serviço
  Python em replay como processo irmão, com `--duel-slots single` e o mesmo
  `DUEL_SESSION_TOKEN`, igual ao `pose_service_e2e_test.sh`. A cena não ganha
  caminho de replay próprio.
- Torneio: teste puro do estado; a cena é validada por build + execução curta
  headless.

## 9. Ordem de implementação

1. Protocolo com flags + parser C# + testes.
2. Treino de gestos + entrada no menu.
3. Aviso de carga completa + juice.
4. Confronto de feixes (flow → beam → director).
5. `DuelLaunch` + modo atração + revanche.
6. `DuelStats` + ranking no menu/resultado.
7. `TournamentState` + bracket + integração no duelo.

Cada passo termina com testes verdes e um commit próprio.

## 10. Deixado para o builder

- Textos exatos do treino, cores e posições finais do HUD.
- Amplitude/duração exatas do tremor e do hit-stop (valores iniciais: 0,06 s e
  0,25 s).
- Layout do bracket (cards, colunas) dentro da linguagem visual existente.
- Formato exato do JSON de estatísticas, desde que coberto pelo codec.
- Se o treino deve ter um Goku animado ou apenas um modelo parado.

## 11. Futuro (fora desta rodada)

- Defesa com braços cruzados.
- Esquiva por inclinação.
- Torneio persistente/online, atordoamento, power-ups, novos personagens e
  áudio dedicado.
