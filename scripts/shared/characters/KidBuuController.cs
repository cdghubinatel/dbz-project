using Godot;

public partial class KidBuuController : Node3D
{
	[Export]
	public string AnimationName = "mixamo_com";

	[Export]
	public float AnimationSpeed = 0.9f;

	[Export]
	public bool LoopAnimation = true;

	[ExportGroup("Destruction")]
	[Export]
	public float DestructionDuration = 0.8f;

	[Export]
	public float DestructionSpinTurns = 0.75f;

	[ExportGroup("Speech")]
	[Export]
	public float NodDegrees = 2.6f;

	[Export]
	public float TalkTiltDegrees = 1.6f;

	[ExportGroup("Reactions")]
	[Export]
	public float NoticeDuration = 2.2f;

	[Export]
	public float NoticeLeanDegrees = 5.0f;

	[Export]
	public float NoticeArmDegrees = 55.0f;

	[Export]
	public float NoticeInwardDegrees = 30.0f;

	[Export]
	public float NoticeElbowDegrees = 70.0f;

	[Export]
	public float OrbWatchPitchDegrees = 9.0f;

	[Export]
	public float OrbWatchLeanDegrees = 4.0f;

	[Export]
	public float OrbGuardArmDegrees = 45.0f;

	[Export]
	public float OrbGuardInwardDegrees = 50.0f;

	[Export]
	public float OrbGuardElbowDegrees = 125.0f;

	[ExportGroup("Glow")]
	[Export]
	public Color GlowColor = new Color(0.55f, 0.88f, 1.0f);

	[Export]
	public float ChestHeight = 3.25f;

	[Export]
	public float ChestGlowForwardOffset = 0.6f;

	[Export]
	public float GlowStartEnergy = 1.0f;

	[Export]
	public float GlowMaxEnergy = 2.5f;

	[Export]
	public float GlowPulseEnergy = 0.3f;

	[Export]
	public float GlowLightRange = 1.6f;

	[Export]
	public float ExplosionGlowEnergy = 10.0f;

	[Export]
	public float ExplosionFlashScale = 4.0f;

	[Export]
	public float ExplosionGlowDuration = 0.55f;

	private AnimationPlayer _player;
	private Skeleton3D _skeleton;

	private OmniLight3D _chestGlowLight;
	private MeshInstance3D _burstFlash;
	private StandardMaterial3D _burstFlashMat;

	private bool _glowing;
	private float _glowTime;
	private float _glowRampDuration = 1.0f;
	private bool _burstingGlow;
	private float _burstGlowTime;

	private Vector3 _walkTarget;
	private float _walkSpeed;
	private bool _walking;

	private Vector3 _jumpStart;
	private Vector3 _jumpEnd;
	private float _jumpDuration;
	private float _jumpHeight;
	private float _jumpTime;
	private float _jumpStartYaw;
	private float _jumpEndYaw;
	private bool _jumping;

	private bool _duelPoseActive;
	private bool _duelPoseWasActive;
	private float _duelCharge;
	private bool _duelFiring;
	private int _spine2Bone = -1;
	private int _neckBone = -1;
	private int _headBone = -1;
	private int _leftArmBone = -1;
	private int _rightArmBone = -1;
	private int _leftForeArmBone = -1;
	private int _rightForeArmBone = -1;

	private bool _talking;
	private float _talkTime;

	private bool _noticing;
	private float _noticeTime;

	private bool _watchingOrb;
	private float _watchAmount;

	private bool _destroyed;

	public bool IsWalking => _walking;
	public bool IsJumping => _jumping;

