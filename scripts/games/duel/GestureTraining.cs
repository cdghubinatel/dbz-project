using Godot;
using System;
using System.Globalization;
using System.IO;
using System.Linq;

/// <summary>
/// Treino isolado de gestos: mostra a câmera, as flags do detector e o
/// progresso de carga/disparo, sem HP, rounds ou IA.
/// </summary>
public partial class GestureTraining : Node3D
{
	private const string GokuScene = "res://scenes/shared/characters/Goku.tscn";
	private const string WorldScene = "res://scenes/shared/world/World.tscn";
	private const string MenuScene = "res://scenes/games/duel/DuelMenu.tscn";

	private readonly GestureTrainingState _state = new();

	private DuelPoseSource _pose;
	private PosePreview _preview;
	private Label _stepCharge;
	private Label _stepFire;
	private Label _chargeLabel;
	private Label _statusLabel;
	private Label _signalLabel;
	private Label _diagLabel;
	private Label _recordingLabel;
	private Label _centerLabel;
	private ProgressBar _chargeBar;
	private string _recordingPath = "";

	private bool _lastChargeSeen;
	private bool _lastFireSeen;
	private bool _lastReady;

	public override void _Ready()
	{
		BuildWorld();
		BuildCamera();
		BuildGoku();
		BuildHud();
		BuildPoseInput();

		GD.Print("Treino: aguardando câmera.");
	}

	public override void _Process(double delta)
	{
		DuelPoseFrame frame = null;
		_pose?.TryGetLatest(out frame);
		_preview?.SetFrame(frame, false);

		DuelPerson person = frame?.People?.FirstOrDefault(p => p.Slot == "center");
		_state.Observe(person, Time.GetTicksMsec() / 1000.0);

		if (_state.ChargeSeen && !_lastChargeSeen)
			GD.Print("Treino: carga detectada.");

		if (_state.FireSeen && !_lastFireSeen)
			GD.Print("Treino: disparo detectado.");

		if (_state.Ready && !_lastReady)
			GD.Print("Treino: pronto.");

		_lastChargeSeen = _state.ChargeSeen;
		_lastFireSeen = _state.FireSeen;
		_lastReady = _state.Ready;

		UpdateHud(frame, person);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel"))
			GetTree().ChangeSceneToFile(MenuScene);
	}

	private void UpdateHud(DuelPoseFrame frame, DuelPerson person)
	{
		_stepCharge.Text = $"1. MÃOS NO QUADRIL, BRAÇOS DOBRADOS   [{(_state.ChargeSeen ? "✓" : "—")}]";
		_stepFire.Text = $"2. ESTIQUE OS BRAÇOS PARA CIMA OU À FRENTE   [{(_state.FireSeen ? "✓" : "—")}]";
		_chargeLabel.Text = $"Carga: {_state.Charge * 100.0f:0}%";
		_chargeBar.Value = _state.Charge * 100.0f;
		_signalLabel.Text =
			$"SINAL: mãos no quadril [{(person?.HandsTogether == true ? "✓" : "—")}]"
			+ $"  braços esticados [{(person?.ArmsExtended == true ? "✓" : "—")}]";

		UpdateDiagnostics(frame, person);
		UpdateRecording(frame);

		if (_state.Ready)
		{
			_centerLabel.Text = "PRONTO! VOCÊ DOMINOU O KAMEHAMEHA";
			_centerLabel.Modulate = new Color(0.35f, 0.95f, 0.55f);
			_statusLabel.Text = "ESC para voltar ao menu";
		}
		else if (!_state.InFrame)
		{
			_centerLabel.Text = "ENTRE NO ENQUADRAMENTO";
			_centerLabel.Modulate = new Color(1.0f, 0.55f, 0.35f);
			_statusLabel.Text = "O treino começa quando você for detectado";
		}
		else if (_state.FireSeen)
		{
			_centerLabel.Text = "DISPARO! ✓";
			_centerLabel.Modulate = new Color(0.45f, 0.9f, 1.0f);
			_statusLabel.Text = "Agora carregue e dispare de novo";
		}
		else
		{
			_centerLabel.Text = "";
			_statusLabel.Text = "Mãos no quadril com os cotovelos dobrados; depois estique os braços";
		}
	}

