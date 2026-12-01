using Godot;

/// <summary>
/// Modelo de energia da Genki Dama. A contagem de pessoas vem de uma
/// <see cref="RaisedPersonSource"/>; este nó só acumula e aplica a energia.
/// A coleta é habilitada pelo diretor apenas durante o carregamento.
/// </summary>
public partial class EnergyManager : Node
{
	/// <summary>Emitido quando o gate de participação é relaxado devido à dificuldade adaptativa.</summary>
	[Signal]
	public delegate void GateRelaxedEventHandler(int newMinPeople);

	/// <summary>Emitido quando o gate volta ao nível normal após a dificuldade adaptativa.</summary>
	[Signal]
	public delegate void GateRestoredEventHandler(int restoredMinPeople);

	[Export] public GenkiDamaController GenkiDama;
	[Export] public RaisedPersonSource Source;
	[Export] public DonationParticles DonationParticles;
	[Export] public float RatePerPerson = 0.08f;
	[Export] public float LerpSpeed = 4.0f;
	[Export] public float DecayRate = 0.05f;
	[Export] public bool DecayWhenEmpty = false;
	[Export] public float ReadyThreshold = 0.995f;

	/// <summary>
	/// Controlado pelo diretor da batalha. Fora do carregamento, a energia
	/// não sobe, mesmo que existam pessoas com as mãos levantadas.
	/// </summary>
	[Export] public bool CollectEnabled = false;

	[ExportGroup("Gate de participação")]
	[Export] public bool ParticipationGateEnabled = true;
	[Export] public int MinPeople = 4;
	[Export] public float MinParticipation = 0.70f;
	[Export] public float LockedCap = 0.85f;
	[Export] public int MaxEffectivePeople = 8;

	[ExportGroup("Dificuldade adaptativa")]
	[Export] public bool AdaptiveDifficultyEnabled = true;
	[Export] public float AdaptiveThresholdSeconds = 15.0f; // tempo sem gate antes de relaxar
	[Export] public int AdaptiveMinPeople = 2; // mínimo absoluto de MinPeople
	[Export] public float AdaptiveReductionRate = 1.0f; // quantas pessoas reduzir por segundo

	private float _targetEnergy = 0.0f;
	private float _currentEnergy = 0.0f;
	private FlameAura _flameAura;
	private GpuParticles3D _auraParticles;
	private Callable _sourceResetCallable;
	private Callable _countChangedCallable;
	private RaisedPersonSource _keyboardSource;

	// Dificuldade adaptativa
	private int _originalMinPeople;
	private float _lowParticipationTimer = 0.0f;
	private bool _gateRelaxed = false;

	public bool GateUnlocked { get; private set; }

	public InputMode ActiveInputMode { get; private set; } = InputMode.Camera;

	private int CameraRaised => Mathf.Max(0, Source?.RaisedCount ?? 0);

	private int KeyboardRaised =>
		ActiveInputMode == InputMode.CameraKeyboard && _keyboardSource != null
			? Mathf.Max(0, _keyboardSource.RaisedCount)
			: 0;

	public int RaisedCount => CameraRaised + KeyboardRaised;

	public int DetectedCount
	{
		get
		{
			int detected = Mathf.Max(0, Source?.DetectedCount ?? 0) + KeyboardRaised;
			return Mathf.Max(RaisedCount, detected);
		}
	}

	public float Participation => EnergyGate.Participation(RaisedCount, DetectedCount);

	public int RequiredRaised =>
		EnergyGate.RequiredRaised(DetectedCount, MinParticipation);

	public int MissingPeople =>
		EnergyGate.MissingPeople(DetectedCount, MinPeople);

	public int MissingRaised =>
		EnergyGate.MissingRaised(RaisedCount, RequiredRaised);

	public bool HeadcountOk => EnergyGate.HeadcountOk(DetectedCount, MinPeople);

	public bool ParticipationOk =>
		EnergyGate.ParticipationOk(RaisedCount, DetectedCount, MinParticipation);