	public override void _Ready()
	{
		Node3D model = GetNodeOrNull<Node3D>("Model");

		if (model == null)
		{
			GD.PrintErr("KidBuuController: modelo não encontrado.");
			return;
		}

		// Roda depois do AnimationPlayer para os gestos de fala/reação
		// serem aplicados por cima do loop de animação.
		ProcessPriority = 100;

		CreateChestGlow();

		foreach (MeshInstance3D meshInstance in
			model.FindChildren("*", "MeshInstance3D", true, false))
		{
			Mesh mesh = meshInstance.Mesh;

			if (mesh == null)
				continue;

			for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
			{
				if (meshInstance.GetActiveMaterial(surface) is not StandardMaterial3D source)
					continue;

				var material = source.Duplicate() as StandardMaterial3D;

				if (material == null)
					continue;

				// O FBX guarda as cores nas vértices; o albedo cinza
				// do importador escurecia o personagem.
				material.AlbedoColor = Colors.White;
				material.Roughness = 0.65f;
				meshInstance.SetSurfaceOverrideMaterial(surface, material);
			}
		}

		_skeleton = model.FindChild("Skeleton3D", true, false) as Skeleton3D;

		if (_skeleton != null)
		{
			_spine2Bone = _skeleton.FindBone("mixamorig_Spine2");
			_neckBone = _skeleton.FindBone("mixamorig_Neck");
			_headBone = _skeleton.FindBone("mixamorig_Head");
			_leftArmBone = _skeleton.FindBone("mixamorig_LeftArm");
			_rightArmBone = _skeleton.FindBone("mixamorig_RightArm");
			_leftForeArmBone = _skeleton.FindBone("mixamorig_LeftForeArm");
			_rightForeArmBone = _skeleton.FindBone("mixamorig_RightForeArm");
		}

		_player = model.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");

		if (_player == null)
		{
			GD.PrintErr("KidBuuController: AnimationPlayer não encontrado.");
			return;
		}

		if (!_player.HasAnimation(AnimationName))
		{
			GD.PrintErr(
				$"KidBuuController: animação '{AnimationName}' não encontrada."
			);
			return;
		}

		Animation animation = _player.GetAnimation(AnimationName);
		animation.LoopMode = LoopAnimation
			? Animation.LoopModeEnum.Linear
			: Animation.LoopModeEnum.None;

		_player.SpeedScale = AnimationSpeed;
		_player.Play(AnimationName);

		GD.Print($"KidBuu: animação '{AnimationName}' iniciada.");
	}

	public override void _Process(double delta)
	{
		UpdateGlow((float)delta);

		if (_destroyed)
			return;

		UpdateOverlays((float)delta);

		if (_duelPoseActive)
			ApplyDuelPose();
		else if (_duelPoseWasActive)
		{
			_duelPoseWasActive = false;
			_duelCharge = 0.0f;
			_duelFiring = false;
			ApplyDuelPose();
		}

		_duelPoseWasActive = _duelPoseActive;

		if (_jumping)
		{
			UpdateJump((float)delta);
			return;
		}

		if (!_walking)
			return;

		Vector3 current = GlobalPosition;
		Vector3 toTarget = _walkTarget - current;
		toTarget.Y = 0.0f;

		float distance = toTarget.Length();
		float step = _walkSpeed * (float)delta;

		if (distance <= step || distance < 0.01f)
		{
			current.X = _walkTarget.X;
			current.Z = _walkTarget.Z;
			GlobalPosition = current;
			_walking = false;
			return;
		}

		Vector3 direction = toTarget / distance;

		GlobalPosition = current + direction * step;

		FaceDirection(direction);
	}

	// --- Fala e reações --------------------------------------------

	public void StartTalking()
	{
		_talking = true;
		_talkTime = 0.0f;
	}

	public void StopTalking()
	{
		_talking = false;
	}

	public void ReactToGenkiDama()
	{
		_noticing = true;
		_noticeTime = 0.0f;
	}

	public void SetOrbWatch(bool watching)
	{
		_watchingOrb = watching;
	}

