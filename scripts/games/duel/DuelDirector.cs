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

	private bool TwoPlayers =>
		(_tournament || GameSettings.DuelMode == "2p") && !_autoplay;

	private DuelLaunchMode _launchMode;
	private bool _attract;
	private bool _tournament;
	private string _playerALabel = "GOKU";
	private string _playerBLabel = "KID BUU";
	private string _returnScene = "";
	private readonly BestChargeTracker _bestCharge = new();
	private bool _matchRecorded;
	private double _attractStartedAt;
	private Camera3D _camera;
	private readonly HitStop _hitStop = new();
	private readonly System.Collections.Generic.List<Tween> _damageTweens = new();
	private double _shakeUntil;
	private float _shakeStrength;
	private double _clashHintUntil;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();

		_launchMode = DuelLaunch.Mode;
		_attract = _launchMode == DuelLaunchMode.Attract;
		_tournament = _launchMode == DuelLaunchMode.Tournament;
		_playerALabel = DuelLaunch.PlayerALabel;
		_playerBLabel = DuelLaunch.PlayerBLabel;
		_returnScene = DuelLaunch.ReturnScene;

		if (string.IsNullOrEmpty(_playerALabel))
			_playerALabel = "GOKU";
		if (string.IsNullOrEmpty(_playerBLabel))
			_playerBLabel = "KID BUU";

		DuelLaunch.Clear();
		_autoplay = _attract || OS.GetEnvironment("DUEL_AUTOPLAY") == "1";

		BuildWorld();
		BuildCamera();
		BuildFighters();
		BuildHud();
		BuildInputs();

		_beam = new KamehamehaBeam { Name = "KamehamehaBeam" };
		AddChild(_beam);

		if (DisplayServer.GetName() != "headless")
			AddChild(new BackgroundMusic { Name = "BackgroundMusic" });

		_flow = new DuelFlow("goku", "buu");
		_phaseSince = 0.0;
		_hpA = _flow.HpA;
		_hpB = _flow.HpB;

		if (_attract)
		{
			_attractStartedAt = _clock;
			_hud.SetCenter("");
			_hud.SetHint("");
		}
		else
		{
			_hud.SetCenter("AGUARDANDO CÂMERA...");
			_hud.SetHint("O duelo começa quando os jogadores forem detectados");
			GD.Print("Duel: aguardando câmera.");
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (_attract)
		{
			if (_clock - _attractStartedAt < 0.5)
				return;

			if (@event is InputEventKey or InputEventMouseButton)
			{
				DuelLaunch.Clear();
				GetTree().ChangeSceneToFile(MenuScene);
			}

			return;
		}

		if (!@event.IsActionPressed("ui_cancel"))
			return;

		DuelLaunch.Clear();
		string target =
			_tournament && !string.IsNullOrEmpty(_returnScene)
				? _returnScene
				: MenuScene;
		GetTree().ChangeSceneToFile(target);
	}

	public override void _ExitTree()
	{
		Engine.TimeScale = 1.0;

		foreach (Tween tween in _damageTweens.ToArray())
			tween.Kill();

		_damageTweens.Clear();
	}

	public override void _Process(double delta)
	{
		_clock += delta;

		if (_clashHintUntil > 0.0 && _clock >= _clashHintUntil)
		{
			_clashHintUntil = 0.0;

			if (_flow != null && _flow.Phase == DuelPhase.Fight)
			{
				_hud.SetCenter("");
				_hud.SetHint("");
			}
		}

		double nowReal = Time.GetTicksMsec() / 1000.0;

		if (_hitStop.Expired(nowReal))
			Engine.TimeScale = 1.0;

		UpdateShake(nowReal);

		DuelPoseFrame frame = null;
		_pose?.TryGetLatest(out frame);
		bool twoPlayers = TwoPlayers;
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

		if (_flow.TryTakeClash(out ClashEvent clash))
			PlayClash(clash);

		_inputA.Update(frame, _clock);
		_inputB.Update(frame, _clock);

		_goku.SetCharge(_inputA.Charge);
		_buu.SetCharge(_inputB.Charge);
		_goku.SetOutOfFrame(_inputA.OutOfFrame);
		_buu.SetOutOfFrame(_inputB.OutOfFrame);

		if (_flow.Phase == DuelPhase.Fight)
		{
			if (_flow.ClashPending)
			{
				_inputA.ResetPending();
				_inputB.ResetPending();
			}
			else
			{
				ConsumeFire("goku", _goku, _buu, _inputA);
				ConsumeFire("buu", _buu, _goku, _inputB);
			}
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
		{
			_flow.Advance(_clock);
		}
		else if (_flow.Phase == DuelPhase.MatchResult)
		{
			if (_attract)
			{
				if (_clock - _phaseSince > 2.0)
				{
					DuelLaunch.StartAttract();
					GetTree().ReloadCurrentScene();
				}
			}
			else if (_tournament)
			{
				if (_clock - _phaseSince > 2.5 && !_matchRecorded)
				{
					_matchRecorded = true;
					string winner =
						_flow.WinsA > _flow.WinsB ? _playerALabel : _playerBLabel;
					DuelStats.RecordTournamentMatch(_bestCharge.Best);
					TournamentRuntime.SetPendingWinner(winner);
					GetTree().ChangeSceneToFile(
						string.IsNullOrEmpty(_returnScene) ? MenuScene : _returnScene
					);
				}
			}
			else
			{
				if (Input.IsActionJustPressed("ui_accept"))
				{
					GetTree().ReloadCurrentScene();
				}
				else if (_clock - _phaseSince > 3.5)
				{
					GetTree().ChangeSceneToFile(MenuScene);
				}
			}
		}
	}

	private void UpdateAssist()
	{
		bool twoPlayers = TwoPlayers;

		_hud.SetAssist(
			0,
			DuelAssist.Text(_tournament ? _playerALabel : "P1", _inputA, _playerALabel),
			DuelAssist.Color(_inputA)
		);

		if (twoPlayers)
			_hud.SetAssist(
				1,
				DuelAssist.Text(_tournament ? _playerBLabel : "P2", _inputB, _playerBLabel),
				DuelAssist.Color(_inputB)
			);
		else
			_hud.SetAssist(1, "", new Color(0.6f, 0.7f, 0.8f));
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

		if (_tournament)
			_bestCharge.ObserveShot(charge, false);

		// A resposta automática existe só para a atração/autoplay (CPU × CPU).
		// Contra o jogador ela transformava todo disparo numa janela de
		// confronto e o dano virava a diferença de carga (1-3 de HP).
		if (input is CpuDuelistInput)
		{
			if (duelistId == "goku")
				(_inputB as CpuDuelistInput)?.NotifyOpponentFire(_clock);
			else
				(_inputA as CpuDuelistInput)?.NotifyOpponentFire(_clock);
		}
		attacker.Fire(charge, defender.GlobalPosition);
		Vector3 from = attacker.GlobalPosition + Vector3.Up * attacker.ChestHeight;
		Vector3 to = defender.GlobalPosition + Vector3.Up * defender.ChestHeight;
		_beam.Fire(from, to, charge);
		GD.Print($"Duel: disparo de {duelistId} com carga {charge:0.00}.");
	}

	private void PlayClash(ClashEvent clash)
	{
		Vector3 fromA = _goku.GlobalPosition + Vector3.Up * _goku.ChestHeight;
		Vector3 fromB = _buu.GlobalPosition + Vector3.Up * _buu.ChestHeight;

		_beam.Clear();
		_beam.StartClash(
			fromA,
			fromB,
			clash.ChargeA,
			clash.ChargeB,
			clash.WinnerId == "goku",
			(float)DuelFlow.ClashSeconds
		);

		_hud.SetCenter("CONFRONTO!");
		_hud.SetHint("DISPUTA DE KI");
		_clashHintUntil = _clock + DuelFlow.ClashSeconds;
		GD.Print($"Duel: confronto {clash.ChargeA:0.00} x {clash.ChargeB:0.00}.");
	}

	private void SyncDamage()
	{
		if (_flow.HpA < _hpA)
		{
			int damage = _hpA - _flow.HpA;
			_hpA = _flow.HpA;
			_goku.SetHp(_hpA);
			SpawnImpact(_goku, damage);
			DamageNumber(_goku, damage);
			TriggerImpactFeedback(damage);
			GD.Print($"Duel: dano em goku, HP {_hpA}.");
		}

		if (_flow.HpB < _hpB)
		{
			int damage = _hpB - _flow.HpB;
			_hpB = _flow.HpB;
			_buu.SetHp(_hpB);
			SpawnImpact(_buu, damage);
			DamageNumber(_buu, damage);
			TriggerImpactFeedback(damage);
			GD.Print($"Duel: dano em buu, HP {_hpB}.");
		}
	}

	private void TriggerImpactFeedback(int damage)
	{
		double nowReal = Time.GetTicksMsec() / 1000.0;
		_hitStop.Trigger(nowReal);
		Engine.TimeScale = _autoplay ? 0.25 : 0.05;
		_shakeUntil = nowReal + 0.25;
		float strength = Mathf.Clamp(0.04f + damage * 0.0015f, 0.04f, 0.16f);
		_shakeStrength = _autoplay ? strength * 0.4f : strength;
	}

	private void UpdateShake(double nowReal)
	{
		if (_camera == null)
			return;

		if (nowReal >= _shakeUntil)
		{
			_camera.HOffset = 0.0f;
			_camera.VOffset = 0.0f;
			return;
		}

		float remaining = (float)((_shakeUntil - nowReal) / 0.25);
		float amplitude = _shakeStrength * remaining;
		_camera.HOffset = (float)GD.RandRange(-amplitude, amplitude);
		_camera.VOffset = (float)GD.RandRange(-amplitude, amplitude);
	}

	private void DamageNumber(Duelist target, int damage)
	{
		Label3D label = new()
		{
			Text = $"-{damage}",
			FontSize = 48,
			OutlineSize = 14,
			Modulate = new Color(1.0f, 0.85f, 0.35f),
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			NoDepthTest = true,
			PixelSize = 0.006f,
		};

		AddChild(label);
		Vector3 start = target.GlobalPosition + Vector3.Up * (target.Height * 0.75f);
		label.GlobalPosition = start;

		Tween tween = CreateTween();
		_damageTweens.Add(tween);
		tween.Finished += () => _damageTweens.Remove(tween);
		tween.TweenProperty(label, "global_position", start + Vector3.Up * 0.7f, 0.55f);
		tween.Parallel().TweenProperty(label, "modulate:a", 0.0f, 0.55f);
		tween.TweenCallback(
			Callable.From(() =>
			{
				if (GodotObject.IsInstanceValid(label))
					label.QueueFree();
			})
		);
	}

	private void SpawnImpact(Duelist target, int damage)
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
				// Descarta um disparo da tela de resultado, mas deixa o da
				// contagem valer no "LUTE!". O serviço já zerou a carga.
				_inputA.ResetPending();
				_inputB.ResetPending();
				_hud.SetCenter("CARREGUE!");
				_hud.SetHint("");
				_hud.ShowTutorial(true);
				break;

			case DuelPhase.Fight:
				_hud.ShowTutorial(false);
				_hud.SetCenter("LUTE!");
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
							? $"{_playerALabel} VENCE!"
							: $"{_playerBLabel} VENCE!";
				_hud.SetCenter(winner);
				_hud.ShowTutorial(false);
				_hud.SetHint(DuelAssist.ResultHint(_attract, _tournament));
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
		_camera = camera;
		GD.Print($"Duel: câmera atual = {(GetViewport()?.GetCamera3D()?.Name ?? "nenhuma")}.");
	}

	private void BuildFighters()
	{
		_goku = SpawnFighter("goku", GokuScene, new Vector3(-2.8f, 0.0f, 0.0f));
		_buu = SpawnFighter("buu", BuuScene, new Vector3(2.8f, 0.0f, 0.0f));



		bool twoPlayers = TwoPlayers;
		string labelA = _tournament
			? _playerALabel
			: twoPlayers
				? "P1  •  GOKU"
				: "VOCÊ  •  GOKU";
		string labelB = _tournament
			? _playerBLabel
			: twoPlayers
				? "P2  •  KID BUU"
				: "CPU  •  KID BUU";

		_goku.SetNameTag(labelA, new Color(0.4f, 0.85f, 1.0f));
		_buu.SetNameTag(labelB, new Color(1.0f, 0.45f, 0.45f));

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
		_hud.SetPreviewEnabled(!_attract);
		_hud.SetAttract(_attract);
		_hud.SetPlayerNames(_playerALabel, _playerBLabel);
	}

	private void BuildInputs()
	{
		bool twoPlayers = TwoPlayers;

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
