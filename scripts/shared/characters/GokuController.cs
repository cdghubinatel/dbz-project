using Godot;

public partial class GokuController : Node3D
{
	[Export]
	public AnimationPlayer AnimationPlayer;

	[Export]
	public Skeleton3D Skeleton;

	[Export]
	public string ChargingAnimationName = "mixamo_com";

	[Export]
	public double ChargingPoseTime = 1.4;

	[ExportGroup("Charging")]
	[Export]
	public float ChargingPlaybackSpeed = 0.55f;

	[ExportGroup("Idle")]
	[Export]
	public bool EnableBreathing = true;

	[Export]
	public float BreathingSpeed = 0.35f;

	[Export]
	public float BreathingAngleDegrees = 1.2f;

	[Export]
	public float BreathingSwayDegrees = 0.5f;

	[ExportGroup("Speech")]
	[Export]
	public bool EnableTalking = true;

	[Export]
	public float MouthFlapsPerSecond = 3.2f;

	[Export]
	public float NodDegrees = 2.2f;

	[Export]
	public float TalkTiltDegrees = 1.4f;

	[Export]
	public float TalkSwayDegrees = 0.8f;

	[ExportGroup("Duel Attack")]
	[Export]
	public double DuelAttackPoseTime = 1.5;

	[Export]
	public double DuelIdlePoseTime = 7.0;

	[Export]
	public float DuelAttackSpeed = 3.0f;

	[Export]
	public float DuelAttackHold = 0.45f;

	[Export]
	public float DuelReturnSpeed = 6.0f;

	[ExportGroup("Throw")]
	[Export]
	public float ThrowDuration = 1.5f;

	[Export]
	public float ThrowHold = 1.1f;

	[Export]
	public float ThrowRestDuration = 1.2f;

	[Export]
	public float ThrowTurnFraction = 0.6f;

	[Export]
	public float ThrowArmPitchDegrees = 105.0f;

	[Export]
	public float ThrowArmYawDegrees = 12.0f;

	[Export]
	public float ThrowElbowDegrees = -18.0f;

	[Export]
	public float ThrowShoulderDegrees = 8.0f;

	private bool _isCharging = false;
	private bool _poseHeld = false;
	private bool _pendingBasePose = false;
	private float _breathTime = 0.0f;

	private int _spineBone = -1;
	private int _spine1Bone = -1;
	private int _spine2Bone = -1;
	private int _neckBone = -1;
	private int _headBone = -1;

	private Transform3D _spineBase;
	private Transform3D _spine1Base;
	private Transform3D _spine2Base;
	private Transform3D _neckBase;
	private Transform3D _headBase;

	private bool _talking;
	private float _talkTime;
	private StandardMaterial3D _faceMaterial;
	private Texture2D[] _mouthTextures;
	private int _mouthFrame = -1;

	private readonly string[] _armBoneNames =
	{
		"mixamorig_LeftShoulder",
		"mixamorig_LeftArm",
		"mixamorig_LeftForeArm",
		"mixamorig_RightShoulder",
		"mixamorig_RightArm",
		"mixamorig_RightForeArm",
	};

	private int[] _armBones;
	private Transform3D[] _restArmPoses;
	private Transform3D[] _chargeArmPoses;
	private Transform3D[] _throwArmPoses;

	private bool _throwing;
	private float _throwTime;
	private float _throwStartYaw;
	private float _throwStartGlobalYaw;
	private float _throwTargetYaw;

	private bool _duelAttacking;
	private bool _duelHolding;
	private bool _duelReturning;
	private double _duelHoldUntil;

