# DBZ Project

Jogo de fã de Dragon Ball Z feito em **Godot 4.7 (C#)**, com dois modos:
**Genki Dama** e **Duelo Kamehameha**.

- 🌐 **Página de download:** <https://cdghubinatel.github.io/dbz-project/>
- 📦 **Releases:** <https://github.com/cdghubinatel/dbz-project/releases>
- 💻 **Código-fonte:** este repositório

## Sumário

- [Requisitos](#requisitos)
- [Opção 1 — Jogar a versão compilada](#opção-1--jogar-a-versão-compilada)
- [Opção 2 — Executar o projeto no Godot](#opção-2--executar-o-projeto-no-godot)
- [Jogos](#jogos)
- [Controles](#controles)
- [Serviço de pose (câmera)](#serviço-de-pose-câmera)
- [Solução de problemas](#solução-de-problemas)

## Requisitos

| Para… | Você precisa de |
| --- | --- |
| Jogar o build compilado | Nada além do sistema — o runtime .NET vai dentro do pacote. Para a câmera: Python 3 e internet na primeira execução. |
| Rodar pelo Godot | **Godot 4.7.2 Mono (C#)** e **.NET SDK 8.0+** (o SDK 10 também funciona). |
| Usar a câmera no Godot | Python 3.10+; as dependências do serviço de pose são instaladas por um script. |

## Opção 1 — Jogar a versão compilada

Baixe pela [página do projeto](https://cdghubinatel.github.io/dbz-project/) ou direto na
[release mais recente](https://github.com/cdghubinatel/dbz-project/releases/latest).
Não é preciso instalar Godot nem .NET.

### Linux (x86_64)

```bash
# baixe GenkiDama-linux_x86_64.tar.gz e extraia
mkdir -p GenkiDama
tar -xzf GenkiDama-linux_x86_64.tar.gz -C GenkiDama
cd GenkiDama
./GenkiDama
```

Mantenha o executável `GenkiDama` e a pasta `data_DBZ Project_linuxbsd_x86_64/` juntos.
O PCK já está embutido no executável, então renomear/mover o binário não quebra o
jogo — mas a pasta de dados precisa continuar ao lado dele.

### Windows (x64)

1. Baixe `GenkiDama-win64.zip` e extraia.
2. Execute `GenkiDama.exe`.
3. Se o SmartScreen aparecer, clique em **Mais informações → Executar assim mesmo**
   (o build não é assinado).

### macOS (Apple Silicon)

1. Baixe `GenkiDama-macos_arm64.zip` e extraia.
2. Abra `GenkiDama.app`.
3. Na primeira vez o Gatekeeper pode bloquear. Clique com o botão direito no app →
   **Abrir**, ou remova a quarentena:

```bash
xattr -dr com.apple.quarantine GenkiDama.app
```

### Câmera no build compilado

O pacote já inclui o serviço de pose (`tools/` + `pose_service.sh`/`pose_service.bat`).
Na primeira vez que a câmera for usada, o jogo executa o serviço, que cria o `.venv`
e instala as dependências automaticamente. Isso **requer Python 3 e internet** e pode
levar alguns minutos; as execuções seguintes são imediatas.

- Não rode um segundo serviço de pose manualmente: o jogo sobe o dele nas portas
  corretas (UDP `5005`, API de controle `5006`/`5007`).
- Os modelos de pose são baixados para `~/.cache/rtmlib` na primeira execução.
- Configurações e calibração ficam em `user://` (no Linux,
  `~/.local/share/godot/app_userdata/DBZ Project/`).

## Opção 2 — Executar o projeto no Godot

1. Instale o **Godot 4.7.2 Mono** ([download](https://godotengine.org/download/archive/4.7.2-stable/))
   e o **.NET SDK 8+** ([download](https://dotnet.microsoft.com/download)).
2. Clone o repositório e abra a pasta no Godot (**Import**).
3. Pressione **F5**. A cena inicial é o seletor de jogos (`GameSelect`).

Pelo terminal:

```bash
dotnet build "DBZ Project.sln"
"$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" --path .
```

Testes:

```bash
dotnet test "DBZ Project.sln"
```

### Câmera rodando pelo Godot

Crie o ambiente Python uma vez:

```bash
python3 tools/setup_pose_env.py
```

Depois disso, o jogo inicia o serviço de pose automaticamente ao entrar em um modo
com câmera (ele usa `.venv/bin/python` quando existe). Para rodar o serviço
separadamente:

```bash
.venv/bin/python tools/run_pose_service.py \
  --source camera --camera-index 0 \
  --detector pose --pose-mode lightweight --pose-device cpu
```

Detalhes de configuração, calibração de ROI, replay sem câmera e portas estão em
[Serviço de pose (câmera)](#serviço-de-pose-câmera).

## Jogos

| Jogo | Descrição |
| --- | --- |
| **Genki Dama** | Reúna o ki da plateia e detenha o Kid Buu. |
| **Duelo Kamehameha** | 1x1 por gesto: carregue e dispare. Humano × CPU ou 2 jogadores. Guia em `docs/duel.md`. |

## Seletor de jogos

A cena inicial é `scenes/shell/GameSelect.tscn`, apresentada como um **terminal
de missões**. Ela lê o `GameCatalog` (`scripts/shared/game/GameCatalog.cs`) e
monta a lista de jogos habilitados; o último jogo fica salvo em
`user://settings.cfg`.

- O topo traz a identificação da biblioteca e a contagem de jogos disponíveis.
- A lista de cards tem rolagem e o foco do teclado mantém o card visível.
- O dossiê lateral acompanha o foco: nome, descrição completa, emblema, acento
  e chips de características do jogo.
- Emblemas e painéis são desenhados em código, sem imagens novas; as sete
  Esferas do Dragão ficam acesas no rodapé.
- `↑`/`↓` percorrem a lista, `Enter` abre a missão e `Q` sai. Passar o mouse
  sobre um card também move o foco.

Jogos novos aparecem automaticamente com um dossiê genérico; para ganhar
emblema, acento e chips próprios, basta uma entrada no mapa de
`GameSelectPreview`. Para adicionar um jogo:

1. uma entrada em `GameCatalog.All` com `Id`, `Title`, `Description`,
   `ScenePath`, `Enabled` e `PoseConfigPath`;
2. a cena de entrada do jogo;
3. um arquivo de configuração em `config/pose/<id>.json`.

Se um id estiver duplicado, uma cena não existir ou nenhum jogo estiver
habilitado, o shell registra o problema e simplesmente não mostra o card
inválido.

## Menu do Genki Dama

O jogo abre no **menu do Genki Dama** (`scenes/games/genki-dama/MainMenu.tscn`), uma tela inspirada no visual de scouter, nas Esferas do Dragão e na aura de ki de DBZ. A cena é montada em código e inclui:

- Fundo da Kame House com grade de scouter, linhas de velocidade, brasas de ki e vinheta.
- Uma **Genki Dama animada** com núcleo em gradiente, aura pulsante, raios, anéis de energia e partículas orbitando.
- Título estilizado com a fonte *Bangers*, subtítulo, missão atual e poder de luta `9.999`.
- As **sete Esferas do Dragão** acesas no rodapé.
- Botões animados por foco/teclado: **Iniciar Batalha**, **Como Jogar**, **Configurações**, **Créditos**, **Sair** e **Voltar aos Jogos**.
- Modais de briefing e créditos com a mesma linguagem visual angular do HUD.
- Trilha sonora com fade-in e transição em fade para a cena da batalha.

### Navegação do menu

| Tecla | Ação |
| --- | --- |
| `↑` / `↓` | Navega entre as opções |
| `Enter` / `Espaço` | Confirma a opção selecionada |
| `Esc` | Fecha a janela aberta ou volta ao menu |
| `Q` | Sai do jogo |
| Mouse | Passar o cursor foca o botão; clique confirma |

## Menu do Duelo

O **Duelo Kamehameha** abre em `scenes/games/duel/DuelMenu.tscn`, um **briefing
de combate** com o mesmo vocabulário visual do seletor:

- Faixa de energia do Kamehameha ao fundo, sem a orbe do Genki Dama.
- Lista de modos com emblema e acento próprios: **Humano × CPU**, **2
  Jogadores**, **Treino de Gesto**, **Torneio Local** e **Voltar aos Jogos**.
- Ficha **Goku × Kid Buu** à direita, atualizada pelo foco, com descrição e
  tags do modo.
- Recordes do duelo na ficha: torneios concluídos, lutas de torneio e melhor
  carga, com `—` quando ainda não há registro.
- Topo com a melhor carga e rodapé com atalhos e as sete Esferas.

`↑`/`↓` percorrem os modos, `Enter` confirma, `Esc` volta ao seletor e o mouse
foca os cards. Após **20 s** sem interação, o menu inicia automaticamente a
atração do Duelo. Só **Humano × CPU** e **2 Jogadores** gravam `DuelMode`; as
demais opções apenas abrem suas cenas.

## Controles

### Menus

| Tecla / ação | Ação |
| --- | --- |
| `↑` / `↓` | Navega entre os cards e opções |
| `Enter` / `Espaço` | Confirma a opção selecionada |
| `Esc` | Fecha a janela aberta ou volta ao menu anterior |
| `Q` | Sai do jogo |
| Mouse | Passar o cursor foca; clique confirma |

### Partida

| Tecla | Ação |
| --- | --- |
| `+` / `=` / `KP +` | Adiciona uma pessoa com a mão levantada |
| `-` / `KP -` | Remove uma pessoa |
| `R` | Reseta a contagem e a energia |
| `Esc` | Volta ao menu principal |
| `F5` | Reinicia a batalha do começo |

Nos modos com câmera, levante as mãos na frente dela em vez de usar o teclado.

## Serviço de pose (câmera)

O jogo não abre a câmera nem executa inferência. Ele consome um serviço local
que publica o protocolo descrito em [`docs/pose-protocol.md`](docs/pose-protocol.md)
via UDP em `127.0.0.1:5005`.

O harness do serviço já está em `tools/pose_service/` e implementa:

- captura de câmera ou vídeo (OpenCV opcional);
- detector de pose RTMPose/RTMDet via `rtmlib` (Apache-2.0, ONNX Runtime em CPU);
- ROI de participação;
- filtros de confiança e altura mínima;
- associação de pessoas entre frames (IoU);
- confirmação após N acertos e expiração após N falhas;
- histerese separada para “mãos levantadas” e “mãos abaixadas”;
- publicação do JSON com `detected`, `raised`, `status`, `fps` e `people`;
- preview opcional com ROI e caixas;
- API HTTP local para o menu escolher a câmera e calibrar a área.

O detector `replay` continua disponível para exercitar todo o caminho sem
câmera:

```bash
# terminal 1 — replay contínuo com 30 pessoas e ~80% de mãos levantadas
.venv/bin/python tools/run_pose_service.py \
  --source none \
  --detector replay \
  --replay replays/participation_ready.json \
  --fps 12

# terminal 2 — jogo consumindo o serviço
"$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" \
  --path . scenes/games/genki-dama/MainCamera.tscn
```

Com a câmera e o modelo completo:

```bash
.venv/bin/python tools/run_pose_service.py \
  --source camera \
  --camera-index 0 \
  --detector pose \
  --pose-mode lightweight \
  --pose-device cpu
```

O modo `lightweight` usa YOLOX-tiny + RTMPose-s e é o ponto de partida para
totens sem GPU dedicada. `balanced` e `performance` aumentam a precisão ao custo
de CPU. Os modelos são baixados para `~/.cache/rtmlib` na primeira execução.

Para usar a câmera, crie o ambiente Python do projeto:

```bash
python3 tools/setup_pose_env.py
source .venv/bin/activate
```

O script cria `.venv`, instala OpenCV contrib, ONNX Runtime e rtmlib e verifica
se `cv2.dnn` carrega. No Windows:

```powershell
py tools\setup_pose_env.py
.venv\Scripts\python tools\run_pose_service.py --source camera --detector pose --preview
```

Manual, sem o script (o rtmlib precisa de `--no-deps`):

```bash
uv venv .venv
uv pip install --python .venv/bin/python -r requirements.txt
uv pip install --python .venv/bin/python --no-deps rtmlib
```

Sem `uv`, use `python3 -m venv .venv` e `.venv/bin/pip` nos mesmos comandos.
Não instale `opencv-python`: ele conflita com `opencv-contrib-python` e remove
`cv2.dnn`, que o rtmlib usa.

Com o ambiente ativo, câmera, OpenCV, rtmlib e ONNX Runtime ficam disponíveis:

```bash
python tools/run_pose_service.py --source camera --camera-index 0 --detector pose --preview
```

Ou execute direto pelo interpretador do ambiente, sem ativar:

```bash
.venv/bin/python tools/run_pose_service.py --source camera --camera-index 0 --detector pose --preview
```

O detector `null` abre a câmera e mostra a ROI sem inferência; ele continua útil
para enquadrar e validar a captura.

### Câmera e área pelo menu do jogo

Com o serviço rodando, a tela **CONFIGURAÇÕES** do menu mostra a seção
**CÂMERA**:

- lista as câmeras detectadas e permite trocar a ativa;
- mostra o estado do serviço, pessoas detectadas e mãos levantadas;
- mostra a ROI atual em porcentagem;
- abre a janela de calibração da área de participação.

A ponte é uma API HTTP local em `127.0.0.1:5006`. O serviço a inicia por padrão;
use `--no-control` para desativar ou `--control-port` para mudar a porta. Câmera
e ROI escolhidas pelo menu são salvas no arquivo de configuração padrão do
serviço e reaproveitadas na próxima execução.

### Calibração da ROI

O protocolo do serviço está documentado em `docs/pose-protocol.md`. A versão 2 acrescenta
`slot`, `gesture`, `charge` e `fire_seq` por pessoa para o duelo; o Genki Dama continua
lendo os mesmos campos e aceita v1 e v2.

Pelo menu do jogo (recomendado), use **CALIBRAR ÁREA**. A janela abre no processo
do serviço, usando a câmera ativa.

Sem o jogo, a ferramenta standalone continua disponível:

```bash
.venv/bin/python tools/calibrate_roi.py \
  --source camera \
  --camera-index 0 \
  --config ~/.config/genki-dama/pose_service.json
```

Arraste o retângulo sobre a área de participação, pressione `Enter` para salvar
e `Esc` para cancelar. A ROI é normalizada (0..1), então continua válida se a
resolução da câmera mudar.

### Configuração

Os padrões ficam em `tools/pose_service/config.example.json`. Cada jogo tem o
seu arquivo em `config/pose/<jogo>.json`; na primeira execução, o jogo copia o
padrão para `user://pose/<jogo>.json` e o serviço passa a usar essa cópia, para
que a calibração de ROI de um jogo não afete o outro. Nas execuções seguintes,
campos novos do padrão são mesclados na cópia sem sobrescrever os valores já
salvos; apagar `user://pose/<jogo>.json` restaura o padrão do zero. Sem `--config`, o serviço
carrega e salva em `~/.config/genki-dama/pose_service.json` no Linux ou
`%APPDATA%\genki-dama\pose_service.json` no Windows. A variável
`GENKI_POSE_CONFIG` sobrescreve esse caminho. Também é possível passar tudo por
linha de comando:

```bash
.venv/bin/python tools/run_pose_service.py \
  --source camera \
  --camera-index 0 \
  --detector pose \
  --pose-mode lightweight \
  --pose-device cpu \
  --keypoint-threshold 0.30 \
  --hand-margin 0.08 \
  --fps 12 \
  --roi 0.08,0.10,0.84,0.85 \
  --min-box-height 0.06 \
  --track-min-hits 3 \
  --raised-on 3 \
  --raised-off 5
```

`--print-config` mostra a configuração efetiva; `--save-config ARQUIVO` grava;
`--dry-run` processa sem enviar UDP; `--preview` abre a janela de depuração;
`--no-control` desativa a API do menu.

### Estados

O serviço publica `warming_up` enquanto aquece, `ok` em operação normal,
`stale` quando o próprio detector sinaliza atraso e `offline` quando a captura
ou o detector falham. O jogo também deriva `stale`/`offline` pelo tempo desde o
último pacote, então uma queda do serviço pausa a energia e mostra
`SENSOR OFFLINE`.

### Modos de entrada

Ao pressionar **INICIAR BATALHA**, o menu pede o modo da partida:

| Modo | Cena | Contagem |
|---|---|---|
| **CÂMERA** | `MainCamera.tscn` | Apenas o serviço de pose. O quadro de atalhos `+`/`-`/`R` fica oculto. |
| **TECLADO** | `Main.tscn` | Apenas `+` adiciona, `-` remove e `R` reseta. |
| **CÂMERA + TECLADO** | `MainCamera.tscn` | Soma a contagem da câmera à contribuição manual do teclado. |
| **REDE LOCAL** | `MainCamera.tscn` | Celulares/PCs na mesma rede Wi-Fi doam energia pela página aberta pelo QR Code. |

O modo escolhido é salvo em `user://settings.cfg` e reaparece como último modo
na próxima abertura do seletor. Em **CÂMERA + TECLADO**, o teclado adiciona
pessoas com a mão levantada à contagem da câmera; `R` zera a contribuição manual
e a energia acumulada.

### Modo rede local (coop por Wi-Fi)

No modo **REDE LOCAL**, cada dispositivo que abre a página de doação conta como
uma pessoa com a mão levantada enquanto mantém o botão pressionado. O jogo não
usa a câmera nesse modo: o `PoseServiceManager` é desligado e o
`NetworkRaisedPersonSource` passa a alimentar o `EnergyManager` com o total
agregado.

1. Inicie a batalha em **REDE LOCAL**.
2. Escaneie o QR Code exibido na batalha ou acesse `http://<ip-da-lan>:8080`.
3. Mantenha o botão pressionado na página para doar energia.

O QR Code inclui um **token aleatório por sessão**. Acesso por loopback (o
próprio PC) funciona sem token; celulares na LAN precisam da URL completa do QR.
Reiniciar o jogo invalida os QR Codes antigos.

| Porta | Protocolo | Onde escuta | Uso |
|---|---|---|---|
| `8080` | TCP | LAN | Página de doação e API `/api/raise` / `/api/total` |
| `5006` | TCP | `127.0.0.1` | Entrada JSON bruta para fontes externas |
| `5005` | UDP | `127.0.0.1` | Serviço de pose local |

Se a `8080` estiver ocupada, o jogo tenta as 10 portas seguintes
(`8081`–`8090`), usa a primeira livre e atualiza o QR Code do HUD na batalha. O
TCP segue o mesmo esquema (`5006`–`5016`). Apenas a porta HTTP precisa ser
liberada no firewall; o `NetworkFirewall` tenta liberá-la automaticamente para
a sub-rede local via `pkexec`/UAC. Em execução headless ele apenas registra o
comando manual.

Os limites (clientes, taxa por IP, tamanho do corpo, rate limit, headers de
segurança) e o comando manual de UFW estão em
[`docs/network-security.md`](docs/network-security.md). O tráfego é HTTP sem
TLS: use apenas em uma rede local confiável, com isolamento de clientes (AP
isolation) desligado no roteador.

Para validar o modo rede sem celular:

```bash
bash tests/network_security_test.sh
```

### Ordem de seleção da fonte

O `EnergyManager` procura fontes na seguinte ordem:

1. `ReplayInput` — replay de desenvolvimento;
2. `PoseInput` — serviço de câmera;
3. `EnergyMockInput` — teclado.

No modo **REDE LOCAL**, o `Main` cria um `NetworkInput` e troca a fonte do
`EnergyManager` depois de subir o servidor. O modo escolhido define a cena e
como as fontes são combinadas. As cenas `Main.tscn` e `MainReplay.tscn`
continuam disponíveis como mocks de desenvolvimento, sem alterar o código do
jogo.

## Configurações

O menu principal tem a opção **Configurações**, que abre uma tela com ajustes persistidos em `user://settings.cfg`.

**Jogabilidade** (aplicados na próxima batalha):

- ativar/desativar o gate de participação;
- mínimo de pessoas;
- participação mínima em porcentagem;
- teto bloqueado enquanto o gate não é cumprido;
- pessoas efetivas máximas na taxa de carga;
- taxa de energia por pessoa.

**Usabilidade**:

- volume geral, da música e das vozes;
- exibir/ocultar o painel do sensor;
- reduzir movimento (linhas de velocidade, raios e animações do menu);
- reduzir flashes de tela cheia;
- restaurar todos os padrões.

As alterações de áudio são aplicadas imediatamente; as de jogabilidade passam a valer quando a batalha é carregada novamente.

## Modo totem

Para feira/totem, use o supervisor:

```bash
python3 tools/run_totem.py
```

Ele sobe o serviço de pose com o Python do `.venv`, espera a API de controle
responder, abre o Godot com `--kiosk` e monitora os dois processos.

O supervisor:

- reinicia o serviço se o processo cair;
- reinicia se a API de controle parar de responder;
- reinicia se o serviço ficar `offline` por muito tempo;
- grava logs com rotação em `logs/` (`totem.log`, `pose_service.log`, `godot.log`);
- encerra o serviço quando o Godot fecha.

Opções úteis:

```bash
# desenvolvimento, sem abrir o Godot
python3 tools/run_totem.py --no-godot --windowed

# sem tela cheia
python3 tools/run_totem.py --windowed

# ajustar portas, configuração e tempo de recuperação
python3 tools/run_totem.py \
  --config ~/.config/genki-dama/pose_service.json \
  --pose-port 5005 \
  --control-port 5006 \
  --health-timeout 8 \
  --offline-restart-after 30
```

O menu mostra no topo o estado real do sensor (`ONLINE`, `AQUECENDO`,
`SINAL INSTÁVEL` ou `OFFLINE`) e, quando online, a contagem `mãos/pessoas`.

### Iniciar automaticamente o serviço de pose

A partir da versão atual, o serviço de pose pode ser iniciado automaticamente quando o jogo carrega no modo **CÂMERA** ou **CÂMERA + TECLADO**, sem precisar rodar o script Python manualmente.

O nó `PoseServiceManager` (em `scripts/shared/game/PoseServiceManager.cs`) é adicionado à cena `MainCamera.tscn` e cuida de:

1. **Iniciar** o serviço Python (`tools/run_pose_service.py`) em background ao carregar a cena.
2. **Monitorar** a saída do processo (stdout/stderr) nos logs do Godot.
3. **Encerrar** o serviço automaticamente ao sair da batalha ou fechar o jogo.

#### Configuração

No Inspector do nó `PoseServiceManager` (em `MainCamera.tscn`), você pode ajustar:

| Propriedade | Padrão | Descrição |
|---|---|---|
| `PythonExecutable` | `python3` | Comando para o interpretador Python (ex.: `python`, `python3`, `.venv/bin/python`). |
| `PoseServiceScript` | `tools/run_pose_service.py` | Caminho relativo à raiz do projeto para o script de entrada. |
| `PoseServiceArgs` | *(vazio)* | Argumentos extras passados ao serviço (ex.: `--detector pose --camera-index 0`). |
| `AutoStart` | `true` | Inicia automaticamente ao carregar a cena. |
| `AutoStop` | `true` | Encerra o serviço ao sair da cena. |
| `StartupDelaySeconds` | `2.0` | Atraso antes de iniciar, para dar tempo ao jogo inicializar. |

#### Exemplo: usar o detector de pose real com câmera padrão

No Inspector do `PoseServiceManager`, defina:

```
PoseServiceArgs = --detector pose --camera-index 0 --pose-mode lightweight
```

Ou, para usar o ambiente virtual do projeto:

```
PythonExecutable = .venv/bin/python
PoseServiceArgs = --detector pose --camera-index 0
```

> **Nota:** O serviço de pose precisa das dependências instaladas (`opencv-contrib-python`, `onnxruntime`, `rtmlib`). Veja a seção "Serviço de pose (câmera)" acima para instruções de instalação via `tools/setup_pose_env.py`.

#### Comportamento

- Se o Python não for encontrado ou o script falhar, o erro aparece no log do Godot (`Output` log), mas o jogo continua rodando (a contagem de pessoas ficará em zero até o serviço subir).
- O serviço roda no mesmo terminal/processo pai do Godot. Em execuções headless ou via supervisor (`run_totem.py`), o `PoseServiceManager` **não** é necessário — o supervisor já gerencia o ciclo de vida.
- Para desativar o auto-início, desmarque `AutoStart` no Inspector ou remova o nó `PoseServiceManager` da cena.

No Linux, um atalho de autostart pode executar:

```bash
cd /caminho/do/genki-dama && python3 tools/run_totem.py >> logs/autostart.log 2>&1
```

Para reinício automático após queda do próprio supervisor, use um serviço
`systemd` de usuário com `Restart=always`. No Windows, crie um atalho em
`shell:startup` apontando para o Python e para `tools\run_totem.py`.

O `--kiosk` sozinho continua disponível para abrir o jogo sem o supervisor:

```bash
"$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" \
  --path . -- --kiosk
```

Nesse modo o jogo entra em tela cheia e esconde o cursor. Os controles de
operador continuam disponíveis (`Esc` e `F5`).

## Replay para desenvolvimento

A cena `scenes/games/genki-dama/MainReplay.tscn` executa a batalha com uma fonte de replay em vez do teclado. Ela adiciona um nó `ReplayInput` com `ReplayRaisedPersonSource`, que lê `replays/participation_demo.json` e simula uma plateia de 12 a 30 pessoas com diferentes níveis de participação.

```bash
"$HOME/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" \
  --path . scenes/games/genki-dama/MainReplay.tscn
```

O arquivo JSON é uma lista de frames:

```json
[
  { "time": 0, "detected": 12, "raised": 2, "status": "ok" },
  { "time": 20, "detected": 30, "raised": 22, "status": "ok" }
]
```

- `time`: segundos desde o início do replay.
- `detected`: pessoas elegíveis na cena/área.
- `raised`: pessoas com as mãos levantadas.
- `status`: `ok`, `warming_up`, `stale` ou `offline`.

## Testes

### Testes automatizados C#

```bash
dotnet test "DBZ Project.sln" --nologo
```

A suíte roda sem o Godot e cobre as regras puras: gate de participação e acúmulo de energia (`EnergyGate`), dificuldade adaptativa (`AdaptiveGate`), (de)serialização e ordenação dos high scores (`HighScoreCodec`), conversão dos modos de entrada, token/URL do modo rede, faixa de portas de fallback (`NetworkPorts`), mensagens TCP (`NetworkMessage`), validação/host/origem/token do HTTP (`NetworkHttpPolicy`), corpo do `/api/raise` (`NetworkRaiseRequest`) e rate limit por IP (`NetworkRateLimiter`). Jogo e testes compilam para `net8.0`; com `RollForward` a suíte roda também em runtimes mais novos.

### Teste de fumaça

O script `tests/smoke_test.sh` compila o projeto, roda a cena de replay em headless e verifica se o gate foi liberado, se a sequência chegou ao fim e se a tela de resultado apareceu.

Para validar o seletor de jogos (terminal de missões) sem abrir janela:

```bash
GODOT_BIN="/caminho/para/Godot_v4.7.2-stable_mono_linux.x86_64" \
  ./tests/shell_smoke_test.sh
```

Para validar o menu do Duelo (ficha e modos) sem abrir janela:

```bash
  ./tests/duel_menu_smoke_test.sh
```

Para validar o duelo em autoplay (CPU contra CPU, sem câmera):

```bash
  ./tests/duel_smoke_test.sh
```

```bash
GODOT_BIN="/caminho/para/Godot_v4.7.2-stable_mono_linux.x86_64" \
  ./tests/smoke_test.sh
```

Para validar a fonte UDP de preparação da câmera:

```bash
GODOT_BIN="/caminho/para/Godot_v4.7.2-stable_mono_linux.x86_64" \
  ./tests/pose_smoke_test.sh
```

Para validar o serviço de pose (sintaxe, testes unitários e CLI):

```bash
./tests/pose_service_test.sh
```

Para o teste ponta a ponta do serviço UDP até o gate e a tela de resultado:

```bash
GODOT_BIN="/caminho/para/Godot_v4.7.2-stable_mono_linux.x86_64" \
  ./tests/pose_service_e2e_test.sh
```

Para validar o modo **REDE LOCAL** (headers, token do QR, `Content-Type` e rate
limit) sem celular:

```bash
./tests/network_security_test.sh
```

O `EnergyManager` procura um nó `ReplayInput`; se não existir, procura `PoseInput`; por fim usa o `EnergyMockInput`. O menu principal abre `MainCamera.tscn`, então o fluxo normal usa o serviço UDP; `MainReplay.tscn` serve para testar o gate sem câmera e `Main.tscn` mantém o mock de teclado para desenvolvimento.

Os parâmetros do gate ficam no inspetor do `EnergyManager`: `ParticipationGateEnabled`, `MinPeople` (4), `MinParticipation` (0,70), `LockedCap` (0,85) e `MaxEffectivePeople` (8).

As ações de input são centralizadas em `scripts/input/InputActions.cs` (`energy_add`, `energy_remove`, `energy_reset`, `operator_menu`, `operator_restart`). Se o projeto definir essas ações no InputMap, elas têm prioridade; caso contrário, os atalhos padrão são criados em runtime.

Cada pessoa contribui com `0.08` de energia por segundo, até o máximo de `1.0`. A barra no canto superior esquerdo mostra a energia atual e a contagem de mãos levantadas. A energia só é contabilizada **durante o carregamento**: levantar as mãos antes do pedido de Goku não adianta.

O gate de participação exige **pelo menos 4 pessoas** e **70% delas com as mãos levantadas** para liberar os 100%. Enquanto o gate não é cumprido, a barra para em **85%**. No mock de teclado, pressione `+` pelo menos quatro vezes para liberar o carregamento completo.

Se o público ficar abaixo do mínimo por `15 s`, a **dificuldade adaptativa** reduce `MinPeople` gradualmente até `AdaptiveMinPeople` (`2`) e restaura o valor original quando o gate é liberado. Isso evita travar o totem em horários de pouco movimento; os tempos e limites ficam no inspetor do `EnergyManager`.

## HUD estilo Dragon Ball Z

O `GameUI` foi reconstruído em código como um HUD moderno inspirado em scouter, nos jogos clássicos de DBZ e no anime:

- **Painel de ki** com moldura angular, poder de luta dinâmico (`1.000` → `9.999`), barra segmentada com gradiente, brilho, varredura de luz e pulso ao ganhar energia.
- **Sete Esferas do Dragão** desenhadas em tempo real: cada esfera acende com estrelas próprias conforme a Genki Dama carrega.
- **Rastreador de missão** que acompanha a fase da sequência (chegada, discurso, carregamento, confronto, ataque e impacto) com etapas em losangos.
- **Legendas das falas** exibidas na parte inferior da tela, alinhadas pela base com o sensor de ki.
- **Avisos (toasts)** para marcos de 25%, 50%, 75% e 100%, primeira mão levantada e mudanças de fase.
- **Feedback de gameplay**: contador de aliados com animação, taxa de ki por segundo (`KI/s`) e números flutuantes `+N` / `-N`.
- **Sensor de ki**: painel no canto inferior direito com status da fonte (`ONLINE`, `AQUECENDO`, `SINAL INSTÁVEL`, `OFFLINE`), pessoas detectadas, pessoas com as mãos levantadas, participação e o que falta para liberar o cadeado de 100%.
- **Tela de resultado**: ao fim da batalha, mostra pico de aliados, tempo da batalha e os atalhos `F5`/`Esc`, com retorno automático ao menu após `20 s`.
- **Efeitos de tela cheia**: vinheta de energia, linhas de velocidade, raios e flash no momento em que a barra enche. Os efeitos usam composição aditiva e crescem junto com a energia.
- **Atalhos** em keycaps no canto inferior esquerdo e layout responsivo ancorado às bordas.

A interface inteira é montada em `scripts/games/genki_dama/GameUI.cs`, com os controles desenhados por `HudPanel`, `KiBar`, `DragonBallRow`, `PhasePips` e `EnergyVignette`.

## Sequência

O `Main` é o diretor da cena e conduz tudo em ordem:

1. **Abertura** — a câmera mostra o Buu de frente na praia.
2. **Chegada do Buu** — o Buu surge (`01_entrada_buu`), salta até o Goku e para quase de frente para ele, com um pequeno ângulo para a câmera.
3. **Discurso** — a câmera corta para o Goku e o Buu sai de cena. O discurso inicial (`01_pedido_de_energia`) toca inteiro aqui.
4. **Carregamento** — só quando o discurso termina o Goku começa a subir os braços. Aqui a energia é acumulada com o `+`; antes desta fase a contagem pode aparecer na HUD, mas a barra não sobe.
5. **Confronto** — ao terminar a fala `04`, a fala `05` começa e a câmera abre para um plano com os dois. O Buu percebe a Genki Dama.
6. **Ataque** — quando a fala `05` termina, a Genki Dama parte para cima do Buu e cresce. O Goku se vira e arremessa, depois descansa os braços. A fala `06` toca durante a aproximação; ao chegar, o orbe é absorvido pelo corpo do Buu e a energia fica concentrada em um ponto no peito, brilhando cada vez mais. No instante em que a fala termina, esse ponto dá origem a um big bang (`03_buu_recebe_impacto`) e o vilão é destruído junto.

A sequência inteira dura cerca de `70 s`, sendo a maior parte determinada pela duração das falas.

## Comportamento

- A animação de carregamento é reproduzida em `0.55x` e pausada em `1.4 s` do clipe (cerca de `2.5 s` reais), quando as mãos estão acima da cabeça.
- Uma respiração procedural move levemente coluna, pescoço e cabeça durante toda a cena (inclusive antes do carregamento).
- O brilho/aura começa a surgir junto com a subida dos braços, mesmo com energia em `0`.
- Na pose final, o orbe cresce com um fade suave; o brilho do Goku aumenta junto e atinge o máximo quando o orbe completa seu tamanho.
- O orbe só começa a ser revelado quando a pose final está travada e as duas mãos estão acima da cabeça.
- A energia só acumula durante a fase de carregamento. O gate exige pelo menos `4` pessoas detectadas e `70%` delas com as mãos levantadas; até lá, a barra fica limitada a `85%`. Uma vez liberado, o gate permanece aberto até o fim da sessão.
- A aura do Goku usa a energia visual (subida dos braços ou energia acumulada).
- O Buu começa de frente para a câmera, salta até o Goku e fica quase de frente para ele, com uma pequena inclinação para a câmera.
- Durante o discurso e o carregamento a câmera fica só no Goku. O Buu volta ao enquadramento quando a penúltima fala (`05`) começa.
- Quando a penúltima fala termina, a Genki Dama deixa as mãos do Goku e voa até o Buu crescendo. Ao chegar, o orbe é absorvido e a energia fica concentrada em um ponto no peito dele, que pulsa e aumenta enquanto a última fala (`06`) toca.
- Quando a última fala termina, o ponto de energia explode em um big bang que se expande rapidamente, e o vilão é destruído no mesmo instante.
- Se ninguém levantar as mãos por `12 s`, o Goku solta a fala de frustração.

## Animações

- **Goku — fala**: enquanto uma fala toca, a cabeça e o tronco fazem acenos/inclinações e a boca alterna entre quatro texturas (`assets/characters/textures/mouth/face_mouth_0..3.png`), geradas a partir de `face1.png`.
- **Goku — arremesso**: ao lançar a Genki Dama, o corpo gira na direção do Buu e os braços descem acompanhando o orbe; em seguida os braços relaxam para a pose de descanso e o flame/aura se dissipam em fade.
- **Kid Buu — fala**: movimentos de cabeça e tronco durante as falas visíveis (`01` e `04`).
- **Kid Buu — reações**: reage ao perceber a Genki Dama, mas só assume a guarda fechada (cotovelos dobrados protegendo o rosto) quando o último discurso do Goku começa. Quando o orbe o atinge e é absorvido, ele baixa a guarda e fica apenas com a energia concentrada no peito até o big bang final.
- Os ângulos e tempos ficam expostos no inspetor (`GokuController` e `KidBuuController`) para ajuste fino.

## Cenário e personagens

- `scenes/games/genki-dama/Main.tscn` orquestra a batalha e mantém `Goku` e `KidBuu` como filhos diretos, lado a lado com `World`, `GenkiDama`, `CameraRig` e `GameUI`.
- `scenes/shared/world/World.tscn` monta o cenário 3D: céu procedural, luz direcional com sombra e a Kame House.
- `scenes/shared/world/KameHouse.tscn` instancia o FBX e o `KameHouseSetup` remapeia os materiais em tempo de execução (o FBX aponta para texturas em caminhos absolutos do Windows). Escala `2.5`, posição `(0, -0.1, -13)`.
- `scenes/shared/characters/KidBuu.tscn` instancia o vilão e o `KidBuuController` corrige o albedo (as cores vêm nos vértices), reproduz `mixamo_com` em loop a `0.9x`, faz o salto de entrada, reage à Genki Dama e se dissolve no impacto.
- `scenes/shared/effects/ImpactBurst.tscn` é a explosão usada no impacto.

## Música de fundo

O `Main` tem um nó `BackgroundMusic` que toca `assets/audio/music/dbz_soundtrack.mp3` em loop, com fade-in de `2,5 s` e volume de fundo em `-8 dB`. O volume e o fade podem ser ajustados no inspetor do nó.

A música usa o ônibus `Music`, as vozes usam `Voice` e os efeitos usam `Sfx`. Os ônibus são garantidos por `AudioBuses.Ensure()` e são enviados para o `Master`; isso prepara o projeto para ajuste de volume e ducking sem misturar tudo no canal principal. Enquanto alguma fala está tocando, a música é abaixada automaticamente.

As texturas de ambiente foram reduzidas para 2K no import, com mipmaps e compressão VRAM, para diminuir memória e tempo de carregamento no totem.

## Falas do Goku

Os áudios ficam em `assets/audio/goku/` e são disparados pelo `GokuVoiceController`:

| Fala | Arquivo | Quando toca |
| --- | --- | --- |
| Pedido de energia (discurso inicial) | `01_pedido_de_energia.mp3` | quando o Buu termina de saltar e o Goku começa o discurso |
| Frustração | `02_frustracao.mp3` | após `12 s` de carregamento sem mãos levantadas |
| Energia recebida | `03_energia_recebida.mp3` | na primeira mão levantada |
| Goku conseguiu | `04_goku_conseguiu.mp3` | quando a energia atinge o limiar de prontidão (`99,5%`) |
| Preparação do ataque | `05_preparacao_ataque.mp3` | `0.8 s` após o fim da fala `04`; a câmera abre para os dois |
| Despedida do Boo | `06_despedida_boo.mp3` | quando a Genki Dama parte para o Buu |

## Falas do Kid Buu

Os áudios ficam em `assets/audio/buu/` e são disparados pelo `BuuVoiceController`:

| Fala | Arquivo | Quando toca |
| --- | --- | --- |
| Entrada | `01_entrada_buu.mp3` | quando o Buu entra em cena |
| Salto | `02_buu_movimenta.mp3` | quando ele salta para perto do Goku |
| Percebe a Genki Dama | `04_buu_percebe_genkidama.mp3` | quando a fala `05` do Goku começa |
| Atingido | `05_buu_atingido.mp3` | quando a Genki Dama parte para cima dele |
| Impacto | `03_buu_recebe_impacto.mp3` | no momento em que o orbe acerta |

## Estrutura

```text
scenes/
  shell/         GameSelect.tscn (seletor de jogos, cena inicial)
  games/
    genki-dama/  Main.tscn, MainReplay.tscn, MainCamera.tscn, MainMenu.tscn e GameUI.tscn
    duel/        Duel.tscn e DuelMenu.tscn
  shared/
    characters/  Goku.tscn e KidBuu.tscn
    effects/     GenkiDama.tscn e ImpactBurst.tscn
    world/       World.tscn e KameHouse.tscn (ambiente)
scripts/
  games/
    genki_dama/  Diretor, câmera, energia, fases, menu e HUD do Genki Dama
    duel/        Regras, fluxo, duelistas, controladores, HUD e feixe do duelo
  shared/
    audio/       Música, voz base, vozes de Goku/Buu e ônibus de áudio
    characters/  Controladores de Goku e Kid Buu
    effects/     Genki Dama, explosão e aura
    game/        Catálogo de jogos, configurações, high scores e serviço de pose
    input/       RaisedPersonSource, replay, keyboard, fonte UDP de pose e InputActions
    network/     Servidor HTTP/TCP do modo rede, firewall, token e fonte agregada
    ui/          Seletor, HUD, barra de ki, QR Code, orbe e atmosfera
    world/       Ajuste de materiais da Kame House
config/pose/     Configuração do serviço de pose por jogo
assets/
  audio/         Falas e trilha
  characters/    Modelos e texturas
  environments/  Cenário e plano de fundo do menu
  fonts/         Bangers e Rajdhani (SIL Open Font License)
replays/         Replays JSON para testar a contagem e o gate sem câmera
tests/           Testes de fumaça headless, segurança de rede e testes Python do serviço
docs/            Protocolo/operação do serviço de pose e segurança do modo rede
tools/
  setup_pose_env.py     Cria .venv e instala OpenCV/rtmlib sem conflito
  run_totem.py          Supervisor do totem: serviço + Godot + watchdog
  run_pose_service.py   Entrada do serviço de pose
  calibrate_roi.py      Calibração da área de participação
  pose_service/         Núcleo: config, fontes, tracker, detectores, protocolo
```

Na cena `scenes/games/genki-dama/Main.tscn`, `Goku` e `KidBuu` são instâncias **irmãs e filhas diretas de `Main`**. `World` fica responsável apenas pelo cenário e pela iluminação. O HUD é instanciado como `GameUI`, e os controladores de voz ficam em `scripts/shared/audio/`, junto com `VoiceController` e `BackgroundMusic`.

A contagem de pessoas é abstraída por `RaisedPersonSource` (`scripts/input/`). O fluxo principal usa `PoseRaisedPersonSource` via `MainCamera.tscn`; `EnergyMockInput` (teclado) e `ReplayRaisedPersonSource` continuam como mocks de desenvolvimento. O `EnergyManager` só acumula energia quando `CollectEnabled` está ligado, o que o `Main` faz apenas na fase de carregamento.

O menu fica em `scenes/games/genki-dama/MainMenu.tscn` + `scripts/games/genki_dama/MainMenu.cs`, com os desenhos procedurais em `MenuOrb.cs` e `MenuBackdrop.cs`.

## Build

```bash
dotnet build "DBZ Project.sln" -v q --nologo
```

## Solução de problemas

### “Couldn't load project data… Is the .pck file missing?”

Acontecia nas builds antigas quando o executável era renomeado/movido. Desde a
**v0.1.2** o PCK é embutido no binário; baixe a release atual. A pasta
`data_..._x86_64/` ainda precisa ficar ao lado do executável.

### “SERVIÇO DE POSE OFFLINE”

- **Build compilada:** a primeira execução instala o `.venv`; aguarde terminar e
  acompanhe o console. É preciso ter Python 3 e internet.
- **Godot:** rode `python3 tools/setup_pose_env.py`.
- Verifique se a câmera não está sendo usada por outro aplicativo (navegador,
  reunião, OBS etc.).
- Não deixe um serviço manual rodando: o jogo inicia o dele.

### Preview do duelo preso em “AGUARDANDO IMAGEM”

O duelo usa a API de controle na porta `5007` e abre a câmera. Se outro serviço
de pose estiver rodando (por exemplo, o do menu, porta `5006`), ele segura a
câmera e a porta UDP `5005`, e o duelo não consegue subir o serviço dele.
Encerre o serviço manual e abra o jogo novamente.

### macOS bloqueia o aplicativo

Clique com o botão direito em `GenkiDama.app` → **Abrir**, ou rode
`xattr -dr com.apple.quarantine GenkiDama.app`.

### Windows SmartScreen

Clique em **Mais informações → Executar assim mesmo**. O build não é assinado.