	public RaisedPersonSourceStatus SourceStatus
	{
		get
		{
			RaisedPersonSourceStatus cameraStatus =
				Source?.Status ?? RaisedPersonSourceStatus.Offline;

			if (ActiveInputMode == InputMode.CameraKeyboard)
			{
				if (cameraStatus == RaisedPersonSourceStatus.Ok)
					return RaisedPersonSourceStatus.Ok;

				return KeyboardRaised > 0
					? RaisedPersonSourceStatus.Ok
					: cameraStatus;
			}

			return cameraStatus;
		}
	}

	public bool SourceUsable
	{
		get
		{
			if (ActiveInputMode == InputMode.Keyboard)
				return Source != null;

			if (ActiveInputMode == InputMode.CameraKeyboard && KeyboardRaised > 0)
				return true;

			return Source != null && Source.IsUsable;
		}
	}

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();

		ActiveInputMode = GameSettings.SelectedInputMode;
		ResolveSource();
		ResolveKeyboardSource();
		GameSettings.ApplyTo(this);
		GateUnlocked = !ParticipationGateEnabled;

		// Salvar MinPeople original para restauração posterior
		_originalMinPeople = MinPeople;

		if (GenkiDama == null)
		{
			GenkiDama = GetNodeOrNull<GenkiDamaController>("../GenkiDama");
			if (GenkiDama == null)
			{
				GenkiDama = GetTree().Root.FindChild("GenkiDama", true, false) as GenkiDamaController;
			}
		}

		_flameAura = GetNodeOrNull<FlameAura>("../Goku/Aura/FlameAura");
		if (_flameAura == null)
		{
			_flameAura = GetTree().Root.FindChild("FlameAura", true, false) as FlameAura;
		}

		_auraParticles =
			GetNodeOrNull<GpuParticles3D>("../Goku/Aura/GPUParticles3D");
		if (_auraParticles == null)
		{
			_auraParticles =
				GetTree().Root.FindChild("GPUParticles3D", true, false)
					as GpuParticles3D;
		}

		if (_auraParticles != null)
			_auraParticles.Emitting = false;