	public override void _Ready()
	{
		if (AnimationPlayer == null)
			AnimationPlayer = GetNodeOrNull<AnimationPlayer>("AnimationPlayer");

		if (Skeleton == null)
			Skeleton = GetNodeOrNull<Skeleton3D>("Skeleton3D");

		if (AnimationPlayer == null)
			GD.PrintErr("GokuController: AnimationPlayer não encontrado.");

		if (Skeleton == null)
		{
			GD.PrintErr("GokuController: Skeleton3D não encontrado.");
			return;
		}

		_spineBone = Skeleton.FindBone("mixamorig_Spine");
		_spine1Bone = Skeleton.FindBone("mixamorig_Spine1");
		_spine2Bone = Skeleton.FindBone("mixamorig_Spine2");
		_neckBone = Skeleton.FindBone("mixamorig_Neck");
		_headBone = Skeleton.FindBone("mixamorig_Head");

		GD.Print($"GokuController: {Skeleton.GetBoneCount()} bones encontrados.");

		CaptureBreathingBasePose();
		CaptureRestArms();
		FindFaceMaterial();
	}

	public override void _Process(double delta)
	{
		UpdateAnimationState();

		if (Skeleton == null)
			return;

		bool duelAttacking = _duelAttacking || _duelHolding || _duelReturning;

		if (!_isCharging && !duelAttacking)
		{
			if (_pendingBasePose)
			{
				CaptureBreathingBasePose();
				_pendingBasePose = false;
				_breathTime = 0.0f;
			}

			if (EnableBreathing)
				ApplyBreathing((float)delta);

			if (_talking)
				ApplyTalking((float)delta);
		}

		if (_throwing)
			UpdateThrow((float)delta);

		UpdateMouth();
	}

	/// <summary>
	/// No duelo a animação é a mesma da cena do Genki Dama: as mãos sobem
	/// até acima da cabeça no disparo e depois descem sozinhas.
	/// </summary>
	private void UpdateAnimationState()
	{
		if (AnimationPlayer == null)
			return;

		if (_duelAttacking)
		{
			if (AnimationPlayer.CurrentAnimationPosition >= DuelAttackPoseTime)
			{
				AnimationPlayer.Pause();
				AnimationPlayer.Seek(DuelAttackPoseTime, true);
				AnimationPlayer.SpeedScale = 1.0f;

				_duelAttacking = false;
				_duelHolding = true;
				_duelHoldUntil = Time.GetTicksMsec() / 1000.0 + DuelAttackHold;
			}

			return;
		}

		if (_duelHolding)
		{
			if (Time.GetTicksMsec() / 1000.0 >= _duelHoldUntil)
			{
				_duelHolding = false;
				_duelReturning = true;

				AnimationPlayer.Play(ChargingAnimationName);
				AnimationPlayer.Seek(DuelAttackPoseTime, true);
				AnimationPlayer.SpeedScale = DuelReturnSpeed;
			}

			return;
		}

		if (_duelReturning)
		{
			if (AnimationPlayer.CurrentAnimationPosition >= DuelIdlePoseTime)
			{
				AnimationPlayer.Pause();
				AnimationPlayer.Seek(0.0, true);
				AnimationPlayer.SpeedScale = 1.0f;

				_duelReturning = false;
				_pendingBasePose = true;
				_breathTime = 0.0f;
			}

			return;
		}

		if (_isCharging && AnimationPlayer.CurrentAnimationPosition >= ChargingPoseTime)
			StopAtChargingPose();
	}

	private void CancelDuelAttack()
	{
		_duelAttacking = false;
		_duelHolding = false;
		_duelReturning = false;
	}

