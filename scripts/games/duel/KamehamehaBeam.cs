using Godot;
using System.Collections.Generic;

/// <summary>
/// Feixe de Kamehameha em camadas: núcleo branco, halo aditivo, partículas,
/// luz e clarão na origem. Sem física; o dano é decidido pelas regras.
/// Também mantém os feixes do confronto até o resultado.
/// </summary>
public partial class KamehamehaBeam : Node3D
{
	private readonly List<Node3D> _holders = new();
	private readonly Dictionary<Node3D, Tween> _fadeTweens = new();
	private readonly List<Tween> _flashTweens = new();
	private Tween _clashPulse;
	private Tween _clashFinish;
	private Node3D _clashHolderA;
	private Node3D _clashHolderB;
	private Node3D _clashOrb;
	private Vector3 _clashFromA;
	private Vector3 _clashFromB;
	private float _clashOffset;
	private float _clashDuration;
	private float _clashElapsed;
	private bool _clashActive;

	public override void _ExitTree()
	{
		Clear();
	}

	public override void _Process(double delta)
	{
		if (!_clashActive)
			return;

		_clashElapsed += (float)delta;
		float progress =
			_clashDuration <= 0.0f
				? 1.0f
				: Mathf.Clamp(_clashElapsed / _clashDuration, 0.0f, 1.0f);

		UpdateClash(progress);

		if (progress >= 1.0f)
			_clashActive = false;
	}

	public void Fire(Vector3 from, Vector3 to, float charge, Color? color = null)
	{
		Node3D holder = CreateSegment(from, to, charge, color);

		if (holder == null)
			return;

		MeshInstance3D muzzle = holder.GetNodeOrNull<MeshInstance3D>("Muzzle");

		if (muzzle != null)
		{
			muzzle.Scale = Vector3.One * 0.2f;
			Tween flash = CreateTween();
			flash.TweenProperty(muzzle, "scale", Vector3.One * 1.3f, 0.08f);
			flash.TweenProperty(muzzle, "scale", Vector3.Zero, 0.28f);
			_flashTweens.Add(flash);
		}

		Tween fade = CreateTween();
		fade.TweenInterval(0.35f);
		fade.TweenProperty(holder, "scale", new Vector3(0.15f, 1.0f, 0.15f), 0.35f);
		fade.TweenCallback(Callable.From(() => FreeHolder(holder)));
		_fadeTweens[holder] = fade;
	}

	/// <summary>Remove todos os feixes vivos (usado ao iniciar um confronto).</summary>
	public void Clear()
	{
		_clashActive = false;
		_clashHolderA = null;
		_clashHolderB = null;
		_clashOrb = null;

		_clashPulse?.Kill();
		_clashPulse = null;
		_clashFinish?.Kill();
		_clashFinish = null;

		foreach (Tween flash in _flashTweens)
			flash.Kill();

		_flashTweens.Clear();

		foreach (Node3D holder in _holders)
		{
			if (_fadeTweens.TryGetValue(holder, out Tween fade))
			{
				fade.Kill();
				_fadeTweens.Remove(holder);
			}

			if (GodotObject.IsInstanceValid(holder))
				holder.QueueFree();
		}

		_holders.Clear();
		_fadeTweens.Clear();
	}

	/// <summary>
	/// Dois feixes se encontram no meio do caminho. O ponto começa no centro e
	/// desliza na direção do vencedor, tremendo até o resultado.
	/// </summary>
	public void StartClash(
		Vector3 fromA,
		Vector3 fromB,
		float chargeA,
		float chargeB,
		bool winnerIsA,
		float duration
	)
	{
		Vector3 axis = fromB - fromA;
		float distance = axis.Length();

		if (distance < 0.01f)
			return;

		_clashFromA = fromA;
		_clashFromB = fromB;
		_clashOffset = ClashMeeting.Bias(chargeA, chargeB, winnerIsA) / distance;
		_clashDuration = Mathf.Max(0.1f, duration);
		_clashElapsed = 0.0f;
		_clashActive = true;

		Vector3 center = fromA + axis * 0.5f;
		_clashHolderA = CreateSegment(fromA, center, chargeA, null);
		_clashHolderB = CreateSegment(fromB, center, chargeB, null);

		float radius = 0.30f + 0.25f * Mathf.Max(chargeA, chargeB);
		Color tint = new(0.75f, 0.92f, 1.0f);

		Node3D orb = new() { Name = "ClashOrb" };
		AddChild(orb);
		orb.GlobalPosition = center;
		_holders.Add(orb);
		_clashOrb = orb;

		MeshInstance3D sphere = new()
		{
			Name = "Energy",
			Mesh = new SphereMesh { Radius = radius, Height = radius * 2.0f },
			MaterialOverride = CreateMaterial(tint, true),
		};

		orb.AddChild(sphere);

		OmniLight3D light = new()
		{
			Name = "ClashLight",
			LightColor = tint,
			LightEnergy = 4.0f,
			OmniRange = 7.0f,
		};

		orb.AddChild(light);

		CpuParticles3D particles = new()
		{
			Name = "ClashSparks",
			Amount = 80,
			Lifetime = 0.6,
			EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
			EmissionSphereRadius = radius * 1.6f,
			Direction = Vector3.Up,
			Spread = 180.0f,
			InitialVelocityMin = 0.5f,
			InitialVelocityMax = 2.0f,
			Gravity = Vector3.Zero,
			Mesh = new SphereMesh { Radius = 0.04f, Height = 0.08f },
			Color = tint,
			Emitting = true,
		};

		orb.AddChild(particles);

		Tween pulse = CreateTween().SetLoops();
		pulse.TweenProperty(sphere, "scale", Vector3.One * 1.25f, 0.18f);
		pulse.TweenProperty(sphere, "scale", Vector3.One, 0.18f);
		_clashPulse = pulse;

		Tween finish = CreateTween();
		finish.TweenInterval(_clashDuration);
		finish.TweenCallback(Callable.From(Clear));
		_clashFinish = finish;
	}