		if (GenkiDama != null)
		{
			_currentEnergy = 0.0f;
			_targetEnergy = 0.0f;
			GenkiDama.SetEnergy(0.0f);
		}
	}

	public override void _ExitTree()
	{
		DisconnectSource(Source);
		if (_keyboardSource != Source)
			DisconnectSource(_keyboardSource);
	}

	public override void _Process(double delta)
	{
		UpdateAdaptiveDifficulty(delta);
		UpdateGate();

		int count = EnergyGate.EffectivePeople(RaisedCount, MaxEffectivePeople);
		float cap = EnergyGate.Cap(GateUnlocked, LockedCap);

		if (CollectEnabled && SourceUsable && count > 0)
		{
			_targetEnergy = EnergyGate.Accumulate(
				_targetEnergy,
				count,
				RatePerPerson,
				(float)delta,
				cap
			);
		}
		else if (DecayWhenEmpty && _targetEnergy > 0.0f)
		{
			_targetEnergy = Mathf.MoveToward(_targetEnergy, 0.0f, DecayRate * (float)delta);
		}

		// Se o gate ainda está bloqueado, o alvo nunca passa do teto.
		_targetEnergy = Mathf.Min(_targetEnergy, cap);

		float t = 1.0f - Mathf.Exp(-LerpSpeed * (float)delta);
		_currentEnergy = Mathf.Lerp(_currentEnergy, _targetEnergy, t);

		if (Mathf.Abs(_currentEnergy - _targetEnergy) < 0.0005f)
			_currentEnergy = _targetEnergy;

		if (GenkiDama != null)
		{
			GenkiDama.SetEnergy(_currentEnergy);
		}

		if (_flameAura != null)
		{
			float visualEnergy =
				GenkiDama != null
					? GenkiDama.GetVisualEnergy()
					: _currentEnergy;

			_flameAura.UseExternalEnergy = true;
			_flameAura.SetExternalEnergy(visualEnergy);

			if (_auraParticles != null)
				_auraParticles.Emitting = visualEnergy > 0.02f;
		}
	}

	private void UpdateGate()
	{
		if (!ParticipationGateEnabled)
		{
			GateUnlocked = true;
			return;
		}

		if (GateUnlocked || !CollectEnabled)
			return;

		if (!SourceUsable)
			return;

		if (EnergyGate.IsUnlocked(DetectedCount, RaisedCount, MinPeople, MinParticipation))
		{
			GateUnlocked = true;
			GD.Print(
				$"EnergyManager: gate liberado ({RaisedCount}/{DetectedCount}, " +
				$"{Participation * 100.0f:0}% com as mãos)."
			);
		}
	}

	private void UpdateAdaptiveDifficulty(double delta)
	{
		if (!AdaptiveDifficultyEnabled || !ParticipationGateEnabled || GateUnlocked)
		{
			// Se o gate está liberado ou adaptativo desligado, garantir restauração
			if (_gateRelaxed && MinPeople < _originalMinPeople)
			{
				RestoreMinPeople();
			}
			_lowParticipationTimer = 0.0f;
			return;
		}

		if (!SourceUsable)
		{
			_lowParticipationTimer = 0.0f;
			return;
		}

		bool headcountOk = DetectedCount >= MinPeople;

		if (!headcountOk)
		{
			_lowParticipationTimer += (float)delta;

			if (!_gateRelaxed &&
				AdaptiveGate.ShouldRelax(
					AdaptiveDifficultyEnabled,
					GateUnlocked,
					SourceUsable,
					headcountOk,
					_lowParticipationTimer,
					AdaptiveThresholdSeconds))
			{
				RelaxMinPeople();
			}
			else if (_gateRelaxed)
			{
			 // Já relaxado, continuar reduzindo lentamente se ainda não atingiu o mínimo
				int newMin = AdaptiveGate.ReducedMinPeople(
					MinPeople,
					AdaptiveMinPeople,
					AdaptiveReductionRate,
					(float)delta
				);
				if (newMin < MinPeople)
				{
					MinPeople = newMin;
					GD.Print($"EnergyManager: gate relaxado progressivamente, MinPeople={MinPeople}.");
				}
			}
		}
		else
		{
			// Participação adequada, restaurar gradualmente ou imediatamente
			_lowParticipationTimer = 0.0f;
			if (_gateRelaxed)
			{
				RestoreMinPeople();
			}
		}
	}

	private void RelaxMinPeople()
	{
		if (_gateRelaxed)
			return;

		int newMin = AdaptiveGate.RelaxedMinPeople(_originalMinPeople, AdaptiveMinPeople);
		if (newMin < MinPeople)
			MinPeople = newMin;

		_gateRelaxed = true;
		GD.Print(
			$"EnergyManager: gate relaxado (adaptativo). MinPeople reduzido para {MinPeople}."
		);
		EmitSignal(SignalName.GateRelaxed, MinPeople);
	}

	private void RestoreMinPeople()
	{
		if (!_gateRelaxed)
			return;

		MinPeople = _originalMinPeople;
		_gateRelaxed = false;
		GD.Print(
			$"EnergyManager: gate restaurado. MinPeople={_originalMinPeople}."
		);
		EmitSignal(SignalName.GateRestored, _originalMinPeople);
	}

	private void ResolveSource()
	{
		if (Source != null)
		{
			SubscribeToSource();
			return;
		}

		Source = GetNodeOrNull<RaisedPersonSource>("../ReplayInput");

		if (Source == null)
			Source = GetNodeOrNull<RaisedPersonSource>("../PoseInput");

		if (Source == null)
			Source = GetNodeOrNull<RaisedPersonSource>("../EnergyMockInput");

		if (Source == null && GetParent() != null)
		{
			foreach (Node child in GetParent().GetChildren())
			{
				if (child is RaisedPersonSource candidate)
				{
					Source = candidate;
					break;
				}
			}
		}

		if (Source == null)
		{
			GD.PrintErr("EnergyManager: nenhuma RaisedPersonSource encontrada.");
			return;
		}

		SubscribeToSource();
	}

	/// <summary>
	/// Troca a fonte de contagem em tempo de execução. Usado pelo diretor
	/// quando o modo de rede cria a fonte remota depois que este nó já
	/// resolveu a fonte padrão da cena.
	/// </summary>
	public void SetSource(RaisedPersonSource source)
	{
		if (source == Source)
			return;

		DisconnectSource(Source);
		Source = source;

		if (Source != null)
			SubscribeToSource();
	}

	private void SubscribeToSource()
	{
		SubscribeToSource(Source);
	}

	private void SubscribeToSource(RaisedPersonSource source)
	{
		if (source == null)
			return;

		if (_sourceResetCallable.Equals(default(Callable)))
			_sourceResetCallable = Callable.From(OnSourceResetRequested);

		if (source.IsConnected(RaisedPersonSource.SignalName.ResetRequested, _sourceResetCallable))
			source.Disconnect(RaisedPersonSource.SignalName.ResetRequested, _sourceResetCallable);

		source.Connect(RaisedPersonSource.SignalName.ResetRequested, _sourceResetCallable);

		// Conectar contagem de mãos às partículas de doação
		if (_countChangedCallable.Equals(default(Callable)))
			_countChangedCallable = Callable.From<int>(OnRaisedCountChanged);

		if (DonationParticles != null &&
			source.IsConnected(RaisedPersonSource.SignalName.CountChanged, _countChangedCallable))
			source.Disconnect(RaisedPersonSource.SignalName.CountChanged, _countChangedCallable);

		if (DonationParticles != null)
			source.Connect(RaisedPersonSource.SignalName.CountChanged, _countChangedCallable);
	}

	private void DisconnectSource(RaisedPersonSource source)
	{
		if (source == null || !GodotObject.IsInstanceValid(source))
			return;

		if (source.IsConnected(RaisedPersonSource.SignalName.ResetRequested, _sourceResetCallable))
			source.Disconnect(RaisedPersonSource.SignalName.ResetRequested, _sourceResetCallable);

		if (DonationParticles != null &&
			source.IsConnected(RaisedPersonSource.SignalName.CountChanged, _countChangedCallable))
			source.Disconnect(RaisedPersonSource.SignalName.CountChanged, _countChangedCallable);
	}

	private void OnRaisedCountChanged(int raisedCount)
	{
		DonationParticles?.OnRaisedCountChanged(raisedCount);
	}

	private void ResolveKeyboardSource()
	{
		_keyboardSource = GetNodeOrNull<RaisedPersonSource>("../EnergyMockInput");

		if (_keyboardSource == null || _keyboardSource == Source)
			return;

		if (ActiveInputMode == InputMode.CameraKeyboard)
		{
			SubscribeToSource(_keyboardSource);
			return;
		}

		if (ActiveInputMode == InputMode.Camera)
			_keyboardSource.ProcessMode = ProcessModeEnum.Disabled;
	}

	private void OnSourceResetRequested()
	{
		Reset();
	}

	public bool IsReady()
	{
		return GateUnlocked && _currentEnergy >= ReadyThreshold;
	}

	public float GetReadyThreshold()
	{
		return ReadyThreshold;
	}

	public void Reset()
	{
		_targetEnergy = 0.0f;
		_currentEnergy = 0.0f;
		GateUnlocked = !ParticipationGateEnabled;

		if (GenkiDama != null)
			GenkiDama.SetEnergy(0.0f);

		GD.Print("EnergyManager: energia resetada.");
	}

	public float GetCurrentEnergy()
	{
		return _currentEnergy;
	}

	public float GetTargetEnergy()
	{
		return _targetEnergy;
	}

	/// <summary>
	/// Define a energia diretamente (usado por eventos aleatórios),
	/// ignorando a lógica de acúmulo normal.
	/// </summary>
	public void SetEnergyDirect(float energy)
	{
		energy = Mathf.Clamp(energy, 0.0f, 1.0f);
		_currentEnergy = energy;
		_targetEnergy = energy;

		if (GenkiDama != null)
			GenkiDama.SetEnergy(_currentEnergy);

		GD.Print($"EnergyManager: energia definida diretamente para {_currentEnergy:P0}.");
	}
}