	/// <summary>
	/// Inicia a carga. <paramref name="holdTime"/> permite parar a animação
	/// em outro instante: o duelo usa a pose de "juntar energia" (mãos no
	/// quadril), enquanto a cena do Genki Dama espera os braços subirem.
	/// </summary>
	public void StartCharging(double holdTime = -1.0)
	{
		if (AnimationPlayer == null)
			return;

		if (holdTime >= 0.0)
			ChargingPoseTime = holdTime;

		if (!AnimationPlayer.HasAnimation(ChargingAnimationName))
		{
			GD.PrintErr(
				$"GokuController: animação '{ChargingAnimationName}' não encontrada."
			);
			return;
		}

		// Uma nova carga interrompe o arremesso: as mãos voltam para a
		// pose de carregamento em vez de continuarem subindo.
		_throwing = false;
		CancelDuelAttack();
		_poseHeld = false;
		_pendingBasePose = false;
		_breathTime = 0.0f;
		_isCharging = true;

		AnimationPlayer.Stop();
		AnimationPlayer.SpeedScale = Mathf.Max(ChargingPlaybackSpeed, 0.05f);
		AnimationPlayer.Play(ChargingAnimationName);

		GD.Print("Goku: animação de carregamento iniciada.");
	}

	public void StopAtChargingPose()
	{
		if (AnimationPlayer == null)
			return;

		AnimationPlayer.Pause();
		AnimationPlayer.Seek(ChargingPoseTime, true);
		AnimationPlayer.SpeedScale = 1.0f;

		_isCharging = false;
		_poseHeld = true;
		_pendingBasePose = true;

		GD.Print("Goku: pose de carregamento atingida.");
	}

	/// <summary>
	/// Disparo do duelo: retoma a animação da carga e leva as mãos para
	/// cima da cabeça, segura por um instante e desce até a pose parada.
	/// </summary>
	public void PlayDuelAttack()
	{
		if (AnimationPlayer == null)
			return;

		if (!AnimationPlayer.HasAnimation(ChargingAnimationName))
			return;

		_throwing = false;
		_isCharging = false;
		_duelAttacking = true;
		_duelHolding = false;
		_duelReturning = false;
		_poseHeld = false;
		_pendingBasePose = false;

		AnimationPlayer.Play(ChargingAnimationName);
		AnimationPlayer.Seek(ChargingPoseTime, true);
		AnimationPlayer.SpeedScale = Mathf.Max(DuelAttackSpeed, 0.05f);

		GD.Print("Goku: ataque do duelo iniciado.");
	}

	// --- Fala -------------------------------------------------------

	public void StartTalking()
	{
		if (!EnableTalking)
			return;

		_talking = true;
		_talkTime = 0.0f;
	}

	public void StopTalking()
	{
		_talking = false;

		if (_faceMaterial != null && _mouthTextures != null)
		{
			SetMouthFrame(0);
		}
	}

	private void ApplyTalking(float delta)
	{
		_talkTime += delta;

		float emphasis = 0.5f + 0.5f * Mathf.Sin(_talkTime * 1.35f);

		float nod =
			Mathf.DegToRad(NodDegrees) *
			(
				Mathf.Sin(_talkTime * 6.2f) * 0.55f +
				Mathf.Sin(_talkTime * 3.1f) * 0.45f
			) *
			(0.65f + 0.55f * emphasis);

		float tilt =
			Mathf.DegToRad(TalkTiltDegrees) *
			Mathf.Sin(_talkTime * 2.1f + 0.7f);

		float sway =
			Mathf.DegToRad(TalkSwayDegrees) *
			Mathf.Sin(_talkTime * 1.7f + 1.1f);

		ComposeBone(_spine2Bone, nod * 0.10f, sway * 0.35f);
		ComposeBone(_neckBone, nod * 0.55f, tilt * 0.45f);
		ComposeBone(_headBone, nod * 0.45f, tilt * 0.55f);
	}

	private void ComposeBone(int bone, float angleX, float angleZ)
	{
		if (bone < 0)
			return;

		Transform3D pose = Skeleton.GetBonePose(bone);
		pose.Basis =
			pose.Basis
			* new Basis(Vector3.Right, angleX)
			* new Basis(Vector3.Back, angleZ);

		Skeleton.SetBonePose(bone, pose);
	}

