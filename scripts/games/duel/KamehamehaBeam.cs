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

	public override void _ExitTree()
	{
		Clear();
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
	/// Dois feixes se encontram no meio do caminho. O ponto de encontro fica
	/// deslocado na direção do vencedor conforme a diferença de carga.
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

		Vector3 direction = axis / distance;
		float winnerCharge = winnerIsA ? chargeA : chargeB;
		float loserCharge = winnerIsA ? chargeB : chargeA;
		float advantage = Mathf.Clamp(winnerCharge - loserCharge, 0.0f, 1.0f);
		float bias = 0.35f * advantage;
		float offset = (winnerIsA ? bias : -bias) / distance;
		Vector3 meet = fromA + direction * distance * (0.5f + offset);

		CreateSegment(fromA, meet, chargeA, null);
		CreateSegment(fromB, meet, chargeB, null);

		float radius = 0.30f + 0.25f * Mathf.Max(chargeA, chargeB);
		Color tint = new(0.75f, 0.92f, 1.0f);

		Node3D orb = new() { Name = "ClashOrb" };
		AddChild(orb);
		orb.GlobalPosition = meet;
		_holders.Add(orb);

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
		finish.TweenInterval(Mathf.Max(0.1f, duration));
		finish.TweenCallback(Callable.From(Clear));
		_clashFinish = finish;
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

		Basis basis = new(new Quaternion(Vector3.Up, direction.Normalized()));
		Transform3D alignment = new(
			basis.Scaled(new Vector3(1.0f, length, 1.0f)),
			from + direction * 0.5f
		);

		Node3D holder = new() { Name = "Beam" };
		AddChild(holder);
		holder.GlobalTransform = alignment;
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
