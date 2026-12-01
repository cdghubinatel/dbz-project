using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

/// <summary>
/// Generic object pool for reusing Godot Control nodes to avoid GC allocations.
/// </summary>
public partial class ObjectPool<T> where T : Control, new()
{
	private readonly Stack<T> _available = new();
	private readonly HashSet<T> _inUse = new();
	private readonly int _maxSize;
	private readonly Node _parent;

	public ObjectPool(Node parent, int initialSize = 8, int maxSize = 32)
	{
		_parent = parent;
		_maxSize = maxSize;

		// Pre-warm pool
		for (int i = 0; i < initialSize; i++)
		{
			_available.Push(CreateNode());
		}
	}

	private T CreateNode()
	{
		var node = new T();
		_parent.AddChild(node);
		node.Visible = false;
		node.ProcessMode = Node.ProcessModeEnum.Disabled;
		return node;
	}

	private void ResetNode(T node)
	{
		node.Visible = false;
		node.ProcessMode = Node.ProcessModeEnum.Disabled;
		// Reset transform
		node.Modulate = Colors.White;
		node.Scale = Vector2.One;
		node.Position = Vector2.Zero;
		
		// Remove all children to avoid "already has a parent" errors
		foreach (var child in node.GetChildren())
		{
			node.RemoveChild(child);
			// Don't QueueFree children - they're managed by their own pools
		}
		
		_inUse.Remove(node);
		_available.Push(node);
	}

	public T Rent()
	{
		T node;
		if (_available.Count > 0)
		{
			node = _available.Pop();
		}
		else if (_inUse.Count < _maxSize)
		{
			node = CreateNode();
		}
		else
		{
			// Pool exhausted, reuse oldest in-use (should rarely happen)
			node = _inUse.First();
			_inUse.Remove(node);
			ResetNode(node);
		}

		_inUse.Add(node);
		node.Visible = true;
		node.ProcessMode = Node.ProcessModeEnum.Inherit;
		return node;
	}

	public void Return(T node)
	{
		if (node == null || !_inUse.Contains(node))
			return;

		ResetNode(node);
	}

	public void ReturnAll()
	{
		var toReturn = new List<T>(_inUse);
		foreach (var n in toReturn)
			Return(n);
	}

	public void Clear()
	{
		while (_available.Count > 0)
		{
			var node = _available.Pop();
			if (GodotObject.IsInstanceValid(node))
				node.QueueFree();
		}
		_inUse.Clear();
	}
}

/// <summary>
/// HUD no estilo Dragon Ball Z: painel de scouter, barra de ki,
/// Esferas do Dragão, rastreador de missão, avisos e efeitos de tela cheia.
/// Toda a interface é montada em código para manter os efeitos animados juntos.
/// </summary>
public partial class GameUI : CanvasLayer
{
	private static readonly Color Gold = new Color("ffb020");
	private static readonly Color GoldSoft = new Color("ffd36a");
	private static readonly Color Cyan = new Color("54d9ff");
	private static readonly Color Muted = new Color("8fa6bd");
	private static readonly Color Text = new Color("eaf6ff");
	private static readonly Color Danger = new Color("ff5a3c");

	private const float ResultAutoReturnSeconds = 20.0f;
	private const string MenuScene = "res://scenes/games/genki-dama/MainMenu.tscn";
	private const float SensorPanelWidth = 440.0f;
	private const float SensorPanelHeight = 260.0f;

	private static readonly float[] EnergyMilestones = { 0.25f, 0.5f, 0.75f };

	private static readonly string[] MilestoneToasts =
	{
		"KI EM 25%  //  A TERRA COMEÇA A RESPONDER",
		"METADE DO PODER REUNIDO  //  MANTENHA AS MÃOS ERGUIDAS",
		"ENERGIA CRÍTICA  //  GENKI DAMA INSTÁVEL",
	};

	private const string ReadyToast = "ENERGIA MÁXIMA  //  GENKI DAMA PRONTA";

	private Control _root;
	private EnergyVignette _vignette;
	private KiBar _kiBar;
	private DragonBallRow _balls;
	private PhasePips _pips;
	private Label _powerLabel;
	private Label _percentLabel;
	private Label _alliesValue;
	private Label _rateLabel;
	private Label _objectiveLabel;
	private Label _stepLabel;
	private Label _promptLabel;
	private VBoxContainer _toastBox;
	private Label _sensorStatusValue;
	private Label _sensorDetectedValue;
	private Label _sensorRaisedValue;
	private Label _sensorParticipationValue;
	private Label _sensorGateLabel;
	private Label _sensorMinLabel;
	private HudPanel _sensorPanel;
	private QRCodeDisplay _qrCodeDisplay;
	private Control _resultOverlay;
	private Label _resultStatsLabel;
	private Label _resultHighScoresLabel;
	private Label _resultCountdownLabel;
	private Label _subtitleLabel;  // Legendas das falas
	private Font _fontBody;
	private Font _fontTitle;

	private EnergyManager _energyManager;
	private Main _main;
	private Callable _phaseChangedCallable;
	private Callable _subtitleChangedCallable;

	// Object pools for floating numbers and toasts (avoids GC spikes)
	private ObjectPool<Label> _floatingLabelPool;
	private ObjectPool<PanelContainer> _toastPool;

	private readonly List<(PanelContainer Panel, Label Label, Tween Tween)> _activeToasts = new();
	private readonly bool[] _milestones = new bool[3];
	private bool _readyMilestone;
	private bool _lastGateUnlocked;
	private BattlePhase? _lastPhase;
	private float _sessionElapsed;
	private int _peakCount;
	private float _resultCountdown;
	private bool _resultReturning;
	private string _lastPrompt = string.Empty;
	private float _lastEnergy = -1.0f;
	private int _lastCount = -1;
	private float _time;

