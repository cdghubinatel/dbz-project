using Godot;
using System;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;

/// <summary>
/// Fonte de pessoas com as mãos levantadas via rede local HTTP.
/// Faz polling no NetworkPoseServer para obter o total agregado
/// de todos os clientes remotos (celulares/PCs que escanearam o QR Code).
/// Só deve ser instanciado quando GameSettings.SelectedInputMode == InputMode.Network.
///
/// Se o servidor estiver indisponível, o polling continua com backoff
/// e o erro é logado apenas na transição (cai / volta), sem inundar o console.
/// </summary>
public partial class NetworkRaisedPersonSource : RaisedPersonSource
{
	[Export] public string ServerAddress = "127.0.0.1";
	[Export] public int ServerPort = 8080;
	[Export] public float PollIntervalSeconds = 0.5f;
	[Export] public float InitialDelaySeconds = 2.0f; // Tempo para o servidor iniciar
	[Export] public float MaxBackoffSeconds = 5.0f;

	// Nome totalmente qualificado: "HttpClient" também existe em Godot.
	private static readonly System.Net.Http.HttpClient Http = new System.Net.Http.HttpClient
	{
		Timeout = TimeSpan.FromSeconds(1)
	};

	private readonly object _lock = new();
	private Thread _pollThread;
	private CancellationTokenSource _cancellation;
	private int _raisedCount;
	private bool _connected;

	public override int RaisedCount
	{
		get
		{
			lock (_lock)
				return _raisedCount;
		}
	}

	public override int DetectedCount => RaisedCount;

	public override void _Ready()
	{
		StartPolling();
	}

	public override void _ExitTree()
	{
		StopPolling();
	}

	private void StartPolling()
	{
		_cancellation = new CancellationTokenSource();
		var token = _cancellation.Token;

		_pollThread = new Thread(() => PollLoop(token))
		{
			IsBackground = true,
			Name = "NetworkRaisedPersonSource"
		};
		_pollThread.Start();

		GD.Print($"NetworkRaisedPersonSource: polling {ServerAddress}:{ServerPort}/api/total.");
	}

	private void StopPolling()
	{
		try { _cancellation?.Cancel(); } catch { }
	}

	private void PollLoop(CancellationToken token)
	{
		// Espera inicial (fora da thread principal) para o servidor subir.
		if (token.WaitHandle.WaitOne((int)(InitialDelaySeconds * 1000)))
			return;

		bool errorLogged = false;
		string lastError = null;
		int failures = 0;

		while (!token.IsCancellationRequested)
		{
			try
			{
				int total = FetchTotal(token);

				failures = 0;
				if (errorLogged)
				{
					errorLogged = false;
					lastError = null;
					GD.Print("NetworkRaisedPersonSource: conectado ao servidor de rede.");
				}

				ApplyTotal(total);
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex) when (ex is HttpRequestException
									   or SocketException
									   or IOException
									   or OperationCanceledException
									   or TimeoutException
									   or JsonException
									   or InvalidDataException)
			{
				failures++;
				MarkDisconnected();

				string message = Describe(ex);
				if (!errorLogged || message != lastError)
				{
					errorLogged = true;
					lastError = message;
					GD.PrintErr($"NetworkRaisedPersonSource: servidor indisponível ({message}). Tentando novamente...");
				}
			}
			catch (Exception ex)
			{
				// Erro inesperado: loga e segue tentando.
				failures++;
				MarkDisconnected();
				GD.PrintErr($"NetworkRaisedPersonSource: erro inesperado: {ex}");
			}

			// Backoff exponencial enquanto o servidor estiver fora, com teto.
			double delay = PollIntervalSeconds;
			if (failures > 0)
				delay = Math.Min(PollIntervalSeconds * Math.Pow(2, Math.Min(failures, 6)), MaxBackoffSeconds);

			if (token.WaitHandle.WaitOne((int)(delay * 1000)))
				break;
		}
	}

	private int FetchTotal(CancellationToken token)
	{
		string url = $"http://{ServerAddress}:{ServerPort}/api/total";
		string json = Http.GetStringAsync(url, token).GetAwaiter().GetResult();

		using var doc = JsonDocument.Parse(json);
		if (doc.RootElement.TryGetProperty("total", out var total) &&
			total.ValueKind == JsonValueKind.Number &&
			total.TryGetInt32(out int value))
		{
			return value;
		}

		throw new InvalidDataException("resposta sem o campo 'total'");
	}

	private void ApplyTotal(int total)
	{
		bool changed;
		lock (_lock)
		{
			_connected = true;
			changed = total != _raisedCount;
			_raisedCount = total;
		}

		if (changed)
			EmitCountChanged(total);
	}

	private void MarkDisconnected()
	{
		bool changed = false;
		lock (_lock)
		{
			if (_connected || _raisedCount != 0)
			{
				_connected = false;
				changed = _raisedCount != 0;
				_raisedCount = 0;
			}
		}

		if (changed)
			EmitCountChanged(0);
	}

	// O sinal precisa ser emitido na thread principal do Godot.
	private void EmitCountChanged(int value)
	{
		try
		{
			if (!GodotObject.IsInstanceValid(this))
				return;

			CallDeferred(GodotObject.MethodName.EmitSignal, SignalName.CountChanged, value);
		}
		catch (ObjectDisposedException) { }
	}

	private static string Describe(Exception ex)
	{
		if (ex is OperationCanceledException)
			return "tempo esgotado";

		// Mensagem mais curta: a causa real costuma estar na exceção interna.
		var inner = ex.InnerException;
		return inner != null ? inner.Message : ex.Message;
	}
}
