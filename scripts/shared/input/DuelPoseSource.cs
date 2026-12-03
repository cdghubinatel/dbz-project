using Godot;
using System;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;

/// <summary>
/// Fonte UDP do protocolo de pose v2 para o duelo. Guarda o último frame
/// completo (pessoas, slots, gesto, carga e disparo) para o diretor consumir
/// no _Process, sem keypoints nem lógica de visão no Godot.
/// </summary>
public partial class DuelPoseSource : Node
{
	[Export] public string ListenAddress = "127.0.0.1";
	[Export] public int ListenPort = 5005;
	[Export] public float StaleAfterSeconds = 1.0f;
	[Export] public string SessionToken = "";

	[Signal]
	public delegate void FrameReceivedEventHandler();

	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		PropertyNameCaseInsensitive = true,
	};

	private readonly object _sync = new();
	private UdpClient _udp;
	private CancellationTokenSource _cancellation;
	private Thread _receiveThread;

	private DuelPoseFrame _latestFrame;
	private long _lastPacketMilliseconds;
	private bool _hasPacket;
	private bool _loggedUnsupportedVersion;
	private int _receiveErrors;
	private bool _loggedBadSession;

	public override void _Ready()
	{
		StartReceiver();
	}

	public override void _ExitTree()
	{
		StopReceiver();
	}

	/// <summary>
	/// Copia o último frame recebido. Retorna falso se não houver pacote ou se
	/// ele estiver velho demais.
	/// </summary>
	public bool TryGetLatest(out DuelPoseFrame frame, float maxAgeSeconds = -1.0f)
	{
		float maxAge = maxAgeSeconds >= 0.0f ? maxAgeSeconds : StaleAfterSeconds;

		lock (_sync)
		{
			if (!_hasPacket)
			{
				frame = null;
				return false;
			}

			double age = (System.Environment.TickCount64 - _lastPacketMilliseconds) / 1000.0;
			if (age > maxAge)
			{
				frame = null;
				return false;
			}

			frame = _latestFrame;
			return frame != null;
		}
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
				Name = "DuelPoseUDP",
			};

			_receiveThread.Start();
			GD.Print($"DuelPose: ouvindo UDP em {address}:{ListenPort}.");
		}
		catch (Exception exception)
		{
			GD.PrintErr($"DuelPose: falha ao abrir UDP: {exception.Message}");
		}
	}

	private void ReceiveLoop()
	{
		var remote = new IPEndPoint(IPAddress.Any, 0);

		while (_cancellation != null && !_cancellation.IsCancellationRequested)
		{
			try
			{
				byte[] data = _udp.Receive(ref remote);
				if (data.Length == 0)
					continue;

				DuelPoseFrame frame = DuelPoseProtocol.Parse(
					System.Text.Encoding.UTF8.GetString(data)
				);

				if (
					!string.IsNullOrEmpty(SessionToken)
					&& frame.Session != SessionToken
				)
				{
					if (!_loggedBadSession)
					{
						_loggedBadSession = true;
						GD.PrintErr(
							"DuelPose: pacote de outra sessão ignorado (token divergente)."
						);
					}

					continue;
				}

				if (!DuelPoseProtocol.IsSupported(frame.Version))
				{
					if (!_loggedUnsupportedVersion)
					{
						_loggedUnsupportedVersion = true;
						GD.PrintErr($"DuelPose: versão não suportada: {frame.Version}.");
					}

					continue;
				}

				lock (_sync)
				{
					_latestFrame = frame;
					_lastPacketMilliseconds = System.Environment.TickCount64;
					_hasPacket = true;
				}

				CallDeferred(MethodName.EmitFrame);
			}
			catch (SocketException) when (_cancellation?.IsCancellationRequested == true)
			{
				break;
			}
			catch (ObjectDisposedException)
			{
				break;
			}
			catch (Exception exception)
			{
				_receiveErrors++;

				if (_receiveErrors <= 3 || _receiveErrors % 100 == 0)
					GD.PrintErr($"DuelPose: erro ao receber pacote ({_receiveErrors}): {exception.Message}");
			}
		}
	}

	private void EmitFrame()
	{
		EmitSignal(SignalName.FrameReceived);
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
}
