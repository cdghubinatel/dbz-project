using Godot;
using System;

/// <summary>
/// Dono do round do duelo: monta mundo, lutadores, HUD e fonte de pose, liga o
/// fluxo puro (`DuelFlow`) às cenas e reage aos disparos estabilizados.
/// </summary>
public partial class DuelDirector : Node3D
{
	private const string GokuScene = "res://scenes/shared/characters/Goku.tscn";
	private const string BuuScene = "res://scenes/shared/characters/KidBuu.tscn";
	private const string WorldScene = "res://scenes/shared/world/World.tscn";
	private const string ImpactScene = "res://scenes/shared/effects/ImpactBurst.tscn";
	private const string MenuScene = "res://scenes/games/duel/DuelMenu.tscn";

	private DuelFlow _flow;
	private Duelist _goku;
	private Duelist _buu;
	private IDuelistInput _inputA;
	private IDuelistInput _inputB;
	private DuelHud _hud;
	private DuelPoseSource _pose;
	private KamehamehaBeam _beam;

	private double _clock;
	private bool _started;
	private double _phaseSince;
	private int _hpA;
	private int _hpB;
	private bool _autoplay;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();
		_autoplay = OS.GetEnvironment("DUEL_AUTOPLAY") == "1";

		BuildWorld();
		BuildCamera();
		BuildFighters();
		BuildHud();
		BuildInputs();

		_beam = new KamehamehaBeam { Name = "KamehamehaBeam" };
		AddChild(_beam);

		AddChild(new BackgroundMusic { Name = "BackgroundMusic" });

		_flow = new DuelFlow("goku", "buu");
		_phaseSince = 0.0;
		_hpA = _flow.HpA;
		_hpB = _flow.HpB;

