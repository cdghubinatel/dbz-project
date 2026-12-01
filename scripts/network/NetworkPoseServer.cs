using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

/// <summary>
/// Servidor de rede local para modo cooperativo multi-dispositivo.
///
/// Oferece:
/// 1. Página web (HTTP) acessível por QR Code — clientes conectam do
///    celular/PC e mantêm o botão pressionado para "levantar a mão".
/// 2. API HTTP (/api/raise, /api/total) que agrega as contagens de todos
///    os clientes conectados.
/// 3. Entrada TCP opcional (JSON {"raised": N}) para fontes externas,
///    como um detector de poses.
///
/// Chame Start() (ou ligue AutoStart no inspetor) para subir os servidores.
/// </summary>
public partial class NetworkPoseServer : Node
{
	public const int DefaultHttpPort = 8080;
	public const int DefaultTcpPort = 5006;

	[Export] public int HttpPort = DefaultHttpPort;
	[Export] public int TcpPort = DefaultTcpPort;
	[Export] public string TcpBindAddress = "127.0.0.1";
	[Export] public bool BindHttpToLanOnly = true;
	[Export] public float ClientTimeoutSeconds = 10.0f;

	[ExportGroup("Limites de segurança")]
	[Export] public int MaxClients = 256;
	[Export] public int MaxWebClientsPerIp = 8;
	[Export] public int MaxRaisedTotal = 512;
	[Export] public int MaxRequestsPerSecondPerIp = 12;
	[Export] public int MaxConcurrentHttpRequests = 64;
	[Export] public int MaxTcpClients = 8;
	[Export] public float TcpIdleTimeoutSeconds = 30.0f;
	[Export] public int MaxTcpMessagesPerSecond = 60;

	[Export] public bool AutoStart = false;

	private const int MaxBodyBytes = 4096;

	private HttpListener _httpListener;
	private TcpListener _tcpListener;
	private Thread _httpThread;
	private Thread _tcpThread;
	private CancellationTokenSource _cancellation;
	private bool _started;

	private readonly object _sync = new();
	private readonly Dictionary<string, ClientEntry> _clients = new();
	private readonly object _rateSync = new();
	private readonly Dictionary<string, RateBucket> _rateBuckets = new();
	private int _totalRaised;
	private int _activeHttpRequests;
	private int _tcpClientCount;