	public override void _Ready()
	{
		GD.Print("GameUI: _Ready iniciado.");
		GameSettings.EnsureLoaded();
		GD.Print("GameUI: EnsureLoaded OK.");

		_fontBody = GD.Load<Font>("res://assets/fonts/Rajdhani-SemiBold.ttf");
		_fontTitle = GD.Load<Font>("res://assets/fonts/Bangers-Regular.ttf");
		GD.Print("GameUI: fonts OK.");

		// Initialize object pools
		_floatingLabelPool = new ObjectPool<Label>(this, 8, 16);
		_toastPool = new ObjectPool<PanelContainer>(this, 4, 8);
		GD.Print("GameUI: pools OK.");

		_energyManager = FindEnergyManager();
		_main = GetParent() as Main;
		GD.Print("GameUI: referências OK.");

		GD.Print("GameUI: chamando BuildUi().");
		BuildUi();
		GD.Print("GameUI: BuildUi OK.");
		ApplyUsabilitySettings();
		UpdateReadouts(0.0f, 0);
		UpdateMission();
		ShowToast("SISTEMA DE KI ONLINE  //  COLETA INICIADA", Cyan);

		if (_main != null)
		{
			_phaseChangedCallable = Callable.From<int>(OnPhaseChanged);
			_subtitleChangedCallable = Callable.From<string>(OnSubtitleChanged);

			if (_main.IsConnected(Main.SignalName.PhaseChanged, _phaseChangedCallable))
				_main.Disconnect(Main.SignalName.PhaseChanged, _phaseChangedCallable);

			_main.Connect(Main.SignalName.PhaseChanged, _phaseChangedCallable);

			if (_main.IsConnected(Main.SignalName.SubtitleChanged, _subtitleChangedCallable))
				_main.Disconnect(Main.SignalName.SubtitleChanged, _subtitleChangedCallable);

			_main.Connect(Main.SignalName.SubtitleChanged, _subtitleChangedCallable);
		}
	}

	public override void _ExitTree()
	{
		if (_main != null &&
			GodotObject.IsInstanceValid(_main))
		{
			if (_main.IsConnected(Main.SignalName.PhaseChanged, _phaseChangedCallable))
				_main.Disconnect(Main.SignalName.PhaseChanged, _phaseChangedCallable);

			if (_main.IsConnected(Main.SignalName.SubtitleChanged, _subtitleChangedCallable))
				_main.Disconnect(Main.SignalName.SubtitleChanged, _subtitleChangedCallable);
		}

		// Clean up object pools
		_floatingLabelPool?.Clear();
		_toastPool?.Clear();
	}

	private void ApplyUsabilitySettings()
	{
		if (_sensorPanel != null)
			_sensorPanel.Visible = GameSettings.ShowSensorPanel;

		if (_qrCodeDisplay != null)
			_qrCodeDisplay.VisibleQR = GameSettings.SelectedInputMode == InputMode.Network;

		if (_vignette != null)
		{
			_vignette.ReduceMotion = GameSettings.ReduceMotion || GameSettings.CalmMode;
			_vignette.ReduceFlashing = GameSettings.ReduceFlashing || GameSettings.CalmMode;
		}
	}

	private void OnPhaseChanged(int phase)
	{
		BattlePhase battlePhase = (BattlePhase)phase;
		GD.Print($"GameUI: fase recebida {battlePhase}.");

		if (battlePhase == BattlePhase.Arrival)
		{
			_sessionElapsed = 0.0f;
			_peakCount = 0;
		}

		if (battlePhase == BattlePhase.Finished)
			ShowResult();
		else if (_resultOverlay != null)
			_resultOverlay.Visible = false;

		UpdateMission();
		UpdatePrompt(_energyManager?.GetCurrentEnergy() ?? 0.0f);
	}

	private float _subtitleHideTimer = 0.0f;

	private void OnSubtitleChanged(string subtitle)
	{
		if (_subtitleLabel == null)
			return;

		GD.Print($"GameUI: Legenda recebida: '{subtitle}'");

		if (string.IsNullOrEmpty(subtitle))
		{
			// Don't hide immediately - let the timer handle it
			return;
		}

		_subtitleLabel.Text = subtitle;
		_subtitleLabel.Visible = true;

		// Fade in animation
		_subtitleLabel.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.0f);
		Tween tween = CreateTween();
		tween.TweenProperty(_subtitleLabel, "modulate:a", 1.0f, 0.25f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.Out);

