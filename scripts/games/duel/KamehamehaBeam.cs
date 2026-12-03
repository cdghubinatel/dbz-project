using Godot;

/// <summary>
/// Feixe de Kamehameha em camadas: núcleo branco, halo aditivo, partículas,
/// luz e clarão na origem. Sem física; o dano é decidido pelas regras.
/// </summary>
public partial class KamehamehaBeam : Node3D
{
	public void Fire(Vector3 from, Vector3 to, float charge, Color? color = null)
	{
		Vector3 direction = to - from;
		float length = direction.Length();

		if (length < 0.01f)
			return;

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

		Tween flash = CreateTween();
		flash.TweenProperty(muzzle, "scale", Vector3.One * 1.3f, 0.08f);
		flash.TweenProperty(muzzle, "scale", Vector3.Zero, 0.28f);

		Tween fade = CreateTween();
		fade.TweenInterval(0.35f);
		fade.TweenProperty(holder, "scale", new Vector3(0.15f, 1.0f, 0.15f), 0.35f);
		fade.TweenCallback(Callable.From(holder.QueueFree));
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