	private void FindFaceMaterial()
	{
		var frames = new Texture2D[4];

		for (int i = 0; i < frames.Length; i++)
		{
			frames[i] = GD.Load<Texture2D>(
				$"res://assets/characters/textures/mouth/face_mouth_{i}.png"
			);

			if (frames[i] == null)
			{
				GD.PrintErr($"GokuController: textura de boca {i} não encontrada.");
				return;
			}
		}

		foreach (MeshInstance3D meshInstance in
			FindChildren("*", "MeshInstance3D", true, false))
		{
			Mesh mesh = meshInstance.Mesh;

			if (mesh == null)
				continue;

			for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
			{
				if (meshInstance.GetActiveMaterial(surface) is not StandardMaterial3D source)
					continue;

				Texture2D texture = source.AlbedoTexture;

				if (texture == null || !texture.ResourcePath.Contains("face1"))
					continue;

				var material = source.Duplicate() as StandardMaterial3D;

				if (material == null)
					continue;

				meshInstance.SetSurfaceOverrideMaterial(surface, material);

				_faceMaterial = material;
				_mouthTextures = frames;

				GD.Print(
					$"GokuController: boca ligada em '{meshInstance.Name}' " +
					$"(surface {surface})."
				);

				return;
			}
		}

		GD.PrintErr("GokuController: textura do rosto (face1) não encontrada.");
	}

	private void UpdateMouth()
	{
		if (_faceMaterial == null || _mouthTextures == null)
			return;

		int frame = 0;

		if (_talking)
		{
			float fast =
				0.5f + 0.5f * Mathf.Sin(_talkTime * Mathf.Tau * MouthFlapsPerSecond);

			float slow =
				0.5f + 0.5f * Mathf.Sin(_talkTime * Mathf.Tau * 0.55f + 1.3f);

			float open =
				fast * (0.45f + 0.55f * slow) +
				0.10f * Mathf.Sin(_talkTime * Mathf.Tau * 1.5f);

			open = Mathf.Clamp(open, 0.0f, 1.0f);

			frame = open < 0.30f ? 0 : open < 0.58f ? 1 : open < 0.82f ? 2 : 3;
		}

		SetMouthFrame(frame);
	}

	private void SetMouthFrame(int frame)
	{
		if (_mouthFrame == frame || _faceMaterial == null || _mouthTextures == null)
			return;

		_mouthFrame = frame;
		_faceMaterial.AlbedoTexture = _mouthTextures[frame];
	}

	// --- Arremesso --------------------------------------------------

	public void PlayThrow(Vector3 targetWorldPosition)
	{
		if (Skeleton == null || _armBones == null)
			return;

		CancelDuelAttack();

		_throwing = true;
		_throwTime = 0.0f;
		_throwStartYaw = Rotation.Y;
		// A direção do alvo é global, então o desvio precisa ser medido a
		// partir da orientação global. No duelo o pai já gira o Goku para
		// encarar o Buu; sem isso o arremesso somava essa rotação de novo e
		// deixava o personagem de costas para a câmera.
		_throwStartGlobalYaw = GlobalRotation.Y;

		Vector3 direction = targetWorldPosition - GlobalPosition;
		direction.Y = 0.0f;

		if (direction.LengthSquared() > 0.0001f)
		{
			float fullYaw = Mathf.Atan2(direction.X, direction.Z);
			float deltaYaw = Mathf.Wrap(
				fullYaw - _throwStartGlobalYaw,
				-Mathf.Pi,
				Mathf.Pi
			);

			_throwTargetYaw =
				_throwStartYaw + deltaYaw * Mathf.Clamp(ThrowTurnFraction, 0.0f, 1.0f);
		}
		else
		{
			_throwTargetYaw = _throwStartYaw;
		}

		_chargeArmPoses = new Transform3D[_armBones.Length];

		for (int i = 0; i < _armBones.Length; i++)
			_chargeArmPoses[i] = Skeleton.GetBonePose(_armBones[i]);

		_throwArmPoses = BuildThrowArmPoses();

		// A pose do arremesso é procedural; parar a animação evita que ela
		// continue mexendo nos braços por baixo.
		_isCharging = false;
		AnimationPlayer?.Stop();

		GD.Print("Goku: arremesso iniciado.");
	}

