using Godot;
using System;
using System.Threading.Tasks;

/// <summary>
/// Diretor da cena: conduz a chegada do Kid Buu, o discurso do Goku,
/// o carregamento da Genki Dama e o ataque final.
/// </summary>
public partial class Main : Node3D
{
	private const string MenuScene = "res://scenes/games/genki-dama/MainMenu.tscn";

	[Signal]
	public delegate void PhaseChangedEventHandler(int phase);

	[Signal]
	public delegate void SubtitleChangedEventHandler(string subtitle);

	[Export]
	public GokuController Goku;

	[Export]
	public GenkiDamaController GenkiDama;

	[Export]
	public EnergyManager EnergyManager;

	[Export]
	public KidBuuController KidBuu;

	[Export]
	public GokuVoiceController GokuVoice;

	[Export]
	public BuuVoiceController BuuVoice;

	[Export]
	public CameraDirector Camera;

	[Export]
	public ImpactBurst Impact;

	[Export]
	public RandomEvents RandomEvents;

	[Export]
	public NetworkPoseServer NetworkServer;

	[ExportGroup("Posicionamento")]
	[Export]
	public Vector3 BuuSpawn = new Vector3(12.0f, -0.2f, 7.0f);

	[Export]
	public Vector3 BuuGuardSpot = new Vector3(5.0f, 0.0f, 4.0f);

	[Export]
	public float BuuFacingOffsetDegrees = 10.0f;

	[Export]
	public float GokuTurnDegrees = 12.0f;

	[Export]
	public float BuuJumpDuration = 1.5f;

	[Export]
	public float BuuJumpHeight = 4.0f;

	[ExportGroup("Tempos")]
	[Export]
	public bool AutoStart = true;

	[Export]
	public float IntroDelay = 0.8f;

	[Export]
	public float PreSpeechDelay = 0.5f;

	[Export]
	public float ChargingSettleTime = 2.6f;

	[Export]
	public float FrustrationDelay = 12.0f;

	[Export]
	public float AttackPrepDelay = 0.8f;

	[Export]
	public float FarewellDelay = 0.25f;

	[ExportGroup("Ataque")]
	[Export]
	public float OrbFlightTime = 1.4f;

	[Export]
	public float OrbArcHeight = 2.0f;

	[Export]
	public float OrbImpactScale = 2.9f;

	private bool _starting;

	public BattlePhase Phase { get; private set; } = BattlePhase.Idle;

	private void SetPhase(BattlePhase phase)
	{
		Phase = phase;

		// A energia só é contabilizada quando o Goku começa a carregar.
		// Antes disso, a plateia pode levantar as mãos à vontade: a HUD
		// pode mostrar a contagem, mas a barra não sobe.
		if (EnergyManager != null)
			EnergyManager.CollectEnabled = phase == BattlePhase.Charging;

		EmitSignal(SignalName.PhaseChanged, (int)phase);
		GD.Print($"Main: fase '{phase}'.");
	}

