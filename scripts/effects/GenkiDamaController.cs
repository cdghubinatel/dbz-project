using Godot;

public partial class GenkiDamaController : Node3D
{
	[Export]
	public float MinScale = 0.2f;

	[Export]
	public float MaxScale = 2.0f;

	[Export]
	public float FollowSpeed = 10.0f;

	[Export]
	public float PositionOffsetY = 0.5f;
	
	[Export]
	public float PositionOffsetZ = 0.5f;

	[ExportGroup("Charging")]
	[Export] public float RaiseGlowAmount = 0.7f;
	[Export] public float RaiseSmoothing = 6.0f;
	[Export] public float OrbRevealMargin = 0.25f;
	[Export] public float OrbRevealSpeed = 0.65f;

	[ExportGroup("Visual")]
	[Export] public MeshInstance3D CoreMesh;
	[Export] public MeshInstance3D GlowMesh;
	[Export] public MeshInstance3D AuraMesh;
	[Export] public GpuParticles3D Particles;
	[Export] public OmniLight3D Light;
	[Export] public DonationParticles DonationParticles;

	[Export] public float CoreEmitMin = 1.0f;
	[Export] public float CoreEmitMax = 6.0f;
	[Export] public float GlowScaleMin = 1.0f;
	[Export] public float GlowScaleMax = 1.8f;
	[Export] public float AuraScaleMin = 1.0f;
	[Export] public float AuraScaleMax = 1.6f;
	[Export] public float LightEnergyMin = 0.0f;
	[Export] public float LightEnergyMax = 3.0f;
	[Export] public float ParticlesRatioMin = 0.2f;
	[Export] public float ParticlesRatioMax = 1.0f;

	private Skeleton3D _gokuSkeleton;
	private GokuController _goku;

	private int _leftHandBone = -1;
	private int _rightHandBone = -1;
	private int _headBone = -1;

	private float _energy = 0.0f;
	private bool _followingHands = true;
	private bool _consumed = false;

	private float _restHandY = float.MaxValue;
	private float _raiseProgress = 0.0f;
	private float _orbReveal = 0.0f;

	private bool _hovering;
	private Vector3 _hoverBase;
	private float _hoverBaseScale = 1.0f;
	private float _hoverEndScale = 1.0f;
	private float _hoverGrowDuration = 1.0f;
	private float _hoverTime;

	private float _auraFade = 1.0f;
	private float _auraFadeSpeed;
	private bool _auraFading;

	// Shader materials
	private ShaderMaterial _coreShaderMat;
	private ShaderMaterial _glowShaderMat;
	private ShaderMaterial _auraShaderMat;
	private ShaderMaterial _particlesShaderMat;

	public void Setup(Skeleton3D skeleton)
	{
		_gokuSkeleton = skeleton;
		_goku = skeleton?.GetParent() as GokuController;

		if (_gokuSkeleton == null)
		{
			GD.PrintErr("GenkiDama: Skeleton3D recebido é nulo.");
			return;
		}

		_leftHandBone =
			_gokuSkeleton.FindBone("mixamorig_LeftHand");

		_rightHandBone =
			_gokuSkeleton.FindBone("mixamorig_RightHand");

		_headBone =
			_gokuSkeleton.FindBone("mixamorig_Head");

		if (TryGetHandMidpoint(out Vector3 handMidpoint))
		{
			_restHandY = handMidpoint.Y;
		}

		GD.Print(
			$"GenkiDama: mãos nos bones {_leftHandBone}/{_rightHandBone}, cabeça no bone {_headBone}."
		);

		if (_leftHandBone == -1)
		{
			GD.PrintErr(
				"GenkiDama: mixamorig_LeftHand não encontrado."
			);
		}

		if (_rightHandBone == -1)
		{
			GD.PrintErr(
				"GenkiDama: mixamorig_RightHand não encontrado."
			);
		}

		if (_headBone == -1)
		{
			GD.PrintErr(
				"GenkiDama: mixamorig_Head não encontrado."
			);
		}
	}

