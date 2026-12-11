# Duelo Kamehameha

Jogo 1x1 do projeto DBZ. Você carrega o ki e dispara contra o Kid Buu — ou
desafia outra pessoa no mesmo enquadramento.

A trilha de fundo é a mesma do Genki Dama (`dbz_soundtrack.mp3`, em loop).

## Modos

| Modo | Entrada | Como funciona |
| --- | --- | --- |
| **Humano × CPU** | Um jogador (`slot: center`) | Você controla Goku; o Kid Buu carrega e dispara por IA. |
| **2 jogadores** | Dois jogadores (`slot: left/right`) | Goku à esquerda, Kid Buu à direita. Cada um no seu lado do quadro. |
| **Treino de gesto** | Um jogador (`slot: center`) | Sem HP nem rounds: valida carga e disparo com checklist ao vivo. |
| **Torneio local** | 4 ou 8 jogadores, 2 por luta | Chave de eliminação; o vencedor avança até a final. |
| **Atração** | CPU × CPU | Depois de 20 s parado no menu; qualquer tecla volta ao menu. |

O modo fica salvo em `user://settings.cfg` (`[games] duel_mode`).

## Gestos

- **Carga:** mãos na altura do quadril — juntas ou nas laterais — com os
  cotovelos dobrados.
- **Disparo:** braços estendidos à frente (mesmo apontando para a câmera) ou
  abertos para os lados, na altura do peito, com os cotovelos retos. As mãos
  podem estar juntas ou separadas. Também vale levantar as duas mãos acima dos
  ombros e afastá-las. Se as mãos estiverem acima da cabeça e **juntas**, basta
  um dos cotovelos aparecer reto na câmera — o outro pode parecer dobrado por
  oclusão.

A carga sobe enquanto você mantém a pose (2 s para 100%) e decai ao soltar. O
serviço publica `slot`, `gesture`, `charge`, `fire_seq` e `fire_charge`; o Godot
reage à mudança de `fire_seq`, comparando por `(id, fire_seq)`, e usa
`fire_charge` para não perder a força do disparo em câmeras lentas.

Disparo com menos de **25%** de carga vira **fizzle**: nenhum dano e 1 s de
recuperação. A HUD mostra "FIZZLE!".

## Feedback visual

- Orbe de carga cresce no ponto de disparo; o Goku entra na animação de carga e o
  Kid Buu assume uma pose procedural de braços recolhidos.
- O Goku acompanha o estado do gesto: ao carregar, para a animação ereto com as
  mãos no quadril; ao disparar, empurra os dois braços à frente na altura do
  peito (Kamehameha), segura a pose por um instante e volta para a pose parada.
  A rotação do corpo é calculada a partir da orientação global, então ele
  continua de frente para o Buu (e para a câmera) durante o arremesso.
- **Carga máxima:** acima de 98% a barra e o orbe pulsam e a assistência vira
  “CARGA MÁXIMA — DISPARE!”.
- **Impacto:** hit-stop curto, tremor de câmera decaindo e número de dano subindo
  no alvo.
- O feixe tem núcleo e halo aditivo, partículas, luz e clarão na origem, ~0,8 s,
  com espessura pela carga.
- Cada personagem tem uma etiqueta flutuante (P1/VOCÊ, P2/CPU) para identificar
  quem é quem no enquadramento.
- O painel **CÂMERA DE POSE** mostra a imagem real da câmera (JPEG servido por
  `GET /preview.jpg` no serviço local) com as caixas de P1/P2 desenhadas por cima.
- Um assistente na base da tela mostra o estado de cada jogador: "MÃOS JUNTAS NO
  QUADRIL", "CARREGANDO 47%", "ESTIQUE OS BRAÇOS PARA DISPARAR!" ou "ENTRE NO
  ENQUADRAMENTO".
- Durante a contagem a HUD mostra o tutorial dos gestos; no fim, a tela de
  resultado distingue K.O., tempo e morte súbita.

## Regras