	// HTML da página de cliente (servida via HTTP).
	// Atenção: manter apenas aspas simples aqui dentro (string verbatim do C#).
	private const string ClientHtml = @"<!DOCTYPE html>
<html lang='pt-BR'>
<head>
<meta charset='UTF-8'>
<meta name='viewport' content='width=device-width, initial-scale=1.0, user-scalable=no'>
<title>Genki Dama - Doar Energia</title>
<style>
  * { margin: 0; padding: 0; box-sizing: border-box; }
  body {
    font-family: 'Segoe UI', system-ui, sans-serif;
    background: linear-gradient(135deg, #0a0e1a 0%, #1a1f2e 100%);
    color: #eaf6ff;
    height: 100vh;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    overflow: hidden;
    -webkit-user-select: none;
    user-select: none;
    -webkit-touch-callout: none;
  }
  .card {
    background: rgba(255,255,255,0.05);
    border: 2px solid #ffb020;
    border-radius: 20px;
    padding: 40px;
    text-align: center;
    backdrop-filter: blur(10px);
    box-shadow: 0 20px 60px rgba(0,0,0,0.5);
    max-width: 400px;
    width: 90%;
  }
  h1 { color: #ffb020; font-size: 28px; margin-bottom: 10px; }
  h2 { color: #54d9ff; font-size: 20px; margin-bottom: 30px; font-weight: 300; }
  .status { margin-bottom: 30px; font-size: 14px; color: #93aac1; }
  .status.online { color: #6bffa0; }
  .status.offline { color: #ff5a3c; }
  .btn {
    background: linear-gradient(135deg, #ffb020, #ffd36a);
    border: none;
    border-radius: 12px;
    color: #0a0e1a;
    font-size: 20px;
    font-weight: bold;
    padding: 20px 40px;
    cursor: pointer;
    transition: transform 0.15s, box-shadow 0.15s;
    box-shadow: 0 0 20px rgba(255,176,32,0.4);
    touch-action: none;
    -webkit-user-select: none;
    user-select: none;
    -webkit-tap-highlight-color: transparent;
  }
  .btn.active {
    background: linear-gradient(135deg, #6bffa0, #9bf5c4);
    transform: scale(0.95);
    box-shadow: 0 0 30px rgba(107,255,160,0.5);
  }
  .counter {
    font-size: 48px;
    font-weight: bold;
    color: #fff;
    margin: 30px 0 4px 0;
    text-shadow: 0 0 20px rgba(255,176,32,0.3);
  }
  .counter-label { font-size: 12px; color: #93aac1; margin-bottom: 26px; }
  .dot {
    display: inline-block;
    width: 8px;
    height: 8px;
    background: currentColor;
    border-radius: 50%;
    margin-right: 8px;
    animation: pulse 1.5s infinite;
  }
  @keyframes pulse {
    0%, 100% { opacity: 1; }
    50% { opacity: 0.4; }
  }
  .hint { margin-top: 30px; font-size: 12px; color: #93aac1; }
</style>
</head>
<body>
<div class='card'>
  <div class='status' id='status'><span class='dot'></span>Conectando...</div>
  <h1>GENKI DAMA</h1>
  <h2>Doe sua energia</h2>
  <div class='counter' id='counter'>0</div>
  <div class='counter-label'>pessoas doando energia</div>
  <button class='btn' id='raiseBtn'>LEVANTAR A MÃO</button>
  <div class='hint'>
    Segure o botão para doar energia à Genki Dama.<br>
    Solte para parar a doação.
  </div>
</div>
<script>
  var statusEl = document.getElementById('status');
  var counterEl = document.getElementById('counter');
  var btn = document.getElementById('raiseBtn');

  var clientId;
  try {
    clientId = sessionStorage.getItem('genki_client_id');
    if (!clientId) {
      clientId = Math.random().toString(36).slice(2, 10);
      sessionStorage.setItem('genki_client_id', clientId);
    }
  } catch (e) {
    clientId = Math.random().toString(36).slice(2, 10);
  }

  // Token entregue pelo QR Code. Sem ele, o servidor recusa doações
  // vindas de outras máquinas da rede (loopback continua liberado).
  var clientToken = '';
  try {
    clientToken = new URLSearchParams(location.search).get('t') || '';
  } catch (e) {}

  var raised = 0;
  var online = false;
  var inflight = false;
  var pending = false;
  var tokenRejected = false;

  function render() {
    btn.textContent = raised ? 'DOANDO ENERGIA...' : 'LEVANTAR A MÃO';
    btn.classList.toggle('active', raised === 1);
    var text;
    if (tokenRejected) text = 'Escaneie o QR Code exibido no jogo';
    else if (!online) text = 'Sem conexão — tentando reconectar...';
    else if (raised) text = 'Online — doando energia';
    else text = 'Online — pronto para doar';
    statusEl.className = 'status ' + (online ? 'online' : 'offline');
    statusEl.innerHTML = '<span class=dot></span>' + text;
  }

  // Envia o estado atual. Serve também de heartbeat e de atualização do total.
  function sync() {
    if (inflight) { pending = true; return; }
    inflight = true;
    fetch('/api/raise', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'X-Genki-Token': clientToken
      },
      body: JSON.stringify({ client_id: clientId, raised: raised }),
      cache: 'no-store'
    })
      .then(function (r) {
        tokenRejected = r.status === 403;
        if (!r.ok) throw new Error('HTTP ' + r.status);
        return r.json();
      })
      .then(function (d) {
        online = true;
        if (typeof d.total === 'number') counterEl.textContent = d.total;
        render();
      })
      .catch(function () {
        online = false;
        render();
      })
      .then(function () {
        inflight = false;
        if (pending) { pending = false; sync(); }
      });
  }

  function setRaised(v) {
    if (raised === v) return;
    raised = v;
    render();
    sync();
  }

  btn.addEventListener('pointerdown', function (e) {
    e.preventDefault();
    try { btn.setPointerCapture(e.pointerId); } catch (err) {}
    setRaised(1);
  });
  btn.addEventListener('pointerup', function () { setRaised(0); });
  btn.addEventListener('pointercancel', function () { setRaised(0); });
  btn.addEventListener('lostpointercapture', function () { setRaised(0); });
  btn.addEventListener('contextmenu', function (e) { e.preventDefault(); });

  // Ao sair da aba/página, solta a mão para não ficar doando em segundo plano.
  document.addEventListener('visibilitychange', function () {
    if (document.hidden) setRaised(0);
  });
  window.addEventListener('pagehide', function () {
    try {
      fetch('/api/raise', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'X-Genki-Token': clientToken
        },
        body: JSON.stringify({ client_id: clientId, raised: 0 }),
        keepalive: true
      });
    } catch (e) {}
  });

  render();
  sync();
  setInterval(sync, 1000);
</script>
</body>
</html>";

	private static readonly byte[] ClientHtmlBytes = Encoding.UTF8.GetBytes(ClientHtml);

	// CSP com hash dos blocos inline: o HTML continua em um único arquivo,
	// mas o navegador só executa exatamente o script/style servidos aqui.
	private static readonly string CspHeader = BuildCspHeader(ClientHtml);

	private static string BuildCspHeader(string html)
	{
		string styleHash = ComputeInlineHash(html, "style");
		string scriptHash = ComputeInlineHash(html, "script");

		return string.Join(
			"; ",
			"default-src 'none'",
			$"style-src {styleHash}",
			$"script-src {scriptHash}",
			"connect-src 'self'",
			"img-src 'self' data:",
			"base-uri 'none'",
			"form-action 'none'",
			"frame-ancestors 'none'"
		);
	}

	private static string ComputeInlineHash(string html, string tag)
	{
		string open = $"<{tag}>";
		string close = $"</{tag}>";
		int start = html.IndexOf(open, StringComparison.Ordinal);
		int end = start >= 0
			? html.IndexOf(close, start + open.Length, StringComparison.Ordinal)
			: -1;

		if (start < 0 || end < 0)
			return "'none'";

		string content = html.Substring(start + open.Length, end - start - open.Length);
		byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(content));
		return $"'sha256-{Convert.ToBase64String(hash)}'";
	}

	public int RaisedCount
	{
		get
		{
			lock (_sync)
				return _totalRaised;
		}
	}

	public int ClientCount
	{
		get
		{
			lock (_sync)
				return _clients.Count;
		}
	}

	/// <summary>Porta HTTP realmente aberta (pode ser diferente se a padrão estiver ocupada).</summary>
	public int ActiveHttpPort { get; private set; }

	/// <summary>Porta TCP realmente aberta (pode ser diferente se a padrão estiver ocupada).</summary>
	public int ActiveTcpPort { get; private set; }

	public override void _Ready()
	{
		if (AutoStart)
			Start();
	}

	public override void _ExitTree()
	{
		StopServers();
	}

	public override void _Process(double delta)
	{
		PruneExpiredClients();
	}

	// ------------------------------------------------------------------
	// Ciclo de vida
	// ------------------------------------------------------------------

	public void Start()
	{
		if (_started)
			return;

		_started = true;
		_cancellation = new CancellationTokenSource();

		bool httpOk = StartHttpServer();
		bool tcpOk = StartTcpServer();

		if (System.Environment.GetEnvironmentVariable("GENKI_DEBUG_TOKEN") == "1")
			GD.Print($"NetworkPoseServer: token de depuração = {NetworkSession.Token}.");

		if (httpOk || tcpOk)
			GD.Print($"NetworkPoseServer: servidores iniciados (HTTP: {(httpOk ? ActiveHttpPort.ToString() : "falhou")}, TCP: {(tcpOk ? ActiveTcpPort.ToString() : "falhou")}).");
		else
			GD.PrintErr("NetworkPoseServer: nenhum servidor pôde ser iniciado.");
	}

	private void StopServers()
	{
		if (!_started)
			return;

		_started = false;

		try { _cancellation?.Cancel(); } catch { }
		try { _httpListener?.Close(); } catch { }
		try { _tcpListener?.Stop(); } catch { }

		_httpListener = null;
		_tcpListener = null;
	}

	private bool StartHttpServer()
	{
		// Por padrão escuta apenas em loopback + IPv4 da LAN. Isso impede que
		// a API fique exposta em interfaces públicas/Docker sem necessidade.
		// Se a porta configurada estiver ocupada (ex.: outro serviço em 8080),
		// tenta as 10 seguintes e informa a porta real no QR Code.
		IReadOnlyList<IPAddress> lanAddresses = NetworkAddress.GetLanIPv4Addresses();
		string lastError = null;

		for (int port = HttpPort; port < HttpPort + 11; port++)
		{
			List<string> lanPrefixes = BuildHttpPrefixes(port, lanAddresses);

			string[][] candidates =
			{
				lanPrefixes.ToArray(),
				new[] { $"http://localhost:{port}/", $"http://127.0.0.1:{port}/" },
			};

			for (int i = 0; i < candidates.Length; i++)
			{
				var listener = new HttpListener();
				try
				{
					foreach (var prefix in candidates[i])
						listener.Prefixes.Add(prefix);

					listener.Start();
					_httpListener = listener;
					ActiveHttpPort = port;

					if (port != HttpPort)
						GD.Print($"NetworkPoseServer: porta HTTP {HttpPort} ocupada; usando {port}.");

					if (i == 0)
						GD.Print($"NetworkPoseServer: HTTP na porta {port} ({string.Join(", ", candidates[i])}).");
					else
						GD.PrintErr(
							$"NetworkPoseServer: HTTP na porta {port} (SOMENTE local — celulares não conseguirão acessar; " +
							$"no Windows use: netsh http add urlacl url=http://+:{port}/ user=Everyone)."
						);

					var token = _cancellation.Token;
					_httpThread = new Thread(() => HttpLoop(listener, token))
					{
						IsBackground = true,
						Name = "NetworkPoseHttp"
					};
					_httpThread.Start();
					return true;
				}
				catch (Exception ex)
				{
					lastError = ex.Message;
					try { listener.Close(); } catch { }
				}
			}
		}

		GD.PrintErr(
			$"NetworkPoseServer: HTTP não iniciou nas portas {HttpPort}–{HttpPort + 10}. " +
			$"Último erro: {lastError}"
		);
		return false;
	}

	private List<string> BuildHttpPrefixes(int port, IReadOnlyList<IPAddress> lanAddresses)
	{
		var prefixes = new List<string>
		{
			$"http://localhost:{port}/",
			$"http://127.0.0.1:{port}/",
		};

		if (!BindHttpToLanOnly)
		{
			prefixes.Add($"http://+:{port}/");
			return prefixes;
		}

		int lanCount = 0;
		foreach (IPAddress address in lanAddresses)
		{
			prefixes.Add($"http://{address}:{port}/");
			lanCount++;
		}

		// Sem LAN detectada: mantém o comportamento antigo (todas as interfaces)
		// para não deixar o totem inacessível por falha de detecção.
		if (lanCount == 0)
			prefixes.Add($"http://+:{port}/");

		return prefixes;
	}

	private bool StartTcpServer()
	{
		IPAddress bindAddress = IPAddress.TryParse(TcpBindAddress, out IPAddress parsed)
			? parsed
			: IPAddress.Loopback;

		string lastError = null;

		for (int port = TcpPort; port < TcpPort + 11; port++)
		{
			try
			{
				var listener = new TcpListener(bindAddress, port);
				listener.Start();
				_tcpListener = listener;
				ActiveTcpPort = port;

				if (port != TcpPort)
					GD.Print($"NetworkPoseServer: porta TCP {TcpPort} ocupada; usando {port}.");

				var token = _cancellation.Token;
				_tcpThread = new Thread(() => TcpAcceptLoop(listener, token))
				{
					IsBackground = true,
					Name = "NetworkPoseTcp"
				};
				_tcpThread.Start();

				GD.Print($"NetworkPoseServer: TCP em {bindAddress}:{port}.");
				return true;
			}
			catch (Exception ex)
			{
				lastError = ex.Message;
			}
		}

		GD.PrintErr(
			$"NetworkPoseServer: TCP não iniciou nas portas {TcpPort}–{TcpPort + 10}. " +
			$"Último erro: {lastError}"
		);
		return false;
	}

	// ------------------------------------------------------------------
	// HTTP
	// ------------------------------------------------------------------

	private void HttpLoop(HttpListener listener, CancellationToken token)
	{
		while (!token.IsCancellationRequested)
		{
			HttpListenerContext context;
			try
			{
				context = listener.GetContext();
			}
			catch (HttpListenerException) { break; }
			catch (ObjectDisposedException) { break; }
			catch (InvalidOperationException) { break; }

			string remoteIp = GetRemoteIp(context.Request);
			if (!AllowRequest(remoteIp))
			{
				Respond(context.Response, 429);
				continue;
			}

			if (Interlocked.Increment(ref _activeHttpRequests) > MaxConcurrentHttpRequests)
			{
				Interlocked.Decrement(ref _activeHttpRequests);
				Respond(context.Response, 503);
				continue;
			}

			// Cada requisição em seu próprio worker: um cliente lento não trava os outros.
			ThreadPool.QueueUserWorkItem(_ =>
			{
				try { HandleContext(context); }
				finally { Interlocked.Decrement(ref _activeHttpRequests); }
			});
		}
	}

	private void HandleContext(HttpListenerContext context)
	{
		var request = context.Request;
		var response = context.Response;

		try
		{
			ApplySecurityHeaders(response);

			if (!IsRequestHostValid(request) || !IsOriginValid(request))
			{
				Respond(response, 403);
				return;
			}

			string path = request.Url.AbsolutePath;
			string method = request.HttpMethod;

			if (path == "/api/total")
			{
				if (method != "GET")
				{
					Respond(response, 405);
					return;
				}

				string totalRemoteIp = GetRemoteIp(request);
				if (!IsLoopback(totalRemoteIp) &&
					!NetworkSession.IsTokenValid(request.Headers["X-Genki-Token"]))
				{
					Respond(response, 403);
					return;
				}

				HandleTotalApi(response);
			}
			else if (path == "/api/raise")
			{
				if (method != "POST")
				{
					Respond(response, 405);
					return;
				}

				HandleRaiseApi(request, response, GetRemoteIp(request));
			}
			else if (path == "/" || path == "/index.html")
			{
				if (method != "GET")
				{
					Respond(response, 405);
					return;
				}

				response.ContentType = "text/html; charset=utf-8";
				response.Headers["Cache-Control"] = "no-store";
				response.ContentLength64 = ClientHtmlBytes.Length;
				response.OutputStream.Write(ClientHtmlBytes, 0, ClientHtmlBytes.Length);
				response.OutputStream.Close();
			}
			else if (path == "/favicon.ico")
			{
				Respond(response, 204);
			}
			else
			{
				Respond(response, 404);
			}
		}
		catch (Exception ex)
		{
			GD.PrintErr($"NetworkPoseServer: erro HTTP: {ex.Message}");
			Respond(response, 500);
		}
	}

	private void HandleRaiseApi(
		HttpListenerRequest request,
		HttpListenerResponse response,
		string remoteIp
	)
	{
		string contentType = request.ContentType ?? string.Empty;
		if (!contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
		{
			Respond(response, 415);
			return;
		}

		if (request.ContentLength64 > MaxBodyBytes)
		{
			Respond(response, 413);
			return;
		}

		// O token vem no QR Code. Loopback fica liberado para testes no próprio PC.
		bool loopback = IsLoopback(remoteIp);
		if (!loopback && !NetworkSession.IsTokenValid(request.Headers["X-Genki-Token"]))
		{
			Respond(response, 403);
			return;
		}

		string clientId;
		int raised;

		try
		{
			string body = ReadBodyLimited(request.InputStream, MaxBodyBytes);
			using var doc = JsonDocument.Parse(body);
			var root = doc.RootElement;

			if (root.ValueKind != JsonValueKind.Object)
			{
				Respond(response, 400);
				return;
			}

			string rawId = null;
			if (root.TryGetProperty("client_id", out var cid) && cid.ValueKind == JsonValueKind.String)
				rawId = cid.GetString();

			if (!IsValidClientId(rawId))
			{
				Respond(response, 400);
				return;
			}

			clientId = $"web:{remoteIp}:{rawId}";

			raised = 0;
			if (root.TryGetProperty("raised", out var r))
			{
				if (r.ValueKind != JsonValueKind.Number ||
					!r.TryGetInt32(out raised) ||
					raised < 0 ||
					raised > 1)
				{
					Respond(response, 400);
					return;
				}
			}
		}
		catch (JsonException)
		{
			Respond(response, 400);
			return;
		}
		catch (InvalidDataException)
		{
			Respond(response, 413);
			return;
		}

		int total;
		int clients;
		bool rejected = false;

		lock (_sync)
		{
			if (_clients.TryGetValue(clientId, out var entry))
			{
				entry.Raised = raised;
				entry.LastSeen = DateTime.UtcNow;
			}
			else if (_clients.Count >= MaxClients ||
					 CountWebClientsForIp(remoteIp) >= MaxWebClientsPerIp)
			{
				rejected = true;
			}
			else
			{
				_clients[clientId] = new ClientEntry
				{
					Id = clientId,
					Ip = remoteIp,
					Raised = raised,
					LastSeen = DateTime.UtcNow,
					IsTcp = false
				};
			}

			if (!rejected)
				RecalculateTotal();

			total = _totalRaised;
			clients = _clients.Count;
		}

		if (rejected)
		{
			Respond(response, 429);
			return;
		}

		WriteJson(response, new { total, clients, ok = true });
	}

	private void HandleTotalApi(HttpListenerResponse response)
	{
		PruneExpiredClients();

		int total;
		int clients;
		lock (_sync)
		{
			total = _totalRaised;
			clients = _clients.Count;
		}

		WriteJson(response, new { total, clients });
	}

	private static void WriteJson(HttpListenerResponse response, object payload)
	{
		var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
		response.ContentType = "application/json";
		response.Headers["Cache-Control"] = "no-store";
		response.ContentLength64 = bytes.Length;
		response.OutputStream.Write(bytes, 0, bytes.Length);
		response.OutputStream.Close();
	}

	// ------------------------------------------------------------------
	// Validação, limites e cabeçalhos de segurança
	// ------------------------------------------------------------------

	private static string GetRemoteIp(HttpListenerRequest request)
	{
		return (request.RemoteEndPoint as IPEndPoint)?.Address?.ToString() ?? "unknown";
	}

	private static void Respond(HttpListenerResponse response, int statusCode)
	{
		try
		{
			response.StatusCode = statusCode;
			response.ContentLength64 = 0;
			response.Close();
		}
		catch { }
	}

	private static void ApplySecurityHeaders(HttpListenerResponse response)
	{
		response.Headers["X-Content-Type-Options"] = "nosniff";
		response.Headers["X-Frame-Options"] = "DENY";
		response.Headers["Referrer-Policy"] = "no-referrer";
		response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
		response.Headers["Content-Security-Policy"] = CspHeader;
	}

	private bool AllowRequest(string remoteIp)
	{
		DateTime now = DateTime.UtcNow;

		lock (_rateSync)
		{
			if (!_rateBuckets.TryGetValue(remoteIp, out RateBucket bucket) ||
				(now - bucket.WindowStart).TotalSeconds >= 1.0)
			{
				bucket = new RateBucket { WindowStart = now, Count = 0 };
				_rateBuckets[remoteIp] = bucket;
			}

			bucket.Count++;

			if (_rateBuckets.Count > 512)
			{
				DateTime cutoff = now.AddSeconds(-5);
				foreach (string key in _rateBuckets
					.Where(kvp => kvp.Value.WindowStart < cutoff)
					.Select(kvp => kvp.Key)
					.ToList())
				{
					_rateBuckets.Remove(key);
				}
			}

			return bucket.Count <= Math.Max(1, MaxRequestsPerSecondPerIp);
		}
	}

	// Deve ser chamado com _sync adquirido.
	private int CountWebClientsForIp(string remoteIp)
	{
		int count = 0;
		foreach (ClientEntry entry in _clients.Values)
		{
			if (!entry.IsTcp && entry.Ip == remoteIp)
				count++;
		}

		return count;
	}

	private static bool IsValidClientId(string value)
	{
		if (string.IsNullOrWhiteSpace(value) || value.Length < 6 || value.Length > 64)
			return false;

		foreach (char c in value)
		{
			if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
				return false;
		}

		return true;
	}

	private static bool IsLoopback(string address)
	{
		return IPAddress.TryParse(address, out IPAddress parsed) &&
			   IPAddress.IsLoopback(parsed);
	}

	private static bool IsRequestHostValid(HttpListenerRequest request)
	{
		string host = request.UserHostName;
		if (string.IsNullOrWhiteSpace(host))
			return false;

		string hostOnly = host;

		if (hostOnly.StartsWith("[", StringComparison.Ordinal))
		{
			int end = hostOnly.IndexOf(']');
			if (end > 0)
				hostOnly = hostOnly.Substring(1, end - 1);
		}
		else
		{
			int colon = hostOnly.IndexOf(':');
			if (colon >= 0)
				hostOnly = hostOnly.Substring(0, colon);
		}

		return NetworkAddress.IsLocalAddress(hostOnly);
	}

	private static bool IsOriginValid(HttpListenerRequest request)
	{
		string origin = request.Headers["Origin"];
		if (string.IsNullOrEmpty(origin))
			return true;

		if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri uri))
			return false;

		int expectedPort = request.Url?.Port ?? DefaultHttpPort;
		return uri.Port == expectedPort && NetworkAddress.IsLocalAddress(uri.Host);
	}

	private static string ReadBodyLimited(Stream input, int maxBytes)
	{
		var buffer = new byte[1024];
		using var output = new MemoryStream();
		int total = 0;
		int read;

		while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
		{
			total += read;
			if (total > maxBytes)
				throw new InvalidDataException("corpo da requisição muito grande");

			output.Write(buffer, 0, read);
		}

		return Encoding.UTF8.GetString(output.ToArray());
	}

	// ------------------------------------------------------------------
	// TCP
	// ------------------------------------------------------------------

	private void TcpAcceptLoop(TcpListener listener, CancellationToken token)
	{
		while (!token.IsCancellationRequested)
		{
			TcpClient client;
			try
			{
				client = listener.AcceptTcpClient();
			}
			catch (SocketException) { break; }
			catch (ObjectDisposedException) { break; }
			catch (InvalidOperationException) { break; }
			catch (Exception ex)
			{
				GD.PrintErr($"NetworkPoseServer: erro TCP: {ex.Message}");
				continue;
			}

			if (Interlocked.Increment(ref _tcpClientCount) > MaxTcpClients)
			{
				Interlocked.Decrement(ref _tcpClientCount);
				try { client.Close(); } catch { }
				GD.PrintErr("NetworkPoseServer: limite de clientes TCP atingido; conexão recusada.");
				continue;
			}

			var thread = new Thread(() =>
			{
				try { HandleTcpClient(client, token); }
				finally { Interlocked.Decrement(ref _tcpClientCount); }
			})
			{
				IsBackground = true,
				Name = "NetworkPoseTcpClient"
			};
			thread.Start();
		}
	}

	private void HandleTcpClient(TcpClient client, CancellationToken token)
	{
		string clientId = "tcp:" + Guid.NewGuid().ToString("N").Substring(0, 8);
		var entry = new ClientEntry
		{
			Id = clientId,
			Ip = (client.Client.RemoteEndPoint as IPEndPoint)?.Address?.ToString() ?? "tcp",
			LastSeen = DateTime.UtcNow,
			IsTcp = true
		};

		lock (_sync)
		{
			_clients[clientId] = entry;
		}

		GD.Print($"NetworkPoseServer: cliente TCP conectado ({clientId}). Total de clientes: {ClientCount}.");

		try
		{
			using var stream = client.GetStream();
			var buffer = new byte[1024];
			var pending = new StringBuilder();

			long lastActivity = System.Environment.TickCount64;
			long rateWindowStart = lastActivity;
			int messagesInWindow = 0;

			while (!token.IsCancellationRequested)
			{
				if (!stream.DataAvailable)
				{
					// Detecta desconexão do outro lado.
					if (client.Client.Poll(0, SelectMode.SelectRead) && client.Client.Available == 0)
						break;

					if ((System.Environment.TickCount64 - lastActivity) / 1000.0 >= TcpIdleTimeoutSeconds)
						break;

					Thread.Sleep(20);
					continue;
				}

				int bytesRead = stream.Read(buffer, 0, buffer.Length);
				if (bytesRead == 0)
					break;

				lastActivity = System.Environment.TickCount64;

				if (lastActivity - rateWindowStart >= 1000)
				{
					rateWindowStart = lastActivity;
					messagesInWindow = 0;
				}

				pending.Append(Encoding.UTF8.GetString(buffer, 0, bytesRead));

				// Mensagens terminadas em quebra de linha.
				string text = pending.ToString();
				int newline;
				while ((newline = text.IndexOf('\n')) >= 0)
				{
					if (++messagesInWindow > MaxTcpMessagesPerSecond)
						return;

					ApplyTcpMessage(entry, text.Substring(0, newline));
					text = text.Substring(newline + 1);
				}

				// Resto sem quebra de linha: aceita se já for um JSON completo.
				if (text.Trim().Length > 0)
				{
					if (++messagesInWindow > MaxTcpMessagesPerSecond)
						return;

					if (ApplyTcpMessage(entry, text))
						text = string.Empty;
				}

				pending.Clear();
				pending.Append(text);

				// Mensagem maior que o limite: encerra a conexão em vez de
				// acumular dados indefinidamente.
				if (pending.Length > MaxBodyBytes)
					break;
			}
		}
		catch { }
		finally
		{
			lock (_sync)
			{
				if (_clients.TryGetValue(clientId, out var current) && ReferenceEquals(current, entry))
					_clients.Remove(clientId);
				RecalculateTotal();
			}

			try { client.Close(); } catch { }
			GD.Print($"NetworkPoseServer: cliente TCP desconectado ({clientId}).");
		}
	}

	private bool ApplyTcpMessage(ClientEntry entry, string json)
	{
		json = json.Trim();
		if (json.Length == 0)
			return false;

		try
		{
			using var doc = JsonDocument.Parse(json);

			if (doc.RootElement.ValueKind != JsonValueKind.Object)
				return false;

			int raised = 0;
			if (doc.RootElement.TryGetProperty("raised", out var r) &&
				r.ValueKind == JsonValueKind.Number &&
				r.TryGetInt32(out var rv))
			{
				raised = rv;
			}

			raised = Math.Clamp(raised, 0, 100);

			lock (_sync)
			{
				entry.Raised = raised;
				entry.LastSeen = DateTime.UtcNow;
				RecalculateTotal();
			}

			return true;
		}
		catch (JsonException)
		{
			return false;
		}
	}

	// ------------------------------------------------------------------
	// Estado compartilhado
	// ------------------------------------------------------------------

	// Deve ser chamado com _sync já adquirido.
	private void RecalculateTotal()
	{
		int total = 0;
		foreach (var c in _clients.Values)
			total += c.Raised;

		_totalRaised = Math.Min(total, Math.Max(1, MaxRaisedTotal));
	}

	private void PruneExpiredClients()
	{
		var now = DateTime.UtcNow;

		lock (_sync)
		{
			List<string> toRemove = null;

			foreach (var kvp in _clients)
			{
				// Clientes TCP são controlados pela própria conexão.
				if (kvp.Value.IsTcp)
					continue;

				if ((now - kvp.Value.LastSeen).TotalSeconds > ClientTimeoutSeconds)
				{
					if (toRemove == null)
						toRemove = new List<string>();
					toRemove.Add(kvp.Key);
				}
			}

			if (toRemove != null)
			{
				foreach (var id in toRemove)
					_clients.Remove(id);

				RecalculateTotal();
			}
		}
	}

	private class ClientEntry
	{
		public string Id;
		public string Ip;
		public int Raised;
		public DateTime LastSeen;
		public bool IsTcp;
	}

	private class RateBucket
	{
		public DateTime WindowStart;
		public int Count;
	}
}