	public override void _Ready()
	{
		if (CoreMesh == null)
			CoreMesh = GetNodeOrNull<MeshInstance3D>("Core/MeshInstance3D");
		if (GlowMesh == null)
			GlowMesh = GetNodeOrNull<MeshInstance3D>("Glow/MeshInstance3D");
		if (AuraMesh == null)
			AuraMesh = GetNodeOrNull<MeshInstance3D>("Aura/MeshInstance3D");
		if (Particles == null)
			Particles = GetNodeOrNull<GpuParticles3D>("Particles/GPUParticles3D");
		if (Light == null)
			Light = GetNodeOrNull<OmniLight3D>("Light/OmniLight3D");

		// Criar DonationParticles se não estiver na cena
		if (DonationParticles == null)
		{
			DonationParticles = GetNodeOrNull<DonationParticles>("DonationParticles");
			if (DonationParticles == null)
			{
				DonationParticles = new DonationParticles
				{
					Name = "DonationParticles",
					GenkiDama = this,
				};
				AddChild(DonationParticles);
				GD.Print("GenkiDama: DonationParticles criado programaticamente.");
			}
			else
			{
				DonationParticles.GenkiDama = this;
			}
		}

		// Carregar shader unificado
		var shader = GD.Load<Shader>("res://assets/shaders/genki_dama_3d.gdshader");
		
		// Core material
		_coreShaderMat = new ShaderMaterial { Shader = shader };
		_coreShaderMat.SetShaderParameter("layer_type", 0); // Core
		if (CoreMesh != null)
			CoreMesh.MaterialOverride = _coreShaderMat;

		// Glow material
		_glowShaderMat = new ShaderMaterial { Shader = shader };
		_glowShaderMat.SetShaderParameter("layer_type", 1); // Glow
		if (GlowMesh != null)
			GlowMesh.MaterialOverride = _glowShaderMat;

		// Aura material
		_auraShaderMat = new ShaderMaterial { Shader = shader };
		_auraShaderMat.SetShaderParameter("layer_type", 2); // Aura
		if (AuraMesh != null)
			AuraMesh.MaterialOverride = _auraShaderMat;

		// Particles material
		_particlesShaderMat = new ShaderMaterial { Shader = shader };
		_particlesShaderMat.SetShaderParameter("layer_type", 3); // Particles
		if (Particles != null)
			Particles.ProcessMaterial = _particlesShaderMat;

		// Configurar cores
		UpdateShaderColors();

		// Estado inicial
		if (CoreMesh != null)
			CoreMesh.Visible = false;
		if (GlowMesh != null)
			GlowMesh.Visible = false;
		if (AuraMesh != null)
			AuraMesh.Visible = false;
		if (Particles != null)
		{
			Particles.Emitting = false;
			Particles.AmountRatio = 0.0f;
			Particles.Visible = false;
		}
		if (Light != null)
			Light.LightEnergy = 0.0f;

		Scale = Vector3.Zero;
		UpdateVisuals(0.0f);
	}

	private void UpdateShaderColors()
	{
		// Cores base do shader (podem ser expostas no inspector se necessário)
		var coreColor = new Color("f4fdff");
		var midColor = new Color("72e6ff");
		var edgeColor = new Color("147dff");
		var glowColor = new Color("54d9ff");
		var auraColor = new Color("ffb020");
		var particleColor = new Color("9beaff");

		foreach (var mat in new[] { _coreShaderMat, _glowShaderMat, _auraShaderMat, _particlesShaderMat })
		{
			if (mat != null)
			{
				mat.SetShaderParameter("core_color", coreColor);
				mat.SetShaderParameter("mid_color", midColor);
				mat.SetShaderParameter("edge_color", edgeColor);
				mat.SetShaderParameter("glow_color", glowColor);
				mat.SetShaderParameter("aura_color", auraColor);
				mat.SetShaderParameter("particle_color", particleColor);
				
				mat.SetShaderParameter("core_emit_min", CoreEmitMin);
				mat.SetShaderParameter("core_emit_max", CoreEmitMax);
				mat.SetShaderParameter("glow_scale_min", GlowScaleMin);
				mat.SetShaderParameter("glow_scale_max", GlowScaleMax);
				mat.SetShaderParameter("aura_scale_min", AuraScaleMin);
				mat.SetShaderParameter("aura_scale_max", AuraScaleMax);
			}
		}
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		UpdateAuraFade(dt);

		if (_consumed)
			return;

		if (_hovering)
		{
			UpdateHover(dt);
			return;
		}

		if (_gokuSkeleton == null)
			return;

		if (_leftHandBone == -1 || _rightHandBone == -1)
			return;

		UpdateRaiseState(dt);

		if (!_followingHands)
			return;

		UpdatePosition(delta);
		UpdateScale(delta);
		UpdateVisuals(dt);
	}

	private void UpdateHover(float delta)
	{
		_hoverTime += delta;

		GlobalPosition =
			_hoverBase +
			Vector3.Up * (Mathf.Sin(_hoverTime * 2.0f) * 0.10f);

		float growth = Mathf.Clamp(
			_hoverTime / Mathf.Max(_hoverGrowDuration, 0.01f),
			0.0f,
			1.0f
		);

		float baseScale = Mathf.Lerp(
			_hoverBaseScale,
			_hoverEndScale,
			growth
		);

		float pulse = 1.0f + Mathf.Sin(_hoverTime * 2.6f) * 0.035f;
		Scale = Vector3.One * (baseScale * pulse);
	}