- HP 100 por lutador.
- Dano: `10 + 40 × carga` (20 a 50 com a carga mínima).
- Cooldown de 0,6 s entre disparos.
- Se os dois dispararem dentro de 0,2 s, é confronto: os feixes se encontram e
  disputam por ~0,9 s; o dano `10 + 30 × (maior − menor)` só é aplicado no fim,
  e empate não causa dano. O tempo do round espera o confronto resolver. Na
  tela, o ponto de encontro começa no centro e desliza na direção de quem tem
  mais carga, com tremor que diminui até o resultado.
- A CPU carrega mais devagar que um confronto reativo: ela dispara a cada ~2 s,
  dando tempo para o jogador completar a carga e o gesto.
- Um disparo feito durante a contagem vale no primeiro frame da luta; o da tela
  de resultado é descartado no início da contagem seguinte.
- Round de 45 s; sem K.O., vence quem tiver mais HP. Empate conta para os dois.
- Melhor de 3, encerrando em 2 vitórias. Um 2–2 vai para **morte súbita**: o
  primeiro dano vence.
- Jogador fora do quadro continua vulnerável, não carrega e não dispara.

## Calibração da câmera

O duelo usa `config/pose/duel.json`, copiado para `user://pose/duel.json` na
primeira execução. Calibre a ROI enquadrando as duas pessoas (modo 2P) ou o
jogador (CPU). A divisão esquerda/direita usa o **centro da ROI**, com zona
morta de 3% para o lado não trocar quando alguém fica no meio.

O duelo sobe o serviço com:

```bash
--duel-slots single     # Humano × CPU
--duel-slots left_right # 2 jogadores
```

## Início da partida

O duelo **não começa** até o serviço de pose entregar um frame `ok` com os
jogadores necessários detectados: um no modo CPU, dois no modo 2 jogadores. Até
lá a HUD mostra `AGUARDANDO CÂMERA...`. Isso evita o Buu atacar enquanto a câmera
ainda está subindo ou enquanto ninguém entrou no enquadramento.
`DUEL_AUTOPLAY=1` e o teclado de desenvolvimento dispensam a espera.

## Taxa da câmera

O preview é atualizado a até **24 fps** (JPEG 320 px, qualidade 60) e o serviço
tenta capturar em `fps: 24`. A taxa real de inferência depende do backend:

- **CPU**: RTMPose costuma ficar entre **2 e 4 fps**.
- **GPU (CUDA)**: o duelo usa `pose_device: "cuda"`.

O painel mostra `CÂMERA DE POSE // OK // 24.0 fps` e fica laranja abaixo de
5 fps. Se a GPU não estiver disponível, o serviço cai automaticamente para CPU.

Instalação opcional da GPU no venv:

```bash
uv pip install --python .venv/bin/python onnxruntime-gpu \
  nvidia-cublas nvidia-cudnn-cu13 nvidia-curand nvidia-cufft \
  nvidia-cusparse nvidia-cusolver nvidia-cuda-runtime
```

O `PoseServiceManager` adiciona as bibliotecas NVIDIA do venv ao
`LD_LIBRARY_PATH`, e `tools/run_pose_service.py` também as pré-carrega.

Por isso o duelo usa histerese curta (`duel_gesture_on_frames: 1`) — com 3
frames a 2 fps seriam 1,5 s para o gesto contar.

## Teclas de desenvolvimento

Sem câmera, `DUEL_KEYS=1` troca a entrada do jogador A pelo teclado:

- **C** carrega;
- **F** dispara (vira fizzle abaixo de 25%).

É uma ferramenta de depuração, não o modo de operação.

## Treino de gesto

O botão **TREINO DE GESTO** no menu do duelo abre uma cena sem HP, rounds ou IA.
Ela mostra a câmera, as flags `hands_together`/`arms_extended` ao vivo e o
progresso: mãos no quadril → carga; braços esticados → disparo. Ao completar os dois, aparece
“PRONTO! VOCÊ DOMINOU O KAMEHAMEHA”. `ESC` volta ao menu.

O smoke `tests/duel_training_smoke_test.sh` exercita a cena com o serviço em
replay, sem câmera.

## Diagnóstico do gesto

O serviço loga cada **transição** de gesto por track, com as flags brutas que a
produziram:

```
[pose] gesto id=1 hands=0 arms=1 gesture=firing charge=1.00 fire_seq=1
```