		// Start hide timer based on current voice audio duration
		if (_main != null)
		{
			float duration = _main.GetCurrentVoiceDuration();
			if (duration > 0.0f)
			{
				_subtitleHideTimer = duration;
			}
		}
	}

	private void ShowResult()
	{
		if (_resultOverlay == null)
			return;

		// Save high score
		if (_energyManager != null && _main != null)
		{
			string mode = InputModeInfo.Label(GameSettings.SelectedInputMode);
			float finalEnergy = _energyManager.GetCurrentEnergy();
			bool gateUnlocked = _energyManager.GateUnlocked;
			GameSettings.AddHighScore(_peakCount, _sessionElapsed, mode, finalEnergy, gateUnlocked);
		}

		_resultStatsLabel.Text =
			$"PICO DE ALIADOS: {_peakCount}   //   TEMPO: {FormatDuration(_sessionElapsed)}";

		// Update high scores display
		UpdateHighScoresDisplay();

		// No countdown pressure in Calm Mode
		if (!GameSettings.CalmMode)
		{
			_resultCountdown = ResultAutoReturnSeconds;
			_resultReturning = false;
			_resultCountdownLabel.Text = $"Voltando ao menu em {Mathf.CeilToInt(_resultCountdown)}s";
		}
		else
		{
			_resultCountdownLabel.Text = "Pressione qualquer tecla para voltar ao menu";
		}
		_resultOverlay.Visible = true;
		GD.Print(
			$"GameUI: resultado exibido (pico {_peakCount}, tempo {FormatDuration(_sessionElapsed)})."
		);
	}

	private void UpdateHighScoresDisplay()
	{
		if (_resultHighScoresLabel == null)
			return;

		if (GameSettings.HighScores.Count == 0)
		{
			_resultHighScoresLabel.Text = "Nenhum registro ainda. Seja o primeiro!";
			return;
		}

		var sb = new StringBuilder();
		int rank = 1;
		foreach (var hs in GameSettings.HighScores)
		{
			if (rank > 5) break; // Show top 5
			string modeIcon = hs.Mode == "Camera" ? "📷" : hs.Mode == "Keyboard" ? "⌨" : "📷+⌨";
			string gateIcon = hs.GateUnlocked ? "🔓" : "🔒";
			string timeStr = FormatDuration(hs.DurationSeconds);
			sb.AppendLine($"#{rank}  {modeIcon} {gateIcon}  Aliados: {hs.PeakAllies}  Tempo: {timeStr}  Energia: {hs.FinalEnergy * 100:0}%");
			rank++;
		}

		_resultHighScoresLabel.Text = sb.ToString().TrimEnd();
	}

	private void UpdateResultCountdown(float delta)
	{
		if (_resultOverlay == null || !_resultOverlay.Visible || _resultReturning)
			return;

		// Calm Mode: no automatic countdown, wait for user input
		if (GameSettings.CalmMode)
			return;

		_resultCountdown -= delta;

		if (_resultCountdown > 0.0f)
		{
			_resultCountdownLabel.Text =
				$"Voltando ao menu em {Mathf.CeilToInt(_resultCountdown)}s";
			return;
		}

		ReturnToMenu();
	}

	private void ReturnToMenu()
	{
		if (_resultReturning)
			return;

		_resultReturning = true;
		GD.Print("GameUI: retornando ao menu após o resultado.");
		Error error = GetTree().ChangeSceneToFile(MenuScene);

		if (error != Error.Ok)
		{
			_resultReturning = false;
			_resultCountdown = 5.0f;
			_resultCountdownLabel.Text = $"Falha ao voltar ao menu ({error})";
		}
	}

	private static string FormatDuration(float seconds)
	{
		int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
		return $"{total / 60:00}:{total % 60:00}";
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;

		// Subtitle hide timer
		if (_subtitleHideTimer > 0.0f)
		{
			_subtitleHideTimer -= dt;
			if (_subtitleHideTimer <= 0.0f && _subtitleLabel != null)
			{
				_subtitleLabel.Visible = false;
				_subtitleLabel.Text = string.Empty;
			}
		}

		BattlePhase currentPhase = _main?.Phase ?? BattlePhase.Idle;

		if (currentPhase != BattlePhase.Idle && currentPhase != BattlePhase.Finished)
			_sessionElapsed += dt;

		UpdateResultCountdown(dt);

		// Calm Mode: any input returns to menu from result screen
		if (GameSettings.CalmMode &&
			_resultOverlay != null &&
			_resultOverlay.Visible &&
			!_resultReturning &&
			Input.IsActionJustPressed("ui_accept"))
		{
			ReturnToMenu();
		}

		if (_energyManager == null)
			_energyManager = FindEnergyManager();

		if (_energyManager == null)
			return;

		float energy = Mathf.Clamp(_energyManager.GetCurrentEnergy(), 0.0f, 1.0f);
		int count = _energyManager.RaisedCount;

		if (_lastEnergy >= 0.0f && energy - _lastEnergy > 0.004f)
		{
			_kiBar.Pulse(Mathf.Clamp((energy - _lastEnergy) * 22.0f, 0.12f, 0.55f));
		}

		_lastEnergy = energy;

		UpdateReadouts(energy, count);
		UpdateSensor();
		CheckMilestones(energy);
		UpdateMission();
		UpdatePrompt(energy);
	}

	private EnergyManager FindEnergyManager()
	{
		EnergyManager manager = GetNodeOrNull<EnergyManager>("../EnergyManager");

		if (manager == null)
			manager = GetTree().Root.FindChild("EnergyManager", true, false) as EnergyManager;

		return manager;
	}

	// --- Montagem da interface ---------------------------------------

	private void BuildUi()
	{
		_root = new Control
		{
			Name = "HudRoot",
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		AddChild(_root);
		_root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		_vignette = new EnergyVignette
		{
			Name = "EnergyVignette",
			Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
		};

		_root.AddChild(_vignette);
		_vignette.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		BuildKiPanel();
		BuildMissionPanel();
		BuildSensorPanel();
		BuildHints();
		BuildPrompt();
		BuildSubtitleLabel();
		BuildToastArea();
		BuildResultOverlay();
	}

	private void BuildKiPanel()
	{
		HudPanel panel = new HudPanel
		{
			Name = "KiPanel",
			Position = new Vector2(32.0f, 28.0f),
			Size = new Vector2(444.0f, 306.0f),
		};

		_root.AddChild(panel);

		Label hudTitle = MakeLabel(panel, "GENKI DAMA", 30, Gold, new Vector2(26.0f, 10.0f), 320.0f, true);

		if (_fontTitle != null)
			hudTitle.AddThemeFontOverride("font", _fontTitle);
		MakeLabel(panel, "PROTOCOLO DE ENERGIA  //  TERRA", 11, Muted, new Vector2(28.0f, 50.0f));
		MakeLabel(panel, "PODER DE LUTA", 11, Muted, new Vector2(27.0f, 82.0f));

		_powerLabel = MakeLabel(panel, "1.000", 46, Text, new Vector2(24.0f, 90.0f), 240.0f, true);
		_powerLabel.PivotOffset = new Vector2(80.0f, 28.0f);

		_percentLabel = MakeLabel(
			panel,
			"0%",
			18,
			GoldSoft,
			new Vector2(300.0f, 106.0f),
			118.0f,
			false,
			HorizontalAlignment.Right
		);

		_kiBar = new KiBar
		{
			Name = "KiBar",
			Position = new Vector2(26.0f, 152.0f),
			Size = new Vector2(392.0f, 30.0f),
		};

		panel.AddChild(_kiBar);

		_balls = new DragonBallRow
		{
			Name = "DragonBalls",
			Position = new Vector2(26.0f, 194.0f),
			Size = new Vector2(392.0f, 46.0f),
		};

		panel.AddChild(_balls);

		ColorRect divider = new ColorRect
		{
			Position = new Vector2(26.0f, 248.0f),
			Size = new Vector2(392.0f, 1.0f),
			Color = new Color(1.0f, 1.0f, 1.0f, 0.09f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		panel.AddChild(divider);

		MakeLabel(panel, "ALIADOS", 11, Muted, new Vector2(27.0f, 258.0f));

		_alliesValue = MakeLabel(panel, "0", 30, Gold, new Vector2(100.0f, 241.0f), 90.0f, true);
		_alliesValue.PivotOffset = new Vector2(28.0f, 20.0f);

		_rateLabel = MakeLabel(
			panel,
			"0,00 KI/s",
			12,
			Muted,
			new Vector2(260.0f, 260.0f),
			158.0f,
			false,
			HorizontalAlignment.Right
		);
	}

	private void BuildMissionPanel()
	{
		HudPanel panel = new HudPanel
		{
			Name = "MissionPanel",
			AnchorLeft = 1.0f,
			AnchorRight = 1.0f,
			AnchorTop = 0.0f,
			AnchorBottom = 0.0f,
			OffsetLeft = -404.0f,
			OffsetRight = -32.0f,
			OffsetTop = 28.0f,
			OffsetBottom = 204.0f,
		};

		_root.AddChild(panel);

		MakeLabel(panel, "MISSÃO ATUAL", 11, GoldSoft, new Vector2(22.0f, 14.0f));

		_objectiveLabel = MakeLabel(
			panel,
			"PREPARE-SE",
			20,
			Text,
			new Vector2(22.0f, 34.0f),
			326.0f,
			true
		);

		_objectiveLabel.Size = new Vector2(326.0f, 56.0f);
		_objectiveLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_objectiveLabel.VerticalAlignment = VerticalAlignment.Top;

		ColorRect divider = new ColorRect
		{
			Position = new Vector2(22.0f, 96.0f),
			Size = new Vector2(326.0f, 1.0f),
			Color = new Color(1.0f, 1.0f, 1.0f, 0.09f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		panel.AddChild(divider);

		_pips = new PhasePips
		{
			Position = new Vector2(22.0f, 108.0f),
			Size = new Vector2(326.0f, 18.0f),
		};

		panel.AddChild(_pips);

		_stepLabel = MakeLabel(panel, "EM ESPERA", 11, Muted, new Vector2(22.0f, 136.0f));
	}

	private void BuildSensorPanel()
	{
		// Duas colunas: informações à esquerda e QR Code à direita.
		// A largura/altura fixas mantêm tudo dentro da moldura e da tela.
		const float panelWidth = SensorPanelWidth;
		const float panelHeight = SensorPanelHeight;

		HudPanel panel = new HudPanel
		{
			Name = "SensorPanel",
			Accent = Cyan,
			Cut = 12.0f,
			AnchorLeft = 1.0f,
			AnchorRight = 1.0f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = -32.0f - panelWidth,
			OffsetRight = -32.0f,
			OffsetTop = -32.0f - panelHeight,
			OffsetBottom = -32.0f,
		};

		_sensorPanel = panel;
		_root.AddChild(panel);

		MakeLabel(panel, "SENSOR DE KI", 18, Gold, new Vector2(22.0f, 10.0f), 220.0f, true);

		_sensorStatusValue = MakeLabel(
			panel,
			"ONLINE",
			11,
			new Color("6bffa0"),
			new Vector2(250.0f, 14.0f),
			168.0f,
			false,
			HorizontalAlignment.Right
		);

		MakeLabel(panel, "PESSOAS", 11, Muted, new Vector2(22.0f, 48.0f));

		_sensorDetectedValue = MakeLabel(
			panel,
			"0",
			30,
			Text,
			new Vector2(104.0f, 34.0f),
			90.0f,
			true
		);

		MakeLabel(panel, "COM AS MÃOS", 11, Muted, new Vector2(22.0f, 88.0f));

		_sensorRaisedValue = MakeLabel(
			panel,
			"0",
			30,
			GoldSoft,
			new Vector2(138.0f, 74.0f),
			90.0f,
			true
		);

		MakeLabel(panel, "PARTICIPAÇÃO", 11, Muted, new Vector2(22.0f, 128.0f));

		_sensorParticipationValue = MakeLabel(
			panel,
			"--",
			16,
			Text,
			new Vector2(138.0f, 118.0f),
			120.0f,
			false
		);

		_sensorGateLabel = MakeLabel(
			panel,
			"AGUARDANDO PARTICIPAÇÃO",
			11,
			GoldSoft,
			new Vector2(22.0f, 156.0f),
			220.0f,
			true
		);

		_sensorMinLabel = MakeLabel(
			panel,
			"MÍN. 4 PESSOAS  //  70% COM AS MÃOS",
			10,
			Muted,
			new Vector2(22.0f, 182.0f),
			220.0f
		);

		// Divisória entre a coluna de informações e o QR Code.
		ColorRect divider = new ColorRect
		{
			Position = new Vector2(246.0f, 48.0f),
			Size = new Vector2(1.0f, 194.0f),
			Color = new Color(Cyan.R, Cyan.G, Cyan.B, 0.22f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		panel.AddChild(divider);

		Label qrHint = MakeLabel(
			panel,
			"ESCANEIE PARA DOAR",
			10,
			GoldSoft,
			new Vector2(246.0f, 28.0f),
			176.0f,
			false,
			HorizontalAlignment.Center
		);

		qrHint.Visible = GameSettings.SelectedInputMode == InputMode.Network;

		// QR Code para modo de rede (apenas no modo REDE LOCAL).
		// O tamanho é dinâmico (depende da versão do QR), então alinhamos
		// pela borda direita depois de gerar a matriz.
		_qrCodeDisplay = new QRCodeDisplay
		{
			Name = "QRCodeDisplay",
			ModuleSize = 4,
			VisibleQR = GameSettings.SelectedInputMode == InputMode.Network,
		};

		panel.AddChild(_qrCodeDisplay);

		// URL do QR Code com o IP da LAN e o token da sessão.
		string localIp = GetLocalIpAddress();
		int httpPort = NetworkPoseServer.DefaultHttpPort;

		NetworkPoseServer networkServer =
			GetTree().Root.FindChild("NetworkServer", true, false) as NetworkPoseServer;

		if (networkServer != null)
			httpPort = networkServer.HttpPort;

		_qrCodeDisplay.SetUrl(NetworkSession.BuildUrl(localIp, httpPort));

		_qrCodeDisplay.Position = new Vector2(
			panelWidth - _qrCodeDisplay.Size.X - 18.0f,
			58.0f
		);
	}

	private string GetLocalIpAddress()
	{
		return NetworkAddress.GetPrimaryLanIPv4()?.ToString() ?? "127.0.0.1";
	}

	/// <summary>
	/// Atualiza o QR com a porta HTTP real. Chamado pelo Main depois de
	/// subir o servidor, pois a porta configurada pode estar ocupada.
	/// </summary>
	public void RefreshNetworkQr(int port)
	{
		if (_qrCodeDisplay == null)
			return;

		string localIp = GetLocalIpAddress();
		_qrCodeDisplay.SetUrl(NetworkSession.BuildUrl(localIp, port));
		_qrCodeDisplay.Position = new Vector2(
			SensorPanelWidth - _qrCodeDisplay.Size.X - 18.0f,
			58.0f
		);

		GD.Print($"GameUI: QR atualizado para http://{localIp}:{port}/ (token de sessão).");
	}

	private void BuildResultOverlay()
	{
		_resultOverlay = new Control
		{
			Name = "ResultOverlay",
			Visible = false,
			MouseFilter = Control.MouseFilterEnum.Stop,
		};

		_root.AddChild(_resultOverlay);
		_resultOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		ColorRect dim = new ColorRect
		{
			Color = new Color(0.0f, 0.01f, 0.03f, 0.72f),
			MouseFilter = Control.MouseFilterEnum.Stop,
		};

		_resultOverlay.AddChild(dim);
		dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		HudPanel panel = new HudPanel
		{
			Name = "ResultPanel",
			Accent = Gold,
			Cut = 24.0f,
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 0.5f,
			AnchorBottom = 0.5f,
			OffsetLeft = -380.0f,
			OffsetRight = 380.0f,
			OffsetTop = -260.0f,
			OffsetBottom = 260.0f,
		};

		_resultOverlay.AddChild(panel);

		MakeLabel(panel, "MISSÃO CUMPRIDA", 14, GoldSoft, new Vector2(40.0f, 26.0f), 300.0f);

		Label title = MakeLabel(
			panel,
			"PAZ RESTAURADA",
			58,
			Text,
			new Vector2(36.0f, 48.0f),
			680.0f,
			true
		);

		if (_fontTitle != null)
			title.AddThemeFontOverride("font", _fontTitle);

		MakeLabel(
			panel,
			"A TERRA FOI SALVA PELA ENERGIA DA PLATEIA",
			15,
			Muted,
			new Vector2(40.0f, 120.0f),
			680.0f
		);

		ColorRect divider = new ColorRect
		{
			Position = new Vector2(40.0f, 148.0f),
			Size = new Vector2(680.0f, 1.0f),
			Color = new Color(1.0f, 1.0f, 1.0f, 0.12f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		panel.AddChild(divider);

		_resultStatsLabel = MakeLabel(
			panel,
			"PICO DE ALIADOS: 0",
			18,
			Gold,
			new Vector2(40.0f, 164.0f),
			680.0f
		);

		// High scores label
		Label highScoresTitle = MakeLabel(
			panel,
			"MELHORES RESULTADOS",
			14,
			GoldSoft,
			new Vector2(40.0f, 194.0f),
			300.0f
		);

		_resultHighScoresLabel = MakeLabel(
			panel,
			"",
			13,
			Text,
			new Vector2(40.0f, 212.0f),
			680.0f
		);
		_resultHighScoresLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;

		MakeLabel(
			panel,
			"F5  JOGAR NOVAMENTE     ESC  VOLTAR AO MENU",
			14,
			GoldSoft,
			new Vector2(40.0f, 360.0f),
			680.0f,
			true
		);

		_resultCountdownLabel = MakeLabel(
			panel,
			string.Empty,
			12,
			Muted,
			new Vector2(40.0f, 400.0f),
			680.0f
		);
	}

	private void BuildHints()
	{
		HudPanel panel = new HudPanel
		{
			Name = "ControlHints",
			Accent = new Color("4f7ea8"),
			Cut = 10.0f,
			AnchorLeft = 0.0f,
			AnchorRight = 0.0f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = 32.0f,
			OffsetRight = 442.0f,
			OffsetTop = -92.0f,
			OffsetBottom = -32.0f,
		};

		_root.AddChild(panel);

		HBoxContainer row = new HBoxContainer
		{
			Position = new Vector2(18.0f, 16.0f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		row.AddThemeConstantOverride("separation", 16);
		panel.AddChild(row);

		row.AddChild(BuildKeyHint("+", "ADICIONAR"));
		row.AddChild(BuildKeyHint("-", "REMOVER"));
		row.AddChild(BuildKeyHint("R", "RESETAR"));

		panel.Visible = GameSettings.SelectedInputMode != InputMode.Camera;
	}

	private void BuildPrompt()
	{
		_promptLabel = new Label
		{
			Name = "ContextPrompt",
			Text = string.Empty,
			Visible = false,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = -480.0f,
			OffsetRight = 480.0f,
			OffsetTop = -168.0f,
			OffsetBottom = -118.0f,
		};

		_promptLabel.AddThemeFontSizeOverride("font_size", 24);
		_promptLabel.AddThemeColorOverride("font_color", GoldSoft);
		_promptLabel.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.92f));
		_promptLabel.AddThemeConstantOverride("outline_size", 8);

		_root.AddChild(_promptLabel);
	}

	private void BuildSubtitleLabel()
	{
		_subtitleLabel = new Label
		{
			Name = "SubtitleLabel",
			Text = string.Empty,
			Visible = false,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = -450.0f,
			OffsetRight = 450.0f,
			OffsetTop = -420.0f,
			OffsetBottom = -320.0f,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		};

		_subtitleLabel.AddThemeFontSizeOverride("font_size", 20);
		_subtitleLabel.AddThemeColorOverride("font_color", Text);
		_subtitleLabel.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.95f));
		_subtitleLabel.AddThemeConstantOverride("outline_size", 5);

		if (_fontBody != null)
			_subtitleLabel.AddThemeFontOverride("font", _fontBody);

		// Fundo semi-transparente para legibilidade
		_subtitleLabel.AddThemeStyleboxOverride("normal", new StyleBoxFlat
		{
			BgColor = new Color(0.0f, 0.0f, 0.0f, 0.65f),
			CornerRadiusTopLeft = 8,
			CornerRadiusTopRight = 8,
			CornerRadiusBottomLeft = 8,
			CornerRadiusBottomRight = 8,
			ContentMarginLeft = 20,
			ContentMarginRight = 20,
			ContentMarginTop = 12,
			ContentMarginBottom = 12,
		});

		_root.AddChild(_subtitleLabel);
		// Ensure subtitle is on top of result overlay
		_subtitleLabel.ZIndex = 100;
	}

	private void BuildToastArea()
	{
		_toastBox = new VBoxContainer
		{
			Name = "Toasts",
			Alignment = BoxContainer.AlignmentMode.Begin,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 0.0f,
			AnchorBottom = 0.0f,
			OffsetLeft = -300.0f,
			OffsetRight = 300.0f,
			OffsetTop = 28.0f,
			OffsetBottom = 228.0f,
		};

		_toastBox.AddThemeConstantOverride("separation", 6);
		_root.AddChild(_toastBox);
	}

	private Label MakeLabel(
		Control parent,
		string text,
		int fontSize,
		Color color,
		Vector2 position,
		float width = 0.0f,
		bool outline = false,
		HorizontalAlignment alignment = HorizontalAlignment.Left
	)
	{
		Label label = new Label
		{
			Text = text,
			Position = position,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			HorizontalAlignment = alignment,
		};

		label.AddThemeFontSizeOverride("font_size", fontSize);
		label.AddThemeColorOverride("font_color", color);

		if (_fontBody != null)
			label.AddThemeFontOverride("font", _fontBody);

		if (width > 0.0f)
			label.Size = new Vector2(width, fontSize + 12.0f);

		if (outline)
		{
			label.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.88f));
			label.AddThemeConstantOverride("outline_size", Mathf.Max(3, fontSize / 5));
		}

		parent.AddChild(label);
		return label;
	}

	private Control BuildKeyHint(string key, string action)
	{
		HBoxContainer box = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		box.AddThemeConstantOverride("separation", 6);

		PanelContainer cap = new PanelContainer
		{
			CustomMinimumSize = new Vector2(28.0f, 24.0f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		StyleBoxFlat style = new StyleBoxFlat
		{
			BgColor = new Color(0.06f, 0.095f, 0.145f, 0.95f),
			BorderColor = new Color(Gold.R, Gold.G, Gold.B, 0.55f),
			ContentMarginLeft = 4.0f,
			ContentMarginRight = 4.0f,
			ContentMarginTop = 2.0f,
			ContentMarginBottom = 2.0f,
			CornerRadiusTopLeft = 3,
			CornerRadiusTopRight = 3,
			CornerRadiusBottomRight = 3,
			CornerRadiusBottomLeft = 3,
		};

		style.BorderWidthLeft = 1;
		style.BorderWidthTop = 1;
		style.BorderWidthRight = 1;
		style.BorderWidthBottom = 1;
		cap.AddThemeStyleboxOverride("panel", style);

		Label keyLabel = new Label
		{
			Text = key,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		keyLabel.AddThemeFontSizeOverride("font_size", 13);
		keyLabel.AddThemeColorOverride("font_color", GoldSoft);

		if (_fontBody != null)
			keyLabel.AddThemeFontOverride("font", _fontBody);

		cap.AddChild(keyLabel);

		Label actionLabel = new Label
		{
			Text = action,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		actionLabel.AddThemeFontSizeOverride("font_size", 12);
		actionLabel.AddThemeColorOverride("font_color", Muted);
		actionLabel.Size = new Vector2(74.0f, 24.0f);

		if (_fontBody != null)
			actionLabel.AddThemeFontOverride("font", _fontBody);

		box.AddChild(cap);
		box.AddChild(actionLabel);

		return box;
	}

	// --- Leitura e animação dos dados --------------------------------

	private void UpdateReadouts(float energy, int count)
	{
		_kiBar.ReadyThreshold = _energyManager?.ReadyThreshold ?? 0.995f;
		_kiBar.SetValue(energy);
		_balls.SetProgress(energy);
		_vignette.Intensity = energy;

		int power = Mathf.RoundToInt(1000.0f + Mathf.Pow(energy, 1.18f) * 8999.0f);
		string powerText = FormatPower(power);

		if (_powerLabel.Text != powerText)
		{
			_powerLabel.Text = powerText;
			_powerLabel.AddThemeColorOverride("font_color", EnergyColor(energy));
		}

		string percent = $"{Mathf.RoundToInt(energy * 100.0f)}%";

		if (_percentLabel.Text != percent)
			_percentLabel.Text = percent;

		float ratePerPerson = _energyManager != null ? _energyManager.RatePerPerson : 0.08f;
		int effectivePeople = _energyManager != null
			? Mathf.Min(count, Mathf.Max(1, _energyManager.MaxEffectivePeople))
			: count;
		float rate = effectivePeople * ratePerPerson;
		string rateText = $"{rate.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')} KI/s";

		_peakCount = Mathf.Max(_peakCount, count);

		if (_rateLabel.Text != rateText)
			_rateLabel.Text = rateText;

		if (count != _lastCount)
		{
			if (_lastCount >= 0 && !_root.IsQueuedForDeletion())
			{
				int delta = count - _lastCount;

				if (delta > 0)
				{
					SpawnFloating($"+{delta}", GoldSoft);
					_kiBar.Pulse(0.5f);

					if (_lastCount == 0)
						ShowToast("PRIMEIRA MÃO LEVANTADA  //  ENERGIA RECEBIDA", Gold);
				}
				else if (delta < 0)
				{
					SpawnFloating(delta.ToString(), Danger);
				}

				_alliesValue.Scale = new Vector2(1.22f, 1.22f);
				Tween pop = CreateTween();
				pop.TweenProperty(_alliesValue, "scale", Vector2.One, 0.25f)
					.SetTrans(Tween.TransitionType.Back)
					.SetEase(Tween.EaseType.Out);
			}

			_alliesValue.Text = count.ToString();
			_lastCount = count;
		}
	}

	private void UpdateSensor()
	{
		if (_energyManager == null || _sensorStatusValue == null)
			return;

		int detected = _energyManager.DetectedCount;
		int raised = _energyManager.RaisedCount;
		float participation = _energyManager.Participation;

		_sensorDetectedValue.Text = detected.ToString();
		_sensorRaisedValue.Text = raised.ToString();
		_sensorParticipationValue.Text = detected > 0
			? $"{raised}/{detected}  ({Mathf.RoundToInt(participation * 100.0f)}%)"
			: "--";

		RaisedPersonSourceStatus status = _energyManager.SourceStatus;
		_sensorStatusValue.Text = status switch
		{
			RaisedPersonSourceStatus.Ok => "ONLINE",
			RaisedPersonSourceStatus.WarmingUp => "AQUECENDO",
			RaisedPersonSourceStatus.Stale => "SINAL INSTÁVEL",
			RaisedPersonSourceStatus.Offline => "OFFLINE",
			_ => "DESCONHECIDO",
		};
		_sensorStatusValue.AddThemeColorOverride("font_color", StatusColor(status));

		bool gateEnabled = _energyManager.ParticipationGateEnabled;

		if (!gateEnabled)
		{
			_sensorGateLabel.Text = "GATE DESATIVADO  //  LIVRE";
			_sensorGateLabel.AddThemeColorOverride("font_color", Muted);
		}
		else if (_energyManager.GateUnlocked)
		{
			_sensorGateLabel.Text = "CADEADO LIBERADO  //  100% DISPONÍVEL";
			_sensorGateLabel.AddThemeColorOverride("font_color", new Color("6bffa0"));
		}
		else if (_energyManager.MissingPeople > 0)
		{
			int missing = _energyManager.MissingPeople;
			_sensorGateLabel.Text = $"FALTAM {missing} {PeopleWord(missing)} PARA LIBERAR";
			_sensorGateLabel.AddThemeColorOverride("font_color", Danger);
		}
		else if (_energyManager.MissingRaised > 0)
		{
			int missing = _energyManager.MissingRaised;
			_sensorGateLabel.Text = $"FALTAM {missing} {PeopleWord(missing)} COM AS MÃOS";
			_sensorGateLabel.AddThemeColorOverride("font_color", Gold);
		}
		else
		{
			_sensorGateLabel.Text = "AGUARDANDO PARTICIPAÇÃO";
			_sensorGateLabel.AddThemeColorOverride("font_color", GoldSoft);
		}

		_sensorMinLabel.Text =
			$"MÍN. {_energyManager.MinPeople} PESSOAS  //  " +
			$"{Mathf.RoundToInt(_energyManager.MinParticipation * 100.0f)}% COM AS MÃOS";

		if (gateEnabled && !_lastGateUnlocked && _energyManager.GateUnlocked)
		{
			ShowToast("CADEADO DE ENERGIA LIBERADO  //  100% DISPONÍVEL", Colors.White);
			_vignette.Flash(new Color("c8f4ff"), 0.45f);
			_kiBar.Pulse(0.8f);
		}

		_lastGateUnlocked = _energyManager.GateUnlocked;
	}

	private static string PeopleWord(int count)
	{
		return count == 1 ? "PESSOA" : "PESSOAS";
	}

	private static Color StatusColor(RaisedPersonSourceStatus status)
	{
		return status switch
		{
			RaisedPersonSourceStatus.Ok => new Color("6bffa0"),
			RaisedPersonSourceStatus.WarmingUp => GoldSoft,
			RaisedPersonSourceStatus.Stale => new Color("ff9a3c"),
			RaisedPersonSourceStatus.Offline => Danger,
			_ => Muted,
		};
	}

	private void CheckMilestones(float energy)
	{
		if (energy < 0.02f)
		{
			for (int i = 0; i < _milestones.Length; i++)
				_milestones[i] = false;

			_readyMilestone = false;
			return;
		}

		for (int i = 0; i < EnergyMilestones.Length; i++)
		{
			if (_milestones[i] || energy < EnergyMilestones[i])
				continue;

			_milestones[i] = true;
			ShowToast(MilestoneToasts[i], EnergyColor(EnergyMilestones[i]));
			_kiBar.Pulse(1.0f);
		}

		float readyThreshold = _energyManager?.ReadyThreshold ?? 0.995f;

		if (!_readyMilestone && energy >= readyThreshold)
		{
			_readyMilestone = true;
			ShowToast(ReadyToast, Colors.White);
			_kiBar.Pulse(1.0f);
			_vignette.Flash(new Color("ffe9a3"), 0.75f);
		}
	}

	private void UpdateMission()
	{
		if (_main == null)
			_main = GetParent() as Main;

		BattlePhase phase = _main?.Phase ?? BattlePhase.Idle;

		if (_lastPhase == phase)
			return;

		_lastPhase = phase;

		(string objective, int step, string toast, Color accent) = PhaseInfo(phase);

		_objectiveLabel.Text = objective;
		_pips.SetStep(step);
		_stepLabel.Text = step > 0 ? $"ETAPA {step} / 6" : "EM ESPERA";

		if (!string.IsNullOrEmpty(toast))
			ShowToast(toast, accent);

		_objectiveLabel.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.0f);

		Tween reveal = CreateTween();
		reveal.TweenProperty(_objectiveLabel, "modulate:a", 1.0f, 0.3f);
	}

	private static (string Objective, int Step, string Toast, Color Accent) PhaseInfo(BattlePhase phase)
	{
		return phase switch
		{
			BattlePhase.Arrival => ("KID BUU CHEGOU", 1, "ALVO DETECTADO  //  PODER DE LUTA ELEVADO", Danger),
			BattlePhase.Jump => ("O INIMIGO SE APROXIMA", 1, string.Empty, Gold),
			BattlePhase.Speech => ("OUÇA O PEDIDO DE GOKU", 2, "DISCURSO  //  PEDIDO DE ENERGIA", Cyan),
			BattlePhase.Charging => ("LEVANTE AS MÃOS E DOE ENERGIA", 3, "CARREGAMENTO INICIADO", Gold),
			BattlePhase.Confrontation => ("GENKI DAMA CARREGADA", 4, "GENKI DAMA PRONTA", GoldSoft),
			BattlePhase.Attack => ("LANÇAR A GENKI DAMA", 5, "ATAQUE LIBERADO", Cyan),
			BattlePhase.Impact => ("IMPACTO FINAL", 6, "KID BUU DESTRUÍDO", Colors.White),
			BattlePhase.Finished => ("PAZ RESTAURADA", 6, "PAZ RESTAURADA", Cyan),
			_ => ("PREPARE-SE", 0, string.Empty, Gold),
		};
	}

	private void UpdatePrompt(float energy)
	{
		BattlePhase phase = _main?.Phase ?? BattlePhase.Idle;
		string text;
		Color color;

		switch (phase)
		{
			case BattlePhase.Charging:
				if (_energyManager != null && !_energyManager.SourceUsable)
				{
					text = _energyManager.SourceStatus == RaisedPersonSourceStatus.Offline
						? "SENSOR OFFLINE  //  VERIFIQUE A CÂMERA"
						: "SENSOR INSTÁVEL  //  AGUARDE O SINAL";
					color = _energyManager.SourceStatus == RaisedPersonSourceStatus.Offline
						? Danger
						: new Color("ff9a3c");
				}
				else if (energy >= (_energyManager?.ReadyThreshold ?? 0.995f))
				{
					text = "ENERGIA MÁXIMA  //  GENKI DAMA PRONTA";
					color = Colors.White;
				}
				else if (_energyManager != null &&
					_energyManager.ParticipationGateEnabled &&
					!_energyManager.GateUnlocked &&
					_energyManager.MissingPeople > 0)
				{
					int missing = _energyManager.MissingPeople;
					text = $"FALTAM {missing} {PeopleWord(missing)}  //  CHAME MAIS ALIADOS";
					color = Danger;
				}
				else if (_energyManager != null &&
					_energyManager.ParticipationGateEnabled &&
					!_energyManager.GateUnlocked &&
					_energyManager.MissingRaised > 0)
				{
					int missing = _energyManager.MissingRaised;
					text = $"FALTAM {missing} {PeopleWord(missing)} COM AS MÃOS  //  LIBERE A GENKI DAMA";
					color = Gold;
				}
				else
				{
					text = "+  LEVANTE AS MÃOS  //  DOE ENERGIA";
					color = GoldSoft;
				}

				break;

			case BattlePhase.Confrontation:
				text = "GENKI DAMA CARREGADA  //  AGUARDE O COMANDO";
				color = GoldSoft;
				break;

			case BattlePhase.Attack:
				text = "GENKI DAMA LANÇADA!";
				color = Cyan;
				break;

			default:
				text = string.Empty;
				color = GoldSoft;
				break;
		}

		bool visible = text.Length > 0;

		if (_promptLabel.Visible != visible)
			_promptLabel.Visible = visible;

		if (!visible)
		{
			_lastPrompt = string.Empty;
			return;
		}

		if (text != _lastPrompt)
		{
			_lastPrompt = text;
			_promptLabel.Text = text;
			_promptLabel.AddThemeColorOverride("font_color", color);
		}

		float pulse = 0.68f + 0.32f * (0.5f + 0.5f * Mathf.Sin(_time * 4.5f));
		_promptLabel.Modulate = new Color(1.0f, 1.0f, 1.0f, pulse);
	}

	// --- Feedback ----------------------------------------------------

	private void ShowToast(string message, Color accent)
	{
		if (_toastBox == null || _toastPool == null)
			return;

		// Limit to 4 concurrent toasts - return oldest to pool if at capacity
		while (_activeToasts.Count >= 4)
		{
			var oldest = _activeToasts[0];
			_activeToasts.RemoveAt(0);

			if (GodotObject.IsInstanceValid(oldest.Tween))
				oldest.Tween.Kill();

			_toastPool.Return(oldest.Panel);
		}

		// Rent a panel from the pool
		PanelContainer panel = _toastPool.Rent();

		// Remove from any previous parent before re-parenting to toast box
		if (panel.GetParent() != null)
			panel.GetParent().RemoveChild(panel);

		_toastBox.AddChild(panel); // re-parent to toast box

		// Restyle with the new accent color
		StyleBoxFlat style = new StyleBoxFlat
		{
			BgColor = new Color(0.018f, 0.032f, 0.056f, 0.92f),
			BorderColor = new Color(accent.R, accent.G, accent.B, 0.9f),
			ContentMarginLeft = 14.0f,
			ContentMarginRight = 14.0f,
			ContentMarginTop = 7.0f,
			ContentMarginBottom = 7.0f,
			CornerRadiusTopLeft = 4,
			CornerRadiusTopRight = 4,
			CornerRadiusBottomRight = 4,
			CornerRadiusBottomLeft = 4,
		};

		style.BorderWidthLeft = 2;
		style.BorderWidthTop = 1;
		style.BorderWidthRight = 1;
		style.BorderWidthBottom = 1;
		panel.AddThemeStyleboxOverride("panel", style);

		// Reuse or create label child
		Label label = panel.GetChildOrNull<Label>(0);
		if (label == null)
		{
			label = new Label
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				MouseFilter = Control.MouseFilterEnum.Ignore,
			};
			panel.AddChild(label);
		}

		label.Text = message;
		label.AddThemeFontSizeOverride("font_size", 13);
		label.AddThemeColorOverride("font_color", Text);
		label.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.85f));
		label.AddThemeConstantOverride("outline_size", 3);

		panel.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.0f);

		Tween tween = CreateTween();
		tween.TweenProperty(panel, "modulate:a", 1.0f, 0.18f);
		tween.TweenInterval(2.4f);
		tween.TweenProperty(panel, "modulate:a", 0.0f, 0.35f);
		tween.TweenCallback(Callable.From(() =>
		{
			_activeToasts.RemoveAll(entry => entry.Panel == panel);

			if (GodotObject.IsInstanceValid(panel))
				_toastPool.Return(panel);
		}));

		_activeToasts.Add((panel, label, tween));
	}

	private void SpawnFloating(string message, Color color)
	{
		Label label = _floatingLabelPool.Rent();

		label.Text = message;
		label.Position = new Vector2(168.0f, 232.0f);
		label.MouseFilter = Control.MouseFilterEnum.Ignore;
		label.HorizontalAlignment = HorizontalAlignment.Center;
		label.AddThemeFontSizeOverride("font_size", 20);
		label.AddThemeColorOverride("font_color", color);
		label.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.9f));
		label.AddThemeConstantOverride("outline_size", 5);

		if (label.GetParent() != _root)
		{
			if (label.GetParent() != null)
				label.GetParent().RemoveChild(label);
			_root.AddChild(label);
		}

		Vector2 start = label.Position;

		Tween tween = CreateTween();
		tween.SetParallel(true);
		tween.TweenProperty(label, "position", start + new Vector2(0.0f, -42.0f), 0.85f)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.Out);
		tween.TweenProperty(label, "modulate:a", 0.0f, 0.85f).SetDelay(0.2f);
		tween.Chain().TweenCallback(Callable.From(() =>
		{
			_floatingLabelPool.Return(label);
		}));
	}

	private static Color EnergyColor(float energy)
	{
		energy = Mathf.Clamp(energy, 0.0f, 1.0f);

		if (energy < 0.55f)
			return Cyan.Lerp(Gold, energy / 0.55f);

		return Gold.Lerp(new Color("fff6d0"), (energy - 0.55f) / 0.45f);
	}

	private static string FormatPower(int value)
	{
		string digits = value.ToString(CultureInfo.InvariantCulture);

		if (digits.Length <= 3)
			return digits;

		return digits.Substring(0, digits.Length - 3) + "." + digits.Substring(digits.Length - 3);
	}
}