	private void UpdateDiagnostics(DuelPoseFrame frame, DuelPerson person)
	{
		Color normal = new(0.45f, 0.85f, 1.0f);
		Color warning = new(1.0f, 0.55f, 0.35f);

		if (frame == null)
		{
			_diagLabel.Text = "DIAG: sem pacotes recentes";
			_diagLabel.Modulate = normal;
			return;
		}

		if (!frame.Telemetry)
		{
			_diagLabel.Text = "DIAG: sem telemetria (serviço antigo)";
			_diagLabel.Modulate = normal;
			return;
		}

		if (person == null)
		{
			_diagLabel.Text = "DIAG: aguardando pessoa";
			_diagLabel.Modulate = normal;
			return;
		}

		GestureDiagnostics diag = person.Diagnostics;
		if (diag == null)
		{
			_diagLabel.Text = "DIAG: sem geometria (replay)";
			_diagLabel.Modulate = normal;
			return;
		}

		string source = diag.TorsoSource == "hips"
			? "quadril"
			: diag.TorsoSource == "fallback" ? "fallback" : "—";

		_diagLabel.Text =
			$"DIAG: tronco {FormatValue(diag.Torso, "0.00")} ({source})"
			+ $"  kp {diag.Visible}/17  conf {FormatValue(person.Confidence, "0.00")}"
			+ $"  fps {FormatValue(frame.Fps, "0")}  track {person.Id}\n"
			+ $"PUNHOS {FormatScore(diag.WristConfidence, 0)}/{FormatScore(diag.WristConfidence, 1)}"
			+ $"  QUADRIS {FormatScore(diag.HipConfidence, 0)}/{FormatScore(diag.HipConfidence, 1)}"
			+ $"  COTOVELOS {FormatAngle(diag.ElbowDegrees, 0)}°/{FormatAngle(diag.ElbowDegrees, 1)}°"
			+ $"  gesto {person.Gesture}";

		bool suspicious =
			(diag.Torso >= 0.0f && diag.Torso < 0.10f)
			|| HasLowScore(diag.WristConfidence)
			|| (person.Gesture == "charging" && HasBentElbowAbove(diag.ElbowDegrees, 140.0f));

		_diagLabel.Modulate = suspicious ? warning : normal;
	}

	private void UpdateRecording(DuelPoseFrame frame)
	{
		string fileName = _recordingPath.Length > 0
			? $" {Path.GetFileName(_recordingPath)}"
			: "";

		switch (frame?.Recording)
		{
			case "on":
				_recordingLabel.Text = $"GRAVANDO{fileName}";
				_recordingLabel.Modulate = new Color(0.45f, 0.85f, 1.0f);
				break;
			case "full":
				_recordingLabel.Text = $"GRAVAÇÃO CHEIA{fileName}";
				_recordingLabel.Modulate = new Color(1.0f, 0.55f, 0.35f);
				break;
			case "error":
				_recordingLabel.Text = $"ERRO AO GRAVAR{fileName}";
				_recordingLabel.Modulate = new Color(1.0f, 0.35f, 0.35f);
				break;
			default:
				_recordingLabel.Text = frame == null
					? "SEM PACOTES RECENTES"
					: "SEM GRAVAÇÃO";
				_recordingLabel.Modulate = new Color(0.62f, 0.75f, 0.86f);
				break;
		}
	}

	private static string FormatValue(float value, string format) =>
		value < 0.0f ? "—" : value.ToString(format, CultureInfo.InvariantCulture);

	private static string FormatScore(float[] values, int index) =>
		values != null && index < values.Length ? FormatValue(values[index], "0.00") : "—";

	private static string FormatAngle(float[] values, int index) =>
		values != null && index < values.Length ? FormatValue(values[index], "0") : "—";

	private static bool HasLowScore(float[] values) =>
		values != null && values.Any(value => value >= 0.0f && value < 0.5f);

	private static bool HasBentElbowAbove(float[] values, float limit) =>
		values != null && values.Any(value => value > limit);

