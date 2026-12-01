using Godot;
using System;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

/// <summary>
/// Recebe contagens de um serviço de pose local via UDP. O serviço é o
/// responsável por câmera, inferência, tracker e ROI; este nó apenas aplica
/// o contrato de estado/contagem no jogo.
/// </summary>
public partial class PoseRaisedPersonSource : RaisedPersonSource
{
	[Export] public string ListenAddress = "127.0.0.1";
	[Export] public int ListenPort = 5005;
	[Export] public float StaleAfterSeconds = 1.0f;
	[Export] public float OfflineAfterSeconds = 3.0f;
	[Export] public float WarmupTimeoutSeconds = 5.0f;

	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		PropertyNameCaseInsensitive = true,
	};

	private readonly object _sync = new();
	private UdpClient _udp;
	private CancellationTokenSource _cancellation;
	private Thread _receiveThread;

	private PoseFrame _latestFrame;
	private long _lastPacketMilliseconds;
	private bool _hasPacket;
	private bool _loggedUnsupportedVersion;

	private int _detected;
	private int _raised;
	private double _timeSinceStart;
	private RaisedPersonSourceStatus _status = RaisedPersonSourceStatus.WarmingUp;

	public override int RaisedCount => _raised;

	public override int DetectedCount => _detected;

	public override RaisedPersonSourceStatus Status => _status;

	public override void _Ready()
	{
		InputActions.Ensure();
		StartReceiver();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey key && key.Echo)
			return;

		if (@event.IsActionPressed(InputActions.EnergyReset))
			EmitSignal(SignalName.ResetRequested);
	}

	public override void _Process(double delta)
	{
		_timeSinceStart += delta;

		PoseFrame frame;
		long lastPacketMilliseconds;
		bool hasPacket;

		lock (_sync)
		{
			frame = _latestFrame;
			lastPacketMilliseconds = _lastPacketMilliseconds;
			hasPacket = _hasPacket;
		}

		if (!hasPacket)
		{
			if (_timeSinceStart >= WarmupTimeoutSeconds)
				SetStatus(RaisedPersonSourceStatus.Offline);
			else
				SetStatus(RaisedPersonSourceStatus.WarmingUp);

			SetCounts(0, 0);
			return;
		}

		double ageSeconds =
			(System.Environment.TickCount64 - lastPacketMilliseconds) / 1000.0;

		if (ageSeconds >= OfflineAfterSeconds)
		{
			SetStatus(RaisedPersonSourceStatus.Offline);
			SetCounts(0, 0);
			return;
		}

		if (ageSeconds >= StaleAfterSeconds)
		{
			SetStatus(RaisedPersonSourceStatus.Stale);
			return;
		}

		if (frame == null)
			return;

		if (frame.Version > 1)
		{
			if (!_loggedUnsupportedVersion)
			{
				_loggedUnsupportedVersion = true;
				GD.PrintErr($"PoseInput: versão de protocolo não suportada: {frame.Version}.");
			}

			SetStatus(RaisedPersonSourceStatus.Offline);
			return;
		}

		RaisedPersonSourceStatus frameStatus = ParseStatus(frame.Status);

		if (frameStatus == RaisedPersonSourceStatus.Offline)
		{
			SetStatus(RaisedPersonSourceStatus.Offline);
			SetCounts(0, 0);
			return;
		}

		if (frameStatus == RaisedPersonSourceStatus.WarmingUp)
		{
			SetStatus(RaisedPersonSourceStatus.WarmingUp);
			SetCounts(0, 0);
			return;
		}

		SetStatus(frameStatus);

		if (frameStatus == RaisedPersonSourceStatus.Stale)
			return;

		SetCounts(frame.Detected, frame.Raised);
	}

	public override void _ExitTree()
	{
		StopReceiver();
	}

	private void StartReceiver()
	{
		try
		{
			IPAddress address = IPAddress.TryParse(ListenAddress, out IPAddress parsed)
				? parsed
				: IPAddress.Loopback;

			_udp = new UdpClient(new IPEndPoint(address, ListenPort));
			_cancellation = new CancellationTokenSource();
			_receiveThread = new Thread(ReceiveLoop)
			{
				IsBackground = true,
				Name = "PoseInputUDP",
			};

			_receiveThread.Start();
			GD.Print($"PoseInput: ouvindo UDP em {address}:{ListenPort}.");
		}
		catch (Exception exception)
		{
			SetStatus(RaisedPersonSourceStatus.Offline);
			GD.PrintErr($"PoseInput: falha ao abrir UDP: {exception.Message}");
		}
	}

	private void ReceiveLoop()
	{
		var remote = new IPEndPoint(IPAddress.Any, 0);

		while (!_cancellation.IsCancellationRequested)
		{
			try
			{
				byte[] data = _udp.Receive(ref remote);

				if (data.Length == 0)
					continue;

				PoseFrame frame = JsonSerializer.Deserialize<PoseFrame>(
					data,
					JsonOptions
				);

				if (frame == null)
					continue;

				lock (_sync)
				{
					_latestFrame = frame;
					_lastPacketMilliseconds = System.Environment.TickCount64;
					_hasPacket = true;
				}
			}
			catch (SocketException) when (_cancellation.IsCancellationRequested)
			{
				break;
			}
			catch (ObjectDisposedException)
			{
				break;
			}
			catch (Exception exception)
			{
				GD.PrintErr($"PoseInput: erro ao receber pacote: {exception.Message}");
			}
		}
	}

	private void StopReceiver()
	{
		_cancellation?.Cancel();
		_udp?.Close();

		if (_receiveThread != null && _receiveThread.IsAlive)
			_receiveThread.Join(200);

		_cancellation?.Dispose();
		_cancellation = null;
		_udp = null;
	}

	private void SetCounts(int detected, int raised)
	{
		detected = Mathf.Max(0, detected);
		raised = Mathf.Clamp(raised, 0, detected);

		bool raisedChanged = raised != _raised;
		_detected = detected;
		_raised = raised;

		if (raisedChanged)
			EmitSignal(SignalName.CountChanged, _raised);
	}

	private void SetStatus(RaisedPersonSourceStatus status)
	{
		if (_status == status)
			return;

		_status = status;
		EmitSignal(SignalName.StatusChanged, (int)_status);
		GD.Print($"PoseInput: status {_status}.");
	}

	private static RaisedPersonSourceStatus ParseStatus(string value)
	{
		return value?.ToLowerInvariant() switch
		{
			"offline" => RaisedPersonSourceStatus.Offline,
			"stale" => RaisedPersonSourceStatus.Stale,
			"warming_up" => RaisedPersonSourceStatus.WarmingUp,
			_ => RaisedPersonSourceStatus.Ok,
		};
	}

	public sealed class PoseFrame
	{
		[JsonPropertyName("v")]
		public int Version { get; set; }

		[JsonPropertyName("seq")]
		public long Sequence { get; set; }

		[JsonPropertyName("status")]
		public string Status { get; set; } = "ok";

		[JsonPropertyName("detected")]
		public int Detected { get; set; }

		[JsonPropertyName("raised")]
		public int Raised { get; set; }

		[JsonPropertyName("fps")]
		public float Fps { get; set; }
	}
}