	private void UpdateClash(float progress)
	{
		Vector3 axis = _clashFromB - _clashFromA;
		Vector3 meet = _clashFromA + axis * ClashMeeting.Fraction(_clashOffset, progress);
		float shake = ClashMeeting.Shake(progress);

		if (Mathf.Abs(shake) > 0.0001f)
		{
			Vector3 direction = axis.Normalized();
			Vector3 side = direction.Cross(Vector3.Up);

			if (side.LengthSquared() < 0.001f)
				side = direction.Cross(Vector3.Right);

			if (side.LengthSquared() > 0.001f)
				meet += side.Normalized() * shake * 0.12f;

			meet += Vector3.Up * shake * 0.05f;
		}

		if (_clashHolderA != null && GodotObject.IsInstanceValid(_clashHolderA))
			_clashHolderA.GlobalTransform = AlignSegment(_clashFromA, meet);

		if (_clashHolderB != null && GodotObject.IsInstanceValid(_clashHolderB))
			_clashHolderB.GlobalTransform = AlignSegment(_clashFromB, meet);

		if (_clashOrb != null && GodotObject.IsInstanceValid(_clashOrb))
			_clashOrb.GlobalPosition = meet;
	}

	private Node3D CreateSegment(Vector3 from, Vector3 to, float charge, Color? color)
	{
		Vector3 direction = to - from;
		float length = direction.Length();

		if (length < 0.01f)
			return null;

		float power = Mathf.Clamp(charge, 0.0f, 1.0f);
		float radius = 0.10f + 0.24f * power;
		Color tint = color ?? new Color(0.40f, 0.85f, 1.0f);

		Node3D holder = new() { Name = "Beam" };
		AddChild(holder);
		holder.GlobalTransform = AlignSegment(from, to);
		_holders.Add(holder);

		// Halo externo, aditivo e translúcido.
		MeshInstance3D halo = CreateLayer(
			radius * 2.0f,
			radius * 1.1f,
			new Color(tint.R, tint.G, tint.B, 0.40f),
			true
		);

		holder.AddChild(halo);

		// Núcleo branco-azulado, mais fino e opaco.
		MeshInstance3D core = CreateLayer(
			radius * 0.75f,
			radius * 0.45f,
			new Color(
				Mathf.Lerp(0.85f, 1.0f, power),
				Mathf.Lerp(0.95f, 1.0f, power),
				1.0f,
				1.0f
			),
			false
		);

		holder.AddChild(core);

		CpuParticles3D sparks = new()
		{
			Name = "Sparks",
			Amount = 64,
			Lifetime = 0.55,
			EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
			EmissionSphereRadius = radius * 1.4f,
			Direction = Vector3.Up,
			Spread = 180.0f,
			InitialVelocityMin = 0.3f,
			InitialVelocityMax = 1.4f,
			Gravity = Vector3.Zero,
			Mesh = new SphereMesh { Radius = 0.035f, Height = 0.07f },
			Color = tint,
			Emitting = true,
		};

		holder.AddChild(sparks);

		OmniLight3D light = new()
		{
			Name = "BeamLight",
			LightColor = tint,
			LightEnergy = 2.0f + 2.5f * power,
			OmniRange = 5.0f + 3.0f * power,
		};

		holder.AddChild(light);

		SphereMesh muzzleMesh = new()
		{
			Radius = radius * 1.5f,
			Height = radius * 3.0f,
		};

		MeshInstance3D muzzle = new()
		{
			Name = "Muzzle",
			Mesh = muzzleMesh,
			MaterialOverride = CreateMaterial(
				new Color(0.9f, 0.98f, 1.0f, 0.95f),
				true
			),
		};

		holder.AddChild(muzzle);
		muzzle.Scale = Vector3.One * 0.2f;

		return holder;
	}

	private static Transform3D AlignSegment(Vector3 from, Vector3 to)
	{
		Vector3 direction = to - from;
		float length = direction.Length();

		if (length < 0.0001f)
			return new Transform3D(Basis.Identity, from);

		Basis basis = new(new Quaternion(Vector3.Up, direction / length));

		return new Transform3D(
			basis.Scaled(new Vector3(1.0f, length, 1.0f)),
			from + direction * 0.5f
		);
	}

	private void FreeHolder(Node3D holder)
	{
		_holders.Remove(holder);

		if (_fadeTweens.TryGetValue(holder, out Tween fade))
		{
			fade.Kill();
			_fadeTweens.Remove(holder);
		}

		if (GodotObject.IsInstanceValid(holder))
			holder.QueueFree();
	}

	private static MeshInstance3D CreateLayer(
		float topRadius,
		float bottomRadius,
		Color color,
		bool additive
	)
	{
		CylinderMesh mesh = new()
		{
			TopRadius = topRadius,
			BottomRadius = bottomRadius,
			Height = 1.0f,
			RadialSegments = 20,
			Rings = 2,
		};

		return new MeshInstance3D
		{
			Mesh = mesh,
			MaterialOverride = CreateMaterial(color, additive),
		};
	}

	private static StandardMaterial3D CreateMaterial(Color color, bool additive)
	{
		StandardMaterial3D material = new()
		{
			AlbedoColor = color,
			EmissionEnabled = true,
			Emission = new Color(color.R, color.G, color.B),
			EmissionEnergyMultiplier = additive ? 2.0f : 4.0f,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
		};

		if (additive)
			material.BlendMode = BaseMaterial3D.BlendModeEnum.Add;

		return material;
	}
}
