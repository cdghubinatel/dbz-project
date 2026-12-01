# Segurança do modo de rede

Este documento descreve as camadas de proteção do modo **REDE LOCAL** e como
liberar a porta no firewall sem expor o jogo além da rede Wi-Fi local.

## Portas e exposição

| Porta | Protocolo | Onde escuta | Uso |
| --- | --- | --- | --- |
| 8080 | TCP | loopback + IPv4 da LAN | Página do QR e API `/api/raise` / `/api/total` |
| 5006 | TCP | `127.0.0.1` por padrão | Entrada JSON bruta para fontes de pose locais |
| 5005 | UDP | `127.0.0.1` | Pacotes do serviço de pose local |

Apenas a **8080** precisa ser liberada no firewall para os celulares. As portas
5005/5006 ficam em loopback e não devem ser abertas na LAN.

Se a porta HTTP configurada estiver ocupada (por exemplo, por um container
Docker), o jogo tenta automaticamente as 10 portas seguintes (8081–8090), usa a
primeira livre e atualiza o QR Code com a porta real. O assistente de firewall
também passa a liberar essa porta. O TCP segue o mesmo esquema (5006–5016).

O servidor HTTP não usa mais `http://+:8080/` por padrão: ele monta prefixos
para `localhost`, `127.0.0.1` e os IPv4 físicos da LAN. Isso evita exposição em
interfaces públicas, VPNs e bridges de Docker. Para voltar ao comportamento
antigo, desmarque `BindHttpToLanOnly` no nó `NetworkServer`.

## Liberação automática do firewall

Ao iniciar o modo rede, `NetworkFirewall` verifica:

- **Linux/UFW**: lê `/etc/ufw/ufw.conf` e `/etc/ufw/user.rules`. Se a porta 8080
  ainda não estiver liberada para a sub-rede local, chama `pkexec` para pedir
  autorização gráfica e executa:
  ```bash
  ufw allow from <sub-rede>/<prefixo> to any port 8080 proto tcp
  ```
- **Linux/firewalld**: consulta a regra e, se necessário, adiciona uma
  *rich rule* restrita à sub-rede local via `pkexec`.
- **Windows**: verifica a regra `Genki Dama (8080)` e, se faltar, pede UAC para
  criá-la nos perfis `private,domain` com `remoteip=localsubnet`.

Em execução headless (testes/CI) nenhuma janela é aberta; o comando manual é
registrado no log. O assistente tenta no máximo uma vez por processo.

Se a autorização for recusada, o comando manual para UFW é:

```bash
sudo ufw allow from 192.168.18.0/24 to any port 8080 proto tcp
```

## Token da sessão

O QR Code inclui um token aleatório de 64 bits:

```
http://192.168.18.23:8080/?t=<token>
```

- A página lê o token da URL e o envia no cabeçalho `X-Genki-Token`.
- Requisições de **loopback** (o próprio PC) continuam liberadas sem token,
  para testes locais.
- Requisições vindas da LAN sem token válido recebem **403**.
- O token muda a cada início do jogo. Depois de reiniciar, é necessário escanear
  o novo QR Code.

## Limites e validações

- `POST /api/raise` exige `Content-Type: application/json` (bloqueia CSRF por
  formulários simples).
- Corpo máximo de 4 KB, mesmo sem `Content-Length` (chunked).
- `client_id` com 6–64 caracteres alfanuméricos, `_` ou `-`.
- `raised` aceita apenas 0 ou 1 por cliente web.
- Máximo de 8 clientes web por IP e 256 clientes no total.
- Limite de 12 requisições por segundo por IP.
- No máximo 64 requisições HTTP concorrentes.
- Total agregado limitado a 512 pessoas (`MaxRaisedTotal`).
- Validação de `Host` e `Origin` contra os endereços locais.
- TCP: no máximo 8 conexões, timeout ocioso de 30 s e 60 mensagens/s por
  conexão. A entrada bruta escuta em loopback por padrão.

## Cabeçalhos de segurança

A página é servida com:

- `Content-Security-Policy` com hash dos blocos `<style>` e `<script>` inline.
- `X-Content-Type-Options: nosniff`
- `X-Frame-Options: DENY`
- `Referrer-Policy: no-referrer`
- `Permissions-Policy` desabilitando câmera, microfone, geolocalização e pagamento.

## API de controle do serviço de pose

O serviço Python expõe uma API local em `127.0.0.1:5006` para o menu trocar
câmera/ROI. Ela agora:

- aceita apenas `Host` de loopback (`127.0.0.1`, `localhost`, `::1`);
- exige `Content-Type: application/json` em POSTs;
- limita o corpo a 64 KB;
- não envia mais `Access-Control-Allow-Origin: *` (não é usada por navegador;
  isso bloqueia páginas web maliciosas abertas no próprio totem).

## Riscos residuais

- O tráfego é **HTTP**, sem TLS. Na LAN isso é aceitável para uma atração, mas
  não use o modo rede em Wi-Fi público/aberto.
- O token prova que o dispositivo escaneou o QR; não identifica a pessoa.
  Alguém com acesso físico ao QR pode doar energia, o que é o comportamento
  esperado da atração.
- Muitos dispositivos distintos ainda podem gerar carga; os limites reduzem o
  impacto, mas não substituem isolamento de rede/roteador.
- Se `TcpBindAddress` for alterado para `0.0.0.0`, a porta 5006 também precisa
  de regra de firewall e passa a aceitar JSON de qualquer dispositivo da LAN.

## Configuração por jogo

Cada jogo tem seu arquivo em `config/pose/<jogo>.json`. O jogo copia o padrão
para `user://pose/<jogo>.json` na primeira execução e passa esse caminho ao
serviço com `--config`. A calibração de ROI feita no menu de um jogo fica
naquele arquivo, sem afetar os outros jogos. Isso não muda nenhuma porta nem
regra de firewall descrita acima.

## Teste rápido

```bash
bash tests/network_security_test.sh
```

O teste sobe uma instância isolada nas portas 18080/15006 e valida cabeçalhos,
token do QR, bloqueio de `Content-Type` inválido, API total sem token e rate
limit.