	private void CaptureRestArms()
	{
		if (Skeleton == null)
			return;

		_armBones = new int[_armBoneNames.Length];
		_restArmPoses = new Transform3D[_armBoneNames.Length];

		for (int i = 0; i < _armBoneNames.Length; i++)
		{
			_armBones[i] = Skeleton.FindBone(_armBoneNames[i]);
			_restArmPoses[i] =
				_armBones[i] >= 0
					? Skeleton.GetBonePose(_armBones[i])
					: Transform3D.Identity;
		}
	}

	private Transform3D[] BuildThrowArmPoses()
	{
		for (int i = 0; i < _armBones.Length; i++)
		{
			if (_armBones[i] >= 0)
				Skeleton.SetBonePose(_armBones[i], _chargeArmPoses[i]);
		}

		float pitch = Mathf.DegToRad(ThrowArmPitchDegrees);
		float yaw = Mathf.DegToRad(ThrowArmYawDegrees);
		float elbow = Mathf.DegToRad(ThrowElbowDegrees);
		float shoulder = Mathf.DegToRad(ThrowShoulderDegrees);

		RotateBoneAroundSkeletonAxis(FindArm("LeftShoulder"), Vector3.Right, shoulder);
		RotateBoneAroundSkeletonAxis(FindArm("RightShoulder"), Vector3.Right, shoulder);

		RotateBoneAroundSkeletonAxis(FindArm("LeftArm"), Vector3.Right, pitch);
		RotateBoneAroundSkeletonAxis(FindArm("LeftArm"), Vector3.Up, yaw);

		RotateBoneAroundSkeletonAxis(FindArm("RightArm"), Vector3.Right, pitch);
		RotateBoneAroundSkeletonAxis(FindArm("RightArm"), Vector3.Up, -yaw);

		RotateBoneAroundSkeletonAxis(FindArm("LeftForeArm"), Vector3.Right, elbow);
		RotateBoneAroundSkeletonAxis(FindArm("RightForeArm"), Vector3.Right, elbow);

		var result = new Transform3D[_armBones.Length];

		for (int i = 0; i < _armBones.Length; i++)
			result[i] = Skeleton.GetBonePose(_armBones[i]);

		for (int i = 0; i < _armBones.Length; i++)
		{
			if (_armBones[i] >= 0)
				Skeleton.SetBonePose(_armBones[i], _chargeArmPoses[i]);
		}

		return result;
	}

	private int FindArm(string shortName)
	{
		return Skeleton.FindBone("mixamorig_" + shortName);
	}

	private void UpdateThrow(float delta)
	{
		_throwTime += delta;

		float throwAmount;
		float restAmount = 0.0f;

		if (_throwTime <= ThrowDuration)
		{
			throwAmount = SmoothStep(_throwTime / Mathf.Max(ThrowDuration, 0.01f));
		}
		else if (_throwTime <= ThrowDuration + ThrowHold)
		{
			throwAmount = 1.0f;
		}
		else
		{
			throwAmount = 1.0f;

			float restT =
				(_throwTime - ThrowDuration - ThrowHold) /
				Mathf.Max(ThrowRestDuration, 0.01f);

			restAmount = SmoothStep(Mathf.Clamp(restT, 0.0f, 1.0f));
		}

		for (int i = 0; i < _armBones.Length; i++)
		{
			if (_armBones[i] < 0)
				continue;

			Transform3D pose = _chargeArmPoses[i].InterpolateWith(
				_throwArmPoses[i],
				throwAmount
			);

			if (restAmount > 0.0f)
				pose = pose.InterpolateWith(_restArmPoses[i], restAmount);

			Skeleton.SetBonePose(_armBones[i], pose);
		}

		float yaw = Mathf.Lerp(
			_throwStartYaw,
			_throwTargetYaw,
			throwAmount
		);

		yaw = Mathf.Lerp(yaw, _throwStartYaw, restAmount);
		Rotation = new Vector3(0.0f, yaw, 0.0f);

		if (_throwTime >= ThrowDuration + ThrowHold + ThrowRestDuration)
		{
			_throwing = false;

			for (int i = 0; i < _armBones.Length; i++)
			{
				if (_armBones[i] >= 0)
					Skeleton.SetBonePose(_armBones[i], _restArmPoses[i]);
			}

			Rotation = new Vector3(0.0f, _throwStartYaw, 0.0f);
		}
	}