		_hud.SetCenter("AGUARDANDO CÂMERA...");
		_hud.SetHint("O duelo começa quando os jogadores forem detectados");
		GD.Print("Duel: aguardando câmera.");
	}

	public override void _Process(double delta)
	{
		_clock += delta;

		DuelPoseFrame frame = null;
		_pose?.TryGetLatest(out frame);
		bool twoPlayers = GameSettings.DuelMode == "2p" && !_autoplay;
		_hud.UpdatePreview(frame, twoPlayers);

		if (!_started)
		{
			_inputA.Update(frame, _clock);
			_inputB.Update(frame, _clock);
			UpdateAssist();

			bool keyboard = _inputA is KeyboardDuelistInput;

			if (!DuelReadiness.CanStart(frame, twoPlayers, _autoplay, keyboard))
			{
				_hud.SetCenter("AGUARDANDO CÂMERA...");
				return;
			}

			_started = true;
			_flow.StartRound(_clock);
			_phaseSince = _clock;
			_hpA = _flow.HpA;
			_hpB = _flow.HpB;
			GD.Print("Duel: câmera pronta; round iniciado.");
			_hud.SetHint("");
		}

		DuelPhase before = _flow.Phase;
		_flow.Tick(_clock);
		HandlePhaseChange(before);

		_inputA.Update(frame, _clock);
		_inputB.Update(frame, _clock);

		_goku.SetCharge(_inputA.Charge);
		_buu.SetCharge(_inputB.Charge);
		_goku.SetOutOfFrame(_inputA.OutOfFrame);
		_buu.SetOutOfFrame(_inputB.OutOfFrame);

		if (_flow.Phase == DuelPhase.Fight)
		{
			ConsumeFire("goku", _goku, _buu, _inputA);
			ConsumeFire("buu", _buu, _goku, _inputB);
		}

		SyncDamage();

		_hud.Update(
			_flow,
			_inputA.Charge,
			_inputB.Charge,
			_inputA.OutOfFrame,
			_inputB.OutOfFrame
		);

		UpdateAssist();

		if (_flow.Phase == DuelPhase.RoundResult && _clock - _phaseSince > 2.5)
			_flow.Advance(_clock);
		else if (_flow.Phase == DuelPhase.MatchResult && _clock - _phaseSince > 3.5)
			GetTree().ChangeSceneToFile(MenuScene);
	}

	private void UpdateAssist()
	{
		bool twoPlayers = GameSettings.DuelMode == "2p" && !_autoplay;

		_hud.SetAssist(
			0,
			AssistText("P1", _inputA, "GOKU"),
			AssistColor(_inputA)
		);

		if (twoPlayers)
			_hud.SetAssist(1, AssistText("P2", _inputB, "KID BUU"), AssistColor(_inputB));
		else
			_hud.SetAssist(1, "", new Color(0.6f, 0.7f, 0.8f));
	}

	private static string AssistText(string player, IDuelistInput input, string character)
	{
		if (input is CpuDuelistInput)
			return $"{player}  •  {character}  //  CPU";

		if (input.OutOfFrame)
			return $"{player}  //  ENTRE NO ENQUADRAMENTO";

		if (input.Charge >= DuelRules.MinCharge)
			return $"{player}  //  ESTIQUE OS BRAÇOS PARA DISPARAR!";

		if (input.Charge > 0.03f)
			return $"{player}  //  CARREGANDO {input.Charge * 100.0f:0}%";

		return $"{player}  //  MÃOS JUNTAS NO QUADRIL";
	}

	private static Color AssistColor(IDuelistInput input)
	{
		if (input is CpuDuelistInput)
			return new Color(0.55f, 0.62f, 0.72f);

		if (input.OutOfFrame)
			return new Color(1.0f, 0.45f, 0.45f);

		return input.Charge >= DuelRules.MinCharge
			? new Color(1.0f, 0.78f, 0.30f)
			: new Color(0.45f, 0.85f, 1.0f);
	}

	private void ConsumeFire(
		string duelistId,
		Duelist attacker,
		Duelist defender,
		IDuelistInput input
	)
	{
		if (!input.TryConsumeFire(out float charge, out bool fizzle))
			return;


		if (fizzle)
		{
			_flow.RegisterFire(new FireEvent(duelistId, charge, _clock, true));
			_hud.SetCenter("FIZZLE!");
			GD.Print("Duel: fizzle.");
			return;
		}

		_flow.RegisterFire(new FireEvent(duelistId, charge, _clock, false));

		if (duelistId == "goku")
			(_inputB as CpuDuelistInput)?.NotifyOpponentFire(_clock);
		else
			(_inputA as CpuDuelistInput)?.NotifyOpponentFire(_clock);
		attacker.Fire(charge, defender.GlobalPosition);
		Vector3 from = attacker.GlobalPosition + Vector3.Up * attacker.ChestHeight;
		Vector3 to = defender.GlobalPosition + Vector3.Up * defender.ChestHeight;
		_beam.Fire(from, to, charge);
		GD.Print($"Duel: disparo de {duelistId} com carga {charge:0.00}.");
	}

	private void SyncDamage()
	{
		if (_flow.HpA < _hpA)
		{
			_hpA = _flow.HpA;
			_goku.SetHp(_hpA);
			SpawnImpact(_goku);
			GD.Print($"Duel: dano em goku, HP {_hpA}.");
		}

		if (_flow.HpB < _hpB)
		{
			_hpB = _flow.HpB;
			_buu.SetHp(_hpB);
			SpawnImpact(_buu);
			GD.Print($"Duel: dano em buu, HP {_hpB}.");
		}
	}

	private void SpawnImpact(Duelist target)
	{
		PackedScene scene = GD.Load<PackedScene>(ImpactScene);
		if (scene == null)
			return;

		Node3D impact = scene.Instantiate<Node3D>();
		AddChild(impact);
		Vector3 position = target.GlobalPosition + Vector3.Up * 1.4f;
		impact.GlobalPosition = position;

		if (impact is ImpactBurst burst)
			burst.Play(position);

		GetTree()
			.CreateTimer(1.2)
			.Timeout += () =>
			{
				if (GodotObject.IsInstanceValid(impact))
					impact.QueueFree();
			};
	}

	private void HandlePhaseChange(DuelPhase before)
	{
		if (before == _flow.Phase)
			return;

		_phaseSince = _clock;

		switch (_flow.Phase)
		{
			case DuelPhase.Countdown:
				_hpA = _flow.HpA;
				_hpB = _flow.HpB;
				_hud.SetCenter("CARREGUE!");
				_hud.SetHint("");
				_hud.ShowTutorial(true);
				break;

			case DuelPhase.Fight:
				_hud.ShowTutorial(false);
				_hud.SetCenter("LUTE!");
				_inputA.ResetPending();
				_inputB.ResetPending();
				(_inputA as CpuDuelistInput)?.ResetForRound();
				(_inputB as CpuDuelistInput)?.ResetForRound();
				_goku.ResetForRound();
				_buu.ResetForRound();
				_hpA = _flow.HpA;
				_hpB = _flow.HpB;
				GD.Print($"Duel: round {_flow.RoundIndex} começou.");
				break;

			case DuelPhase.RoundResult:
				string reason = _flow.LastRoundReason switch
				{
					DuelRoundReason.Knockout => "K.O.!",
					DuelRoundReason.Timeout => "TEMPO!",
					DuelRoundReason.SuddenDeath => "MORTE SÚBITA!",
					_ => "ROUND ENCERRADO",
				};

				_hud.SetCenter(
					_flow.LastRound == DuelRoundOutcome.Draw ? $"{reason} EMPATE" : reason
				);
				_hud.SetHint(
					_flow.LastRound == DuelRoundOutcome.Draw
						? "O round conta para os dois"
						: ""
				);
				GD.Print($"Duel: round terminou ({_flow.LastRoundReason}/{_flow.LastRound}).");
				break;

			case DuelPhase.MatchResult:
				string winner =
					_flow.WinsA == _flow.WinsB
						? "EMPATE!"
						: _flow.WinsA > _flow.WinsB
							? "GOKU VENCE!"
							: "KID BUU VENCE!";
				_hud.SetCenter(winner);
				_hud.SetHint("VOLTANDO AO MENU DO DUELO...");
				_hud.ShowTutorial(false);
				GD.Print($"Duel: resultado — {winner}");
				break;
		}
	}

	private void BuildWorld()
	{
		PackedScene world = GD.Load<PackedScene>(WorldScene);
		if (world != null)
			AddChild(world.Instantiate<Node3D>());
	}

	private void BuildCamera()
	{
		Camera3D camera = GetNodeOrNull<Camera3D>("DuelCamera");

		if (camera == null)
		{
			camera = new Camera3D
			{
				Name = "DuelCamera",
				Position = new Vector3(0.0f, 3.1f, 8.6f),
			};

			AddChild(camera);
			camera.LookAt(new Vector3(0.0f, 1.9f, 0.0f));
		}

		camera.Current = true;
		GD.Print($"Duel: câmera atual = {(GetViewport()?.GetCamera3D()?.Name ?? "nenhuma")}.");
	}

	private void BuildFighters()
	{
		_goku = SpawnFighter("goku", GokuScene, new Vector3(-2.8f, 0.0f, 0.0f));
		_buu = SpawnFighter("buu", BuuScene, new Vector3(2.8f, 0.0f, 0.0f));



		bool twoPlayers = GameSettings.DuelMode == "2p" && !_autoplay;
		_goku.SetNameTag(twoPlayers ? "P1  •  GOKU" : "VOCÊ  •  GOKU", new Color(0.4f, 0.85f, 1.0f));
		_buu.SetNameTag(twoPlayers ? "P2  •  KID BUU" : "CPU  •  KID BUU", new Color(1.0f, 0.45f, 0.45f));

		(_buu.Model as KidBuuController)?.SetChestGlowVisible(false);
	}

	private Duelist SpawnFighter(string id, string scenePath, Vector3 position)
	{
		Duelist duelist = new() { Name = id == "goku" ? "Goku" : "KidBuu", Position = position };
		AddChild(duelist);

		PackedScene scene = GD.Load<PackedScene>(scenePath);
		Node3D model = scene.Instantiate<Node3D>();
		duelist.AddChild(model);
		duelist.Bind(id, model);

		if (id == "goku")
		{
			duelist.Configure(0.9143f, 0.0f, 6.44f);
		}
		else
		{
			// Mesma escala usada no Genki Dama (Main.tscn), onde Buu e Goku
			// aparecem proporcionais.
			duelist.Configure(38.0f, 0.0f, 5.27f);
			duelist.ShowChargeOrb(false);
		}

		duelist.RotationDegrees = new Vector3(
			0.0f,
			id == "goku" ? 90.0f : -90.0f,
			0.0f
		);

		return duelist;
	}

	private void BuildHud()
	{
		_hud = new DuelHud { Name = "DuelHud" };
		AddChild(_hud);
	}

	private void BuildInputs()
	{
		bool twoPlayers = GameSettings.DuelMode == "2p" && !_autoplay;

		if (_autoplay)
		{
			_inputA = new CpuDuelistInput(11);
			_inputB = new CpuDuelistInput(29);
			GD.Print("Duel: autoplay (CPU contra CPU).");
			return;
		}

		bool noService = OS.GetEnvironment("DUEL_NO_SERVICE") == "1";
		string sessionToken = OS.GetEnvironment("DUEL_SESSION_TOKEN");

		if (string.IsNullOrEmpty(sessionToken))
			sessionToken = System.Guid.NewGuid().ToString("N");

		if (noService)
		{
			GD.Print("Duel: serviço interno desativado (DUEL_NO_SERVICE=1).");
		}
		else
		{
			GameCatalogEntry entry = GameCatalog.Find("duel");
			string slots = twoPlayers ? "left_right" : "single";
			PoseServiceManager manager = new()
			{
				Name = "PoseServiceManager",
				AutoStart = true,
				AutoStop = true,
				StartupDelaySeconds = 1.0f,
				PoseServiceArgs =
				$"{GameCatalog.BuildPoseArgs(entry)} --duel-slots {slots}"
				+ $" --control-port 5007 --session-token {sessionToken}",
			};

			AddChild(manager);
		}

		_pose = new DuelPoseSource
		{
			Name = "DuelPoseSource",
			SessionToken = sessionToken,
		};

		AddChild(_pose);
		_hud?.SetPreviewEnabled(true);

		bool keyboard = OS.GetEnvironment("DUEL_KEYS") == "1";

		_inputA = keyboard
			? new KeyboardDuelistInput()
			: new PoseDuelistInput(twoPlayers ? "left" : "center");
		_inputB = twoPlayers ? new PoseDuelistInput("right") : new CpuDuelistInput(29);

		if (keyboard)
			GD.Print("Duel: teclado de desenvolvimento (C carrega, F dispara).");
	}
}