	private void BuildHud()
	{
		CanvasLayer layer = new() { Name = "TrainingHud" };
		AddChild(layer);

		Control root = new()
		{
			Name = "TrainingRoot",
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		layer.AddChild(root);
		root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		Font titleFont = GD.Load<FontFile>("res://assets/fonts/Bangers-Regular.ttf");
		Font bodyFont = GD.Load<FontFile>("res://assets/fonts/Rajdhani-SemiBold.ttf");
		Font boldFont = GD.Load<FontFile>("res://assets/fonts/Rajdhani-Bold.ttf");

		Label title = MakeLabel("TREINO DE GESTO", titleFont, 46, new Color(1.0f, 0.72f, 0.22f), true);
		title.Position = new Vector2(48, 30);
		root.AddChild(title);

		Label subtitle = MakeLabel(
			"APRENDA A CARREGAR E DISPARAR",
			boldFont,
			15,
			new Color(0.45f, 0.85f, 1.0f)
		);
		subtitle.Position = new Vector2(50, 82);
		root.AddChild(subtitle);

		_stepCharge = MakeLabel("", boldFont, 22, new Color(0.9f, 0.96f, 1.0f));
		_stepCharge.Position = new Vector2(48, 130);
		root.AddChild(_stepCharge);

		_stepFire = MakeLabel("", boldFont, 22, new Color(0.9f, 0.96f, 1.0f));
		_stepFire.Position = new Vector2(48, 166);
		root.AddChild(_stepFire);

		_chargeLabel = MakeLabel("Carga: 0%", bodyFont, 20, new Color(1.0f, 0.78f, 0.30f));
		_chargeLabel.Position = new Vector2(48, 214);
		root.AddChild(_chargeLabel);

		_chargeBar = new ProgressBar
		{
			Name = "ChargeBar",
			MinValue = 0,
			MaxValue = 100,
			Value = 0,
			ShowPercentage = false,
			CustomMinimumSize = new Vector2(320, 20),
			Position = new Vector2(48, 244),
		};

		root.AddChild(_chargeBar);

		_statusLabel = MakeLabel("", bodyFont, 18, new Color(0.62f, 0.75f, 0.86f));
		_statusLabel.Position = new Vector2(48, 276);
		root.AddChild(_statusLabel);

		_signalLabel = MakeLabel("", bodyFont, 15, new Color(0.45f, 0.85f, 1.0f));
		_signalLabel.Position = new Vector2(48, 306);
		root.AddChild(_signalLabel);

		_diagLabel = MakeLabel("", bodyFont, 15, new Color(0.45f, 0.85f, 1.0f));
		_diagLabel.Position = new Vector2(48, 334);
		root.AddChild(_diagLabel);

		_recordingLabel = MakeLabel("", bodyFont, 15, new Color(0.62f, 0.75f, 0.86f));
		_recordingLabel.Position = new Vector2(48, 382);
		root.AddChild(_recordingLabel);

		_centerLabel = MakeLabel("", titleFont, 34, new Color(1.0f, 1.0f, 1.0f), true);
		_centerLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_centerLabel.AnchorLeft = 0.0f;
		_centerLabel.AnchorRight = 1.0f;
		_centerLabel.AnchorTop = 0.5f;
		_centerLabel.AnchorBottom = 0.5f;
		_centerLabel.OffsetTop = -40;
		_centerLabel.OffsetBottom = 40;
		root.AddChild(_centerLabel);

		_preview = new PosePreview
		{
			Name = "PosePreview",
			AnchorLeft = 1.0f,
			AnchorRight = 1.0f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = -296.0f,
			OffsetRight = -24.0f,
			OffsetTop = -196.0f,
			OffsetBottom = -64.0f,
		};

		root.AddChild(_preview);
		_preview.SetEnabled(true);
	}

	private static Label MakeLabel(string text, Font font, int size, Color color, bool outline = false)
	{
		Label label = new() { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };

		if (font != null)
			label.AddThemeFontOverride("font", font);

		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);

		if (outline)
		{
			label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
			label.AddThemeConstantOverride("outline_size", 8);
		}

		return label;
	}

	private void BuildWorld()
	{
		PackedScene world = GD.Load<PackedScene>(WorldScene);
		if (world != null)
			AddChild(world.Instantiate<Node3D>());
	}

	private void BuildCamera()
	{
		Camera3D camera = new()
		{
			Name = "TrainingCamera",
			Position = new Vector3(0.0f, 3.1f, 8.6f),
		};

		AddChild(camera);
		camera.LookAt(new Vector3(0.0f, 1.9f, 0.0f));
		camera.Current = true;
	}

	private void BuildGoku()
	{
		Duelist goku = new() { Name = "Goku", Position = new Vector3(-2.8f, 0.0f, 0.0f) };
		AddChild(goku);

		PackedScene scene = GD.Load<PackedScene>(GokuScene);
		if (scene == null)
			return;

		Node3D model = scene.Instantiate<Node3D>();
		goku.AddChild(model);
		goku.Bind("goku", model);
		goku.Configure(0.9143f, 0.0f, 6.44f);
		goku.RotationDegrees = new Vector3(0.0f, 90.0f, 0.0f);
		goku.ShowChargeOrb(false);
	}

	private void BuildPoseInput()
	{
		string sessionToken = OS.GetEnvironment("DUEL_SESSION_TOKEN");
		if (string.IsNullOrEmpty(sessionToken))
			sessionToken = Guid.NewGuid().ToString("N");

		bool noService = OS.GetEnvironment("DUEL_NO_SERVICE") == "1";

		if (!noService)
		{
			GameCatalogEntry entry = GameCatalog.Find("duel");
			string userDirectory = ProjectSettings.GlobalizePath("user://");
			_recordingPath = LandmarkRecording.BuildPath(userDirectory, DateTime.Now);

			PoseServiceManager manager = new()
			{
				Name = "PoseServiceManager",
				AutoStart = true,
				AutoStop = true,
				StartupDelaySeconds = 1.0f,
				PoseServiceArgs =
					$"{GameCatalog.BuildPoseArgs(entry)} --duel-slots single"
					+ $" --control-port 5007 --session-token {sessionToken}"
					+ $" {LandmarkRecording.BuildArgument(_recordingPath)}",
			};

			AddChild(manager);
		}

		_pose = new DuelPoseSource
		{
			Name = "DuelPoseSource",
			SessionToken = sessionToken,
		};

		AddChild(_pose);
	}
}