	private void UpdateAuraFade(float delta)
	{
		if (!_auraFading)
			return;

		_auraFade = Mathf.MoveToward(
			_auraFade,
			0.0f,
			_auraFadeSpeed * delta
		);

		if (_auraFade <= 0.0f)
			_auraFading = false;
	}

	/// <summary>
	/// Faz o brilho/flame do Goku voltar ao normal depois do arremesso.
	/// </summary>
	public void FadeAuraOut(float duration)
	{
		_auraFading = true;
		_auraFadeSpeed = 1.0f / Mathf.Max(duration, 0.01f);
	}

	private void UpdateRaiseState(float delta)
	{
		if (_headBone == -1)
			return;

		Vector3 leftHand = GetBoneWorldPosition(_leftHandBone);
		Vector3 rightHand = GetBoneWorldPosition(_rightHandBone);
		Vector3 head = GetBoneWorldPosition(_headBone);

		float handMidY = (leftHand.Y + rightHand.Y) * 0.5f;

		if (handMidY < _restHandY)
		{
			_restHandY = handMidY;
		}

		float raiseRange = Mathf.Max(head.Y - _restHandY, 0.1f);
		float targetRaise =
			Mathf.Clamp(
				(handMidY - _restHandY) / raiseRange,
				0.0f,
				1.0f
			);

		_raiseProgress = Mathf.Lerp(
			_raiseProgress,
			targetRaise,
			1.0f - Mathf.Exp(-RaiseSmoothing * delta)
		);

		float revealThreshold = head.Y + OrbRevealMargin;

		// Pequena histerese para evitar piscar caso as mãos oscilem
		// exatamente na altura do limiar.
		if (_orbReveal > 0.5f)
		{
			revealThreshold -= OrbRevealMargin * 0.5f;
		}

		// O orbe só surge depois que a pose final é travada e as duas mãos
		// estão acima da cabeça. Antes disso, apenas o brilho/aura aparece.
		bool poseHeld = _goku == null || _goku.IsPoseHeld();

		bool handsAboveHead =
			poseHeld &&
			leftHand.Y > revealThreshold &&
			rightHand.Y > revealThreshold;

		float targetReveal = handsAboveHead ? 1.0f : 0.0f;

		_orbReveal = Mathf.MoveToward(
			_orbReveal,
			targetReveal,
			OrbRevealSpeed * delta
		);
	}

	private Vector3 GetBoneWorldPosition(int bone)
	{
		return _gokuSkeleton.ToGlobal(
			_gokuSkeleton.GetBoneGlobalPose(bone).Origin
		);
	}

	private bool TryGetHandMidpoint(out Vector3 midpoint)
	{
		midpoint = Vector3.Zero;

		if (_gokuSkeleton == null ||
			_leftHandBone == -1 ||
			_rightHandBone == -1)
		{
			return false;
		}

		Vector3 left = GetBoneWorldPosition(_leftHandBone);
		Vector3 right = GetBoneWorldPosition(_rightHandBone);

		midpoint = (left + right) * 0.5f;

		return true;
	}

	private void UpdatePosition(double delta)
	{
		Transform3D leftPose =
			_gokuSkeleton.GetBoneGlobalPose(_leftHandBone);

		Transform3D rightPose =
			_gokuSkeleton.GetBoneGlobalPose(_rightHandBone);

		Vector3 leftPosition =
			_gokuSkeleton.ToGlobal(leftPose.Origin);

		Vector3 rightPosition =
			_gokuSkeleton.ToGlobal(rightPose.Origin);

		Vector3 targetPosition =
			(leftPosition + rightPosition) / 2.0f;

		targetPosition.Y += PositionOffsetY;
		targetPosition.Z += PositionOffsetZ;

		float weight = Mathf.Clamp(
			(float)(FollowSpeed * delta),
			0.0f,
			1.0f
		);

		GlobalPosition = GlobalPosition.Lerp(
			targetPosition,
			weight
		);
	}

	private void UpdateScale(double delta)
	{
		float targetScale =
			Mathf.Lerp(
				MinScale,
				MaxScale,
				_energy
			) * _orbReveal;

		float weight = Mathf.Clamp(
			(float)(FollowSpeed * delta),
			0.0f,
			1.0f
		);

		float newScale =
			Mathf.Lerp(
				Scale.X,
				targetScale,
				weight
			);

		Scale = Vector3.One * newScale;
	}