	/// <summary>
	/// Começa o brilho no peito do Buu, subindo até o máximo ao longo de
	/// <paramref name="rampDuration"/> segundos.
	/// </summary>
	public void BeginGlow(float rampDuration)
	{
		_glowing = true;
		_glowTime = 0.0f;
		_glowRampDuration = Mathf.Max(rampDuration, 0.1f);
		_burstingGlow = false;
		_burstGlowTime = 0.0f;

		if (_chestGlowLight != null)
			_chestGlowLight.Visible = true;

		if (_burstFlash != null)
			_burstFlash.Visible = false;
	}

	private void CreateChestGlow()
	{
		// A energia absorvida é representada só por uma luz pontual no
		// peito; nada de orbe externo durante o carregamento.
		_chestGlowLight = new OmniLight3D
		{
			LightColor = GlowColor,
			LightEnergy = 0.0f,
			OmniRange = GlowLightRange,
			Visible = false,
			TopLevel = true,
			ShadowEnabled = false,
		};

		AddChild(_chestGlowLight);

		// Flash do "big bang": só aparece no instante da explosão.
		var sphere = new SphereMesh
		{
			Radius = 1.0f,
			Height = 2.0f,
			RadialSegments = 24,
			Rings = 12,
		};

		_burstFlashMat = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			BlendMode = BaseMaterial3D.BlendModeEnum.Add,
			AlbedoColor = new Color(
				GlowColor.R,
				GlowColor.G,
				GlowColor.B,
				0.0f
			),
			EmissionEnabled = true,
			Emission = GlowColor,
			EmissionEnergyMultiplier = 4.0f,
			NoDepthTest = true,
		};

		sphere.Material = _burstFlashMat;

		_burstFlash = new MeshInstance3D
		{
			Mesh = sphere,
			Visible = false,
			TopLevel = true,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};