	private void RotateBoneAroundSkeletonAxis(int bone, Vector3 axis, float angle)
	{
		if (bone < 0 || Mathf.IsZeroApprox(angle))
			return;

		Transform3D global = Skeleton.GetBoneGlobalPose(bone);
		global.Basis = new Basis(axis.Normalized(), angle) * global.Basis;

		int parent = Skeleton.GetBoneParent(bone);
		Transform3D parentGlobal =
			parent >= 0
				? Skeleton.GetBoneGlobalPose(parent)
				: Transform3D.Identity;

		Skeleton.SetBonePose(bone, parentGlobal.AffineInverse() * global);
	}

	private static float SmoothStep(float value)
	{
		float t = Mathf.Clamp(value, 0.0f, 1.0f);
		return t * t * (3.0f - 2.0f * t);
	}

	// --- Respiração -------------------------------------------------

	private void CaptureBreathingBasePose()
	{
		if (Skeleton == null)
			return;

		if (_spineBone >= 0)
			_spineBase = Skeleton.GetBonePose(_spineBone);
		if (_spine1Bone >= 0)
			_spine1Base = Skeleton.GetBonePose(_spine1Bone);
		if (_spine2Bone >= 0)
			_spine2Base = Skeleton.GetBonePose(_spine2Bone);
		if (_neckBone >= 0)
			_neckBase = Skeleton.GetBonePose(_neckBone);
		if (_headBone >= 0)
			_headBase = Skeleton.GetBonePose(_headBone);
	}

	private void ApplyBreathing(float delta)
	{
		_breathTime += delta * Mathf.Tau * BreathingSpeed;

		float breath = Mathf.Sin(_breathTime);
		float sway = Mathf.Sin(_breathTime * 0.5f + 1.1f);

		float angleX = Mathf.DegToRad(BreathingAngleDegrees) * breath;
		float angleZ = Mathf.DegToRad(BreathingSwayDegrees) * sway;

		ApplyBreathingRotation(_spineBone, _spineBase, angleX * 0.35f, angleZ * 0.5f);
		ApplyBreathingRotation(_spine1Bone, _spine1Base, angleX * 0.65f, angleZ * 0.8f);
		ApplyBreathingRotation(_spine2Bone, _spine2Base, angleX * 0.50f, angleZ * 0.6f);
		ApplyBreathingRotation(_neckBone, _neckBase, -angleX * 0.25f, -angleZ * 0.4f);
		ApplyBreathingRotation(_headBone, _headBase, -angleX * 0.20f, -angleZ * 0.3f);
	}

	private void ApplyBreathingRotation(
		int bone,
		Transform3D basePose,
		float angleX,
		float angleZ)
	{
		if (bone < 0)
			return;

		Transform3D pose = basePose;
		pose.Basis =
			pose.Basis
			* new Basis(Vector3.Right, angleX)
			* new Basis(Vector3.Back, angleZ);

		Skeleton.SetBonePose(bone, pose);
	}

	public bool IsCharging()
	{
		return _isCharging;
	}

	public bool IsPoseHeld()
	{
		return _poseHeld;
	}

	public Skeleton3D GetSkeleton()
	{
		return Skeleton;
	}
}