	private void UpdateVisuals(float delta)
	{
		float e = _energy;
		float visual = GetVisualEnergy();
		bool orbVisible = _orbReveal > 0.001f;

		// Atualizar parâmetros do shader (rodam na GPU)
		float time = (float)Time.GetTicksMsec() / 1000.0f;
		
		foreach (var mat in new[] { _coreShaderMat, _glowShaderMat, _auraShaderMat, _particlesShaderMat })
		{
			if (mat != null)
			{
				mat.SetShaderParameter("energy", e);
				mat.SetShaderParameter("orb_reveal", _orbReveal);
				mat.SetShaderParameter("raise_glow", _raiseProgress);
				mat.SetShaderParameter("aura_fade", _auraFade);
				mat.SetShaderParameter("time", time);
			}
		}

		// Visibilidade
		if (CoreMesh != null)
			CoreMesh.Visible = orbVisible;
		if (GlowMesh != null)
			GlowMesh.Visible = orbVisible;
		if (AuraMesh != null)
			AuraMesh.Visible = orbVisible;

		// Partículas
		if (Particles != null)
		{
			bool shouldEmit = orbVisible && e > 0.01f;
			Particles.Visible = orbVisible;
			if (Particles.Emitting != shouldEmit)
				Particles.Emitting = shouldEmit;

			float ratio = Mathf.Lerp(ParticlesRatioMin, ParticlesRatioMax, e);
			Particles.AmountRatio = ratio;
		}

		// Luz puntual
		if (Light != null)
		{
			float targetLight = Mathf.Lerp(LightEnergyMin, LightEnergyMax, visual);
			Light.LightEnergy = delta > 0.0f ? Mathf.Lerp(Light.LightEnergy, targetLight, 1.0f - Mathf.Exp(-8.0f * delta)) : targetLight;
		}
	}

	public float GetVisualEnergy()
	{
		float raiseGlow = _raiseProgress * RaiseGlowAmount;

		// Durante a revelação do orbe, o brilho do Goku cresce junto
		// até atingir o máximo quando o orbe completa seu tamanho.
		float revealGlow = Mathf.Lerp(raiseGlow, 1.0f, _orbReveal);

		return Mathf.Max(_energy, revealGlow) * _auraFade;
	}

	public float GetRaiseProgress()
	{
		return _raiseProgress;
	}

	public float GetOrbReveal()
	{
		return _orbReveal;
	}

	public void SetEnergy(float energy)
	{
		_energy = Mathf.Clamp(
			energy,
			0.0f,
			1.0f
		);

		UpdateVisuals(0.0f);
	}

	public float GetEnergy()
	{
		return _energy;
	}

	public void StartFollowingHands()
	{
		_followingHands = true;
	}

	public void StopFollowingHands()
	{
		_followingHands = false;
	}

	/// <summary>
	/// Leva o orbe até um ponto em trajetória curva, crescendo durante
	/// o percurso. Retorna o Tween para quem quiser aguardar.
	/// </summary>
	public Tween FlyTo(
		Vector3 target,
		float duration,
		float arcHeight,
		float targetScale,
		bool easeIn = false)
	{
		StopFollowingHands();
		_hovering = false;

		Vector3 start = GlobalPosition;
		Vector3 control = (start + target) * 0.5f + Vector3.Up * arcHeight;

		var tween = CreateTween();
		tween.SetParallel(true);

		tween.TweenMethod(
			Callable.From<float>(t =>
			{
				float u = 1.0f - t;
				GlobalPosition =
					start * (u * u) +
					control * (2.0f * u * t) +
					target * (t * t);
			}),
			0.0f,
			1.0f,
			duration
		).SetTrans(
			easeIn ? Tween.TransitionType.Quad : Tween.TransitionType.Sine
		).SetEase(
			easeIn ? Tween.EaseType.In : Tween.EaseType.InOut
		);

		if (targetScale > 0.0f)
		{
			tween.TweenProperty(
				this,
				"scale",
				Vector3.One * targetScale,
				duration
			).SetTrans(Tween.TransitionType.Sine)
				.SetEase(Tween.EaseType.InOut);
		}

		return tween;
	}

	/// <summary>
	/// Mantém o orbe pairando perto do alvo, pulsando e crescendo
	/// gradualmente até o impacto.
	/// </summary>
	public void Hover(
		Vector3 position,
		float startScale,
		float endScale,
		float growDuration)
	{
		StopFollowingHands();

		_hoverBase = position;
		_hoverBaseScale = startScale;
		_hoverEndScale = endScale;
		_hoverGrowDuration = Mathf.Max(growDuration, 0.01f);
		_hoverTime = 0.0f;
		_hovering = true;

		GlobalPosition = position;
		Scale = Vector3.One * startScale;
	}

	public void StopHover()
	{
		_hovering = false;
	}

	/// <summary>Apaga o orbe depois do impacto.</summary>
	public void Consume()
	{
		_consumed = true;
		_hovering = false;
		_orbReveal = 0.0f;
		Scale = Vector3.Zero;

		UpdateVisuals(0.0f);

		if (Light != null)
			Light.LightEnergy = 0.0f;
	}

	public bool IsConsumed()
	{
		return _consumed;
	}
}