`hands=1` é a pose de carga e `arms=1` a de disparo. Se o gesto não mudar para
`firing` quando você estica os braços, esse log mostra qual flag o detector não
reconheceu.

### Painel ao vivo

O treino mostra duas linhas extras no canto esquerdo:

- `DIAG:` — escala do tronco (fração do frame), origem da escala (`quadril`,
  `fallback` ou `—`), keypoints visíveis, confiança do track, FPS e id. A segunda
  linha traz a confiança bruta dos punhos e quadris, o ângulo dos cotovelos e o
  gesto atual. Valores suspeitos (tronco muito pequeno, punho com confiança
  abaixo de `0.5` ou cotovelo de carga acima de 140°) deixam o texto laranja.
- `GRAVANDO` — indica que a sessão está sendo gravada, ou avisa quando a
  gravação encheu ou falhou.

Se o serviço for antigo, aparece `sem telemetria`; se for replay, `sem geometria
(replay)`. Nesses casos o treino continua funcionando só com as flags.

### Gravação de landmarks

Ao abrir o treino com o serviço interno, o jogo grava automaticamente
`user://pose/landmarks-AAAAMMDD-HHMMSS.jsonl` (no Linux, dentro de
`~/.local/share/godot/app_userdata/DBZ Project/pose/`). O arquivo tem uma linha
de cabeçalho com a configuração e uma linha por frame com caixas, keypoints
normalizados, scores e o estado dos tracks. **Não há imagens**, só coordenadas e
scores. Cada sessão para em 20 MB; ao atingir o limite, a gravação fecha e o
treino segue.

A flag `--record-landmarks CAMINHO` do serviço é transiente: ela vale para a
execução atual e não é salva no JSON de configuração. Para gerar uma fixture de
regressão a partir de uma gravação:

```bash
PYTHONPATH=tools .venv/bin/python -m pose_service.landmarks_fixture \
  --input ~/.local/share/godot/app_userdata/"DBZ Project"/pose/landmarks-20261210-143000.jsonl \
  --output fixture.json
```

## Arcade e torneio

- **Atração:** o `DuelMenu` fica 20 s sem input e abre uma luta CPU × CPU com
  “MODO ATRAÇÃO”. Ao terminar, outra luta começa sozinha após ~2 s; qualquer
  tecla ou clique volta ao menu.
- **Ranking:** focado em torneios. O menu mostra torneios concluídos, lutas de
  torneio e melhor carga de um disparo válido. Partidas casuais e atração não
  contam. Persistido em `user://duel_stats.json`.
- **Revanche:** no resultado casual, `ENTER` reinicia a partida; sem input, o
  jogo volta ao menu após 3,5 s.
- **Torneio local:** escolha 4 ou 8 jogadores. A chave mostra as partidas,
  destaca a próxima e abre o duelo 2P com os nomes “JOGADOR N” nas etiquetas,
  HP e resultado. O vencedor avança; ao final, o campeão é exibido e o ranking
  registra a conclusão.

## Replay e autoplay

Sem câmera, o serviço em replay exercita o caminho completo:

```bash
PYTHONPATH=tools python3 tools/run_pose_service.py \
  --source none --detector replay --replay replays/kamehameha_duel.json \
  --duel-slots left_right --fps 30 --duration 10 --dry-run --no-control
```

Para validar a cena do duelo sem câmera (CPU contra CPU):

```bash
DUEL_AUTOPLAY=1 "$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" \
  --headless --path . scenes/games/duel/Duel.tscn --quit-after 6000
```

Um replay externo precisa usar o **mesmo token de sessão** do jogo
(`DUEL_SESSION_TOKEN`); sem ele, os pacotes são ignorados. Nunca rode o replay
contínuo enquanto o jogo estiver aberto: a porta 5005 é compartilhada.

O script `tests/duel_smoke_test.sh` faz exatamente isso e verifica round, dano e
resultado.

## Evoluções documentadas

**Clássico:** confronto de feixes com animação de disputa.

**Completo:** atordoamento, power-ups (Kaio-ken) e modo torneio com ranking
local.

**Fora de escopo:** defesa com braços cruzados e esquiva por inclinação. A pose
de defesa conflita com carregar e disparar ao mesmo tempo.