	public override void _Ready()
	{
		GD.Print("Main: _Ready iniciado.");
		InputActions.Ensure();
		GD.Print("Main: InputActions OK.");
		KioskMode.ApplyIfRequested();
		GD.Print("Main: KioskMode OK.");
		GameSettings.EnsureLoaded();
		GD.Print("Main: GameSettings OK.");
		GameSettings.ApplyAudio();
		GD.Print("Main: ApplyAudio OK.");
		ResolveNodes();
		GD.Print("Main: ResolveNodes OK.");

		if (Goku == null || GenkiDama == null || KidBuu == null || Camera == null)
		{
			GD.PrintErr($"Main: nós nulos - Goku:{Goku == null}, GenkiDama:{GenkiDama == null}, KidBuu:{KidBuu == null}, Camera:{Camera == null}");
			return;
		}

		GD.Print("Main: nós OK.");

		if (EnergyManager != null)
			EnergyManager.CollectEnabled = false;

		GD.Print("Main: EnergyManager OK.");

		Skeleton3D skeleton = Goku.GetSkeleton();

		if (skeleton == null)
		{
			GD.PrintErr("Main: Skeleton3D do Goku não encontrado.");
			return;
		}

		GD.Print("Main: skeleton OK.");

		GenkiDama.Setup(skeleton);
		GD.Print("Main: GenkiDama.Setup OK.");

		// Conectar RandomEvents (eventos aleatórios durante carregamento)
		if (RandomEvents == null)
		{
			RandomEvents = GetNodeOrNull<RandomEvents>("RandomEvents");
			if (RandomEvents == null)
			{
				RandomEvents = new RandomEvents { Name = "RandomEvents" };
				AddChild(RandomEvents);
				GD.Print("Main: RandomEvents criado programaticamente.");
			}
		}

		if (RandomEvents != null)
		{
			RandomEvents.EnergyManager = EnergyManager;
			RandomEvents.GokuVoice = GokuVoice;
			RandomEvents.EnergyVignette = GetNodeOrNull<EnergyVignette>("../EnergyVignette");
		}

		// Serviço de pose configurado por jogo: o menu usa o preview e encerra o
		// processo ao abrir a batalha; aqui a cena do jogo assume o serviço com o
		// mesmo --config, para a ROI calibrada valer durante a partida.
		if (GameSettings.SelectedInputMode == InputMode.Camera ||
			GameSettings.SelectedInputMode == InputMode.CameraKeyboard)
		{
			PoseServiceManager poseManager = GetNodeOrNull<PoseServiceManager>("PoseServiceManager");
			if (poseManager != null)
			{
				poseManager.PoseServiceArgs = GameCatalog.BuildPoseArgs(GameCatalog.Find(GameCatalog.GenkiDamaId));
				GD.Print($"Main: args do serviço de pose = {poseManager.PoseServiceArgs}");
			}
		}

		// Inicializar servidor de rede para coop multi-dispositivo (apenas no modo rede)
		if (GameSettings.SelectedInputMode == InputMode.Network)
		{
			// O modo de rede não usa câmera: evita subir o serviço de pose.
			PoseServiceManager poseManager = GetNodeOrNull<PoseServiceManager>("PoseServiceManager");
			if (poseManager != null)
				poseManager.AutoStart = false;

			// Só iniciar se já houver um nó NetworkServer na cena (evita problemas no modo replay/headless)
			if (NetworkServer == null)
			{
				NetworkServer = GetNodeOrNull<NetworkPoseServer>("NetworkServer");
			}

			if (NetworkServer != null)
			{
				try
				{
					NetworkServer.Start();
					GD.Print("Main: servidor de rede iniciado (modo coop local).");

					int httpPort = NetworkServer.ActiveHttpPort > 0
						? NetworkServer.ActiveHttpPort
						: NetworkServer.HttpPort;

					if (NetworkServer.ActiveHttpPort > 0)
					{
						GD.Print($"Main: porta HTTP ativa = {httpPort}.");

						// A porta pode ter mudado (8080 ocupada). Atualiza o QR.
						GameUI gameUi = GetNodeOrNull<GameUI>("GameUI");
						if (gameUi == null)
							gameUi = GetTree().Root.FindChild("GameUI", true, false) as GameUI;

						gameUi?.RefreshNetworkQr(httpPort);

						// Verifica/libera a porta realmente usada no firewall.
						NetworkFirewall.EnsureAccessInBackground(
							httpPort,
							DisplayServer.GetName() != "headless"
						);
					}
					else
					{
						GD.PrintErr("Main: HTTP não iniciou; o QR Code não funcionará até liberar uma porta.");
					}

					// Adicionar fonte de entrada de rede e usá-la no EnergyManager.
					// O EnergyManager já executou _Ready (filhos antes do pai) e
					// havia escolhido a fonte local, então precisamos trocá-la aqui.
					var networkInput = GetNodeOrNull<NetworkRaisedPersonSource>("NetworkInput");
					if (networkInput == null)
					{
						networkInput = new NetworkRaisedPersonSource
						{
							Name = "NetworkInput",
							ServerAddress = "127.0.0.1",
							ServerPort = httpPort,
						};
						AddChild(networkInput);
						GD.Print("Main: fonte de entrada de rede adicionada.");
					}
					else
					{
						networkInput.ServerPort = httpPort;
					}

					EnergyManager?.SetSource(networkInput);
				}
				catch (Exception ex)
				{
					GD.PrintErr($"Main: falha ao iniciar modo de rede: {ex.Message}");
				}
			}
			else
			{
				GD.Print("Main: modo de rede selecionado mas nenhum NetworkServer na cena. Servidor não iniciado.");
			}
		}

		// Inclina levemente o Goku na direção do Buu, sem tirá-lo
		// do eixo da câmera.
		Goku.Rotation = new Vector3(
			0.0f,
			Mathf.DegToRad(GokuTurnDegrees),
			0.0f
		);

		ConnectVoices();

		// Apply subtitle setting to voice controllers
		if (GokuVoice != null)
			GokuVoice.EnableSubtitles = GameSettings.ShowSubtitles;
		if (BuuVoice != null)
			BuuVoice.EnableSubtitles = GameSettings.ShowSubtitles;

		KidBuu.PlaceAt(BuuSpawn);

		if (Camera != null)
		{
			Camera.Snap(
				ShotOpening().Position,
				ShotOpening().LookAt,
				ShotOpening().Fov
			);

			// A abertura mostra o Buu de frente.
			KidBuu.FaceTowards(Camera.GlobalPosition + Vector3.Up * 2.6f);
		}

		_starting = true;

		if (AutoStart)
			_ = RunSequence();
		else
			_starting = false;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey key && key.Echo)
			return;