		AddChild(_burstFlash);
	}

	/// <summary>Ponto de energia no peito, usado também como origem da explosão.</summary>
	/// <summary>
	/// Pose procedural do duelo: braços recolhidos enquanto carrega e
	/// estendidos no disparo. Não depende de clipe novo.
	/// </summary>
	public void SetDuelPose(float charge, bool firing)
	{
		_duelCharge = Mathf.Clamp(charge, 0.0f, 1.0f);
		_duelFiring = firing;
		_duelPoseActive = firing || _duelCharge > 0.01f;
	}

	private void ApplyDuelPose()
	{
		if (_skeleton == null)
			return;

		float t = _duelCharge;

		if (_duelFiring)
		{
			float arm = -Mathf.DegToRad(82.0f);
			ComposeBone(_leftArmBone, arm, 0.0f);
			ComposeBone(_rightArmBone, arm, 0.0f);
			ComposeBone(_leftForeArmBone, 0.0f, 0.0f);
			ComposeBone(_rightForeArmBone, 0.0f, 0.0f);
			return;
		}

		if (t <= 0.01f)
		{
			ComposeBone(_leftArmBone, 0.0f, 0.0f);
			ComposeBone(_rightArmBone, 0.0f, 0.0f);
			ComposeBone(_leftForeArmBone, 0.0f, 0.0f);
			ComposeBone(_rightForeArmBone, 0.0f, 0.0f);
			return;
		}

		float chargeArm = -Mathf.DegToRad(18.0f + 34.0f * t);
		float inward = Mathf.DegToRad(22.0f * (1.0f - t));
		float elbow = -Mathf.DegToRad(72.0f * t);

		ComposeBone(_leftArmBone, chargeArm, inward);
		ComposeBone(_rightArmBone, chargeArm, -inward);
		ComposeBone(_leftForeArmBone, elbow, 0.0f);
		ComposeBone(_rightForeArmBone, elbow, 0.0f);
	}

	/// <summary>Desliga o brilho do peito (usado no duelo, sem explosão).</summary>
	public void SetChestGlowVisible(bool visible)
	{
		_glowing = visible && _glowing;

		if (_chestGlowLight != null)
			_chestGlowLight.Visible = visible;

		if (_burstFlash != null)
			_burstFlash.Visible = false;
	}

	public Vector3 GetChestGlowPosition()
	{
		Vector3 forward = GlobalBasis.Z;
		forward.Y = 0.0f;

		if (forward.LengthSquared() < 0.0001f)
			forward = Vector3.Back;
		else
			forward = forward.Normalized();

		return GlobalPosition +
			Vector3.Up * ChestHeight +
			forward * ChestGlowForwardOffset;
	}

	private void UpdateGlow(float delta)
	{
		if (!_glowing)
			return;

		_glowTime += delta;

		float ramp = Mathf.Clamp(
			_glowTime / _glowRampDuration,
			0.0f,
			1.0f
		);

		ramp = ramp * ramp * (3.0f - 2.0f * ramp);

		float pulse =
			Mathf.Sin(_glowTime * 6.0f) * GlowPulseEnergy * ramp;

		float energy =
			Mathf.Lerp(GlowStartEnergy, GlowMaxEnergy, ramp) + pulse;

		float flash = 0.0f;

		if (_burstingGlow)
		{
			_burstGlowTime += delta;

			float t = Mathf.Clamp(
				_burstGlowTime / Mathf.Max(ExplosionGlowDuration, 0.01f),
				0.0f,
				1.0f
			);

			// Sobe rápido até o pico e some enquanto o Buu é destruído.
			flash = t < 0.2f
				? Mathf.Sin((t / 0.2f) * Mathf.Pi * 0.5f)
				: Mathf.Pow(1.0f - (t - 0.2f) / 0.8f, 2.0f);

			energy += ExplosionGlowEnergy * flash;
		}

		ApplyGlow(Mathf.Max(energy, 0.0f), flash);
	}

	private void ApplyGlow(float energy, float flash)
	{
		Vector3 position = GetChestGlowPosition();

		if (_chestGlowLight != null)
		{
			_chestGlowLight.GlobalPosition = position;
			_chestGlowLight.LightEnergy = energy;
			_chestGlowLight.Visible = true;
		}

		if (_burstFlash != null)
		{
			bool visible = flash > 0.001f;
			_burstFlash.Visible = visible;

			if (visible)
			{
				// O flash nasce de um ponto e se expande rapidamente.
				float grow = Mathf.Clamp(
					_burstGlowTime / 0.18f,
					0.0f,
					1.0f
				);

				float scale = Mathf.Lerp(
					0.05f,
					ExplosionFlashScale,
					Mathf.Sin(grow * Mathf.Pi * 0.5f)
				);

				_burstFlash.GlobalPosition = position;
				_burstFlash.Scale = Vector3.One * scale;

				if (_burstFlashMat != null)
				{
					_burstFlashMat.AlbedoColor = new Color(
						GlowColor.R,
						GlowColor.G,
						GlowColor.B,
						flash
					);
					_burstFlashMat.EmissionEnergyMultiplier =
						1.0f + flash * 8.0f;
				}
			}
		}
	}

	private void UpdateOverlays(float delta)
	{
		if (_talking)
			ApplyTalking(delta);

		if (_noticing)
			ApplyNotice(delta);

		float targetWatch = _watchingOrb ? 1.0f : 0.0f;
		_watchAmount = Mathf.MoveToward(
			_watchAmount,
			targetWatch,
			delta * 1.4f
		);

		if (_watchAmount > 0.001f)
			ApplyOrbWatch(_watchAmount);
	}

	private void ApplyTalking(float delta)
	{
		_talkTime += delta;

		float emphasis = 0.5f + 0.5f * Mathf.Sin(_talkTime * 1.6f);

		float nod =
			Mathf.DegToRad(NodDegrees) *
			(
				Mathf.Sin(_talkTime * 6.0f) * 0.6f +
				Mathf.Sin(_talkTime * 3.2f) * 0.4f
			) *
			(0.6f + 0.6f * emphasis);

		float tilt =
			Mathf.DegToRad(TalkTiltDegrees) *
			Mathf.Sin(_talkTime * 2.4f + 0.4f);

		ComposeBone(_spine2Bone, nod * 0.12f, tilt * 0.35f);
		ComposeBone(_neckBone, nod * 0.55f, tilt * 0.45f);
		ComposeBone(_headBone, nod * 0.45f, tilt * 0.55f);
	}

	private void ApplyNotice(float delta)
	{
		_noticeTime += delta;

		if (_noticeTime >= NoticeDuration)
		{
			_noticing = false;
			return;
		}

		float envelope = NoticeEnvelope(_noticeTime / NoticeDuration);

		float lean = -Mathf.DegToRad(NoticeLeanDegrees) * envelope;
		float arm = -Mathf.DegToRad(NoticeArmDegrees) * envelope;
		float inward = Mathf.DegToRad(NoticeInwardDegrees) * envelope;
		float elbow = -Mathf.DegToRad(NoticeElbowDegrees) * envelope;

		ComposeBone(_spine2Bone, lean, 0.0f);
		ComposeBone(_neckBone, lean * 0.4f, 0.0f);
		ComposeBone(_headBone, lean * 0.5f, 0.0f);

		ComposeBone(_leftArmBone, arm, inward);
		ComposeBone(_rightArmBone, arm, -inward);
		ComposeBone(_leftForeArmBone, elbow, 0.0f);
		ComposeBone(_rightForeArmBone, elbow, 0.0f);
	}

	private static float NoticeEnvelope(float t)
	{
		t = Mathf.Clamp(t, 0.0f, 1.0f);

		// Sobe rápido, segura e desce devagar.
		if (t < 0.18f)
			return t / 0.18f;

		if (t < 0.55f)
			return 1.0f;

		return 1.0f - SmoothStep((t - 0.55f) / 0.45f);
	}

	private void ApplyOrbWatch(float amount)
	{
		float pitch = -Mathf.DegToRad(OrbWatchPitchDegrees) * amount;
		float lean = -Mathf.DegToRad(OrbWatchLeanDegrees) * amount;

		ComposeBone(_spine2Bone, lean, 0.0f);
		ComposeBone(_neckBone, pitch * 0.5f, 0.0f);
		ComposeBone(_headBone, pitch * 0.7f, 0.0f);

		// Braços fechados e cotovelos bem dobrados, protegendo o rosto.
		float arm = -Mathf.DegToRad(OrbGuardArmDegrees) * amount;
		float inward = Mathf.DegToRad(OrbGuardInwardDegrees) * amount;
		float elbow = -Mathf.DegToRad(OrbGuardElbowDegrees) * amount;

		ComposeBone(_leftArmBone, arm, inward);
		ComposeBone(_rightArmBone, arm, -inward);
		ComposeBone(_leftForeArmBone, elbow, 0.0f);
		ComposeBone(_rightForeArmBone, elbow, 0.0f);
	}

	private void ComposeBone(int bone, float angleX, float angleZ)
	{
		if (bone < 0 || _skeleton == null)
			return;

		Transform3D pose = _skeleton.GetBonePose(bone);
		pose.Basis =
			pose.Basis
			* new Basis(Vector3.Right, angleX)
			* new Basis(Vector3.Back, angleZ);

		_skeleton.SetBonePose(bone, pose);
	}

	private static float SmoothStep(float value)
	{
		float t = Mathf.Clamp(value, 0.0f, 1.0f);
		return t * t * (3.0f - 2.0f * t);
	}

	// --- Movimento --------------------------------------------------

	private void UpdateJump(float delta)
	{
		_jumpTime += delta / _jumpDuration;

		float t = Mathf.Clamp(_jumpTime, 0.0f, 1.0f);

		Vector3 position = _jumpStart.Lerp(_jumpEnd, t);
		position.Y += 4.0f * _jumpHeight * t * (1.0f - t);

		GlobalPosition = position;

		if (t >= 1.0f)
		{
			GlobalPosition = _jumpEnd;
			_jumping = false;
		}

		Vector3 scale = Scale;
		Rotation = new Vector3(
			0.0f,
			Mathf.Lerp(_jumpStartYaw, _jumpEndYaw, t),
			0.0f
		);
		Scale = scale;
	}

	public void PlaceAt(Vector3 position)
	{
		_walking = false;
		_jumping = false;
		GlobalPosition = position;
	}

	public void WalkTo(Vector3 target, float speed)
	{
		_jumping = false;
		_walkTarget = target;
		_walkSpeed = Mathf.Max(speed, 0.1f);
		_walking = true;
	}

	/// <summary>Salto balístico até um ponto, usado na entrada do vilão.</summary>
	public void JumpTo(
		Vector3 target,
		float duration,
		float height,
		Vector3 facePoint,
		float yawOffsetDegrees = 0.0f)
	{
		_walking = false;
		_jumpStart = GlobalPosition;
		_jumpEnd = target;
		_jumpDuration = Mathf.Max(duration, 0.1f);
		_jumpHeight = height;
		_jumpTime = 0.0f;
		_jumping = true;

		_jumpStartYaw = Rotation.Y;

		Vector3 direction = facePoint - target;
		direction.Y = 0.0f;

		if (direction.LengthSquared() < 0.0001f)
		{
			_jumpEndYaw = _jumpStartYaw;
			return;
		}

		direction = direction.Normalized();

		float targetYaw =
			Mathf.Atan2(direction.X, direction.Z) +
			Mathf.DegToRad(yawOffsetDegrees);

		_jumpEndYaw =
			_jumpStartYaw +
			Mathf.Wrap(targetYaw - _jumpStartYaw, -Mathf.Pi, Mathf.Pi);
	}

	public void FaceTowards(Vector3 point, float yawOffsetDegrees = 0.0f)
	{
		Vector3 direction = point - GlobalPosition;
		direction.Y = 0.0f;

		if (direction.LengthSquared() < 0.0001f)
			return;

		direction = direction.Normalized();

		// O modelo olha para +Z no espaço local.
		float yaw =
			Mathf.Atan2(direction.X, direction.Z) +
			Mathf.DegToRad(yawOffsetDegrees);

		Vector3 scale = Scale;
		Rotation = new Vector3(0.0f, yaw, 0.0f);
		Scale = scale;
	}

	private void FaceDirection(Vector3 direction)
	{
		// O modelo olha para +Z no espaço local.
		float yaw = Mathf.Atan2(direction.X, direction.Z);

		Vector3 scale = Scale;
		Rotation = new Vector3(0.0f, yaw, 0.0f);
		Scale = scale;
	}

	public Vector3 GetChestPosition()
	{
		return GlobalPosition + Vector3.Up * ChestHeight;
	}

	/// <summary>
	/// Faz o brilho dar um estouro final e destrói o Buu junto com a
	/// explosão da Genki Dama.
	/// </summary>
	public void Explode()
	{
		_glowing = true;
		_burstingGlow = true;
		_burstGlowTime = 0.0f;

		Destroy();
	}

	public void Destroy()
	{
		_walking = false;
		_jumping = false;
		_talking = false;
		_noticing = false;
		_watchingOrb = false;
		_destroyed = true;

		if (_player != null)
			_player.Stop();

		var tween = CreateTween();
		tween.SetParallel(true);

		tween.TweenProperty(
			this,
			"scale",
			Vector3.Zero,
			DestructionDuration
		).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);

		tween.TweenProperty(
			this,
			"rotation:y",
			Rotation.Y + Mathf.Tau * DestructionSpinTurns,
			DestructionDuration
		);

		tween.SetParallel(false);
		tween.TweenCallback(Callable.From(() =>
		{
			Visible = false;
			_glowing = false;
			_burstingGlow = false;

			if (_burstFlash != null)
				_burstFlash.Visible = false;

			if (_chestGlowLight != null)
				_chestGlowLight.Visible = false;
		}));

		GD.Print("KidBuu: destruído.");
	}
}