		if (@event.IsActionPressed(InputActions.OperatorMenu))
		{
			GetViewport().SetInputAsHandled();
			ChangeToMenu();
			return;
		}

		if (@event.IsActionPressed(InputActions.OperatorRestart))
		{
			GetViewport().SetInputAsHandled();
			ReloadBattle();
		}
	}

	private void ChangeToMenu()
	{
		Error error = GetTree().ChangeSceneToFile(MenuScene);

		if (error != Error.Ok)
			GD.PrintErr($"Main: falha ao voltar ao menu: {error}");
	}

	private void ReloadBattle()
	{
		Error error = GetTree().ReloadCurrentScene();

		if (error != Error.Ok)
			GD.PrintErr($"Main: falha ao reiniciar a batalha: {error}");
	}

	private void ResolveNodes()
	{
		Goku ??= GetNodeOrNull<GokuController>("Goku");
		GenkiDama ??= GetNodeOrNull<GenkiDamaController>("GenkiDama");
		EnergyManager ??= GetNodeOrNull<EnergyManager>("EnergyManager");
		KidBuu ??= GetNodeOrNull<KidBuuController>("KidBuu");
		GokuVoice ??= GetNodeOrNull<GokuVoiceController>("GokuVoice");
		BuuVoice ??= GetNodeOrNull<BuuVoiceController>("BuuVoice");
		Camera ??= GetNodeOrNull<CameraDirector>("CameraRig");
		Impact ??= GetNodeOrNull<ImpactBurst>("ImpactBurst");

		if (Goku == null)
			GD.PrintErr("Main: Goku não encontrado.");
		if (GenkiDama == null)
			GD.PrintErr("Main: GenkiDama não encontrada.");
		if (KidBuu == null)
			GD.PrintErr("Main: Kid Buu não encontrado.");
		if (Camera == null)
			GD.PrintErr("Main: CameraDirector não encontrado.");
	}

	private void ConnectVoices()
	{
		if (Goku != null && GokuVoice != null)
		{
			GokuVoice.CueStarted += OnGokuCueStarted;
			GokuVoice.CueFinished += OnGokuCueFinished;
		}

		if (KidBuu != null && BuuVoice != null)
		{
			BuuVoice.CueStarted += OnBuuCueStarted;
			BuuVoice.CueFinished += OnBuuCueFinished;
		}
	}

	private void OnGokuCueStarted(string cue, string subtitle)
	{
		Goku.StartTalking();
		// Forward subtitle to GameUI via signal
		EmitSignal(SignalName.SubtitleChanged, subtitle);
	}

	private void OnGokuCueFinished(string cue)
	{
		Goku.StopTalking();
		EmitSignal(SignalName.SubtitleChanged, string.Empty);
	}

	private void OnBuuCueStarted(string cue, string subtitle)
	{
		if (cue == BuuVoiceController.CueArrival ||
			cue == BuuVoiceController.CueNotices)
		{
			KidBuu.StartTalking();
		}
		EmitSignal(SignalName.SubtitleChanged, subtitle);
	}

	private void OnBuuCueFinished(string cue)
	{
		KidBuu.StopTalking();
		EmitSignal(SignalName.SubtitleChanged, string.Empty);
	}

	private async Task RunSequence()
	{
		try
		{
			await Wait(IntroDelay);

			// --- Chegada do Buu -------------------------------------
			SetPhase(BattlePhase.Arrival);

			KidBuu.PlaceAt(BuuSpawn);

			Camera.SetShot(
				ShotOpening().Position,
				ShotOpening().LookAt,
				1.2f,
				ShotOpening().Fov
			);

			KidBuu.FaceTowards(Camera.GlobalPosition + Vector3.Up * 2.6f);

			await PlayAndWait(BuuVoice, BuuVoiceController.CueArrival);

			// --- Salto para perto do Goku ---------------------------
			SetPhase(BattlePhase.Jump);

			BuuVoice?.PlayCue(BuuVoiceController.CueMove);

			Camera.FollowShot(
				KidBuu,
				new Vector3(5.5f, 2.8f, 7.0f),
				new Vector3(0.0f, 2.4f, 0.0f),
				1.6f
			);

			KidBuu.JumpTo(
				BuuGuardSpot,
				BuuJumpDuration,
				BuuJumpHeight,
				Goku.GlobalPosition + Vector3.Up * 3.0f,
				BuuFacingOffsetDegrees
			);

			await Wait(BuuJumpDuration);

			await Wait(0.4f);

			// --- Discurso inicial, câmera só no Goku ----------------
			SetPhase(BattlePhase.Speech);

			await Wait(PreSpeechDelay);

			// Corte seco para o close do Goku: o Buu sai de cena.
			Camera.Snap(
				ShotSpeech().Position,
				ShotSpeech().LookAt,
				ShotSpeech().Fov
			);

			GokuVoice?.PlayCue(GokuVoiceController.CueIntro);

			await WaitWhilePlaying(GokuVoice);

			// --- Goku levanta os braços -----------------------------
			SetPhase(BattlePhase.Charging);

			Camera.SetShot(
				ShotCharging().Position,
				ShotCharging().LookAt,
				1.2f,
				ShotCharging().Fov
			);

			Goku.StartCharging();

			await Wait(ChargingSettleTime);
			await Wait(0.5f);

			Camera.SetShot(
				ShotOrb().Position,
				ShotOrb().LookAt,
				1.4f,
				ShotOrb().Fov
			);

			// --- Espera a energia chegar ao máximo ------------------
			await WaitForEnergy();

			// --- Goku conseguiu (ainda só ele em cena) --------------
			await PlayAndWait(GokuVoice, GokuVoiceController.CueSuccess);

			await Wait(AttackPrepDelay);

			// --- Penúltima fala: Buu volta ao enquadramento ---------
			SetPhase(BattlePhase.Confrontation);

			Camera.Snap(
				ShotTwoShot().Position,
				ShotTwoShot().LookAt,
				ShotTwoShot().Fov
			);

			BuuVoice?.PlayCue(BuuVoiceController.CueNotices);

			KidBuu.ReactToGenkiDama();

			GokuVoice?.PlayCue(GokuVoiceController.CueAttackPrep);

			await WaitWhilePlaying(GokuVoice);

			// --- A Genki Dama entra no Buu e o faz brilhar ---------
			SetPhase(BattlePhase.Attack);

			BuuVoice?.PlayCue(BuuVoiceController.CueHit);

			// Ponto de brilho no peito: é para lá que o orbe vai e de onde
			// a explosão parte.
			Vector3 impactPoint = KidBuu.GetChestGlowPosition();

			// O orbe voa até o peito e penetra no corpo do Buu.
			Tween flight = GenkiDama.FlyTo(
				impactPoint,
				OrbFlightTime,
				OrbArcHeight,
				OrbImpactScale
			);

			Goku.PlayThrow(impactPoint);

			// O brilho/flame do Goku some suavemente enquanto o orbe voa.
			GenkiDama.FadeAuraOut(1.6f);

			await Wait(FarewellDelay);

			GokuVoice?.PlayCue(GokuVoiceController.CueFarewell);

			// O Buu só assume a guarda quando o último discurso começa.
			KidBuu.SetOrbWatch(true);

			await ToSignal(flight, Tween.SignalName.Finished);

			// Atingido: o orbe é absorvido e ele baixa a guarda.
			KidBuu.SetOrbWatch(false);

			// A Genki Dama some no ponto de brilho do peito e esse ponto
			// cresce até o fim da fala.
			GenkiDama.Consume();

			KidBuu.BeginGlow(Mathf.Max(GokuVoice?.GetRemainingTime() ?? 1.0f, 0.5f));

			await WaitWhilePlaying(GokuVoice);

			// --- Explosão final -------------------------------------
			SetPhase(BattlePhase.Impact);

			Impact?.Play(impactPoint);

			BuuVoice?.PlayCue(BuuVoiceController.CueImpact);

			// O brilho estoura no mesmo instante em que o Buu explode.
			KidBuu.Explode();

			await Wait(3.0f);

			SetPhase(BattlePhase.Finished);

			Camera.SetShot(
				ShotOpening().Position,
				ShotOpening().LookAt,
				1.4f,
				ShotOpening().Fov
			);

			await Wait(1.5f);

			GD.Print("Main: sequência concluída.");
		}
		catch (System.Exception exception)
		{
			GD.PrintErr($"Main: sequência interrompida: {exception}");
		}
		finally
		{
			_starting = false;
		}
	}

	private async Task WaitForEnergy()
	{
		bool frustrationDone = false;
		bool receivedDone = false;
		float idle = 0.0f;

		var tree = GetTree();
		if (tree == null)
			return;

		while (EnergyManager != null && !EnergyManager.IsReady() && IsInsideTree())
		{
			await ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			if (!IsInsideTree() || tree == null)
				break;

			float delta = (float)GetProcessDeltaTime();

			if (EnergyManager.RaisedCount > 0)
			{
				idle = 0.0f;

				if (!receivedDone && GokuVoice != null && !GokuVoice.IsPlaying)
				{
					receivedDone = true;
					GokuVoice.PlayCue(GokuVoiceController.CueReceived);
				}
			}
			else
			{
				idle += delta;

				if (!frustrationDone &&
					idle >= FrustrationDelay &&
					(GokuVoice == null || !GokuVoice.IsPlaying))
				{
					frustrationDone = true;
					GokuVoice?.PlayCue(GokuVoiceController.CueFrustration);
				}
			}
		}
	}

	private async Task PlayAndWait(VoiceController voice, string cue)
	{
		if (voice == null)
			return;

		voice.PlayCue(cue);

		await WaitWhilePlaying(voice);
	}

	private async Task WaitWhilePlaying(VoiceController voice)
	{
		if (voice == null)
			return;

		var tree = GetTree();
		if (tree == null)
			return;

		while (voice.IsPlaying && IsInsideTree())
		{
			await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			
			// Verifica se ainda estamos na árvore após o await
			if (!IsInsideTree() || tree == null)
				break;
		}
	}

	private async Task Wait(float seconds)
	{
		if (seconds <= 0.0f)
			return;

		var tree = GetTree();
		if (tree == null)
			return;

		var timer = tree.CreateTimer(seconds);
		await ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
	}

	// --- Enquadramentos ----------------------------------------------

	private (Vector3 Position, Vector3 LookAt, float Fov) ShotOpening()
	{
		return (
			new Vector3(18.0f, 3.2f, 15.0f),
			new Vector3(12.0f, 2.8f, 7.0f),
			60.0f
		);
	}

	private (Vector3 Position, Vector3 LookAt, float Fov) ShotSpeech()
	{
		return (
			new Vector3(0.0f, 5.0f, 3.8f),
			new Vector3(0.0f, 5.6f, 0.0f),
			45.0f
		);
	}

	private (Vector3 Position, Vector3 LookAt, float Fov) ShotCharging()
	{
		return (
			new Vector3(0.0f, 5.0f, 5.4f),
			new Vector3(0.0f, 6.3f, 0.0f),
			36.0f
		);
	}

	private (Vector3 Position, Vector3 LookAt, float Fov) ShotOrb()
	{
		return (
			new Vector3(0.0f, 4.6f, 5.8f),
			new Vector3(0.0f, 7.6f, 0.0f),
			36.0f
		);
	}

	private (Vector3 Position, Vector3 LookAt, float Fov) ShotTwoShot()
	{
		return (
			new Vector3(-5.5f, 5.4f, 11.5f),
			new Vector3(1.5f, 3.8f, -0.4f),
			50.0f
		);
	}

	public bool IsSequenceRunning()
	{
		return _starting;
	}

	/// <summary>
	/// Retorna o tempo restante da fala que está tocando no momento (Goku ou Buu).
	/// Usado para sincronizar a duração das legendas.
	/// </summary>
	public float GetCurrentVoiceDuration()
	{
		if (GokuVoice != null && GokuVoice.IsPlaying)
			return GokuVoice.GetRemainingTime();

		if (BuuVoice != null && BuuVoice.IsPlaying)
			return BuuVoice.GetRemainingTime();

		return 0.0f;
	}
}
