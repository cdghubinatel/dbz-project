using Godot;

/// <summary>
/// Feixe de Kamehameha: cilindro emissivo esticado entre a origem e o alvo,
/// com fade rápido. Sem física; o dano é decidido pelas regras.
/// </summary>
public partial class KamehamehaBeam : Node3D
{
	public void Fire(Vector3 from, Vector3 to, float charge, Color? color = null)
	{
		Vector3 direction = to - from;
		float length = direction.Length();

		if (length < 0.01f)
			return;

		float radius = 0.14f + 0.36f * Mathf.Clamp(charge, 0.0f, 1.0f);

		CylinderMesh mesh = new()
		{
			TopRadius = radius,
			BottomRadius = radius * 0.8f,
			Height = 1.0f,
			RadialSegments = 16,
			Rings = 2,
		};

		Color tint = color ?? new Color(0.40f, 0.85f, 1.0f);

		StandardMaterial3D material = new()
		{
			AlbedoColor = tint,
			EmissionEnabled = true,
			Emission = tint,
			EmissionEnergyMultiplier = 3.0f,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		};

		MeshInstance3D beam = new()
		{
			Name = "Beam",
			Mesh = mesh,
			MaterialOverride = material,
		};

		AddChild(beam);

		Basis basis = new(new Quaternion(Vector3.Up, direction.Normalized()));
		beam.GlobalTransform = new Transform3D(
			basis.Scaled(new Vector3(1.0f, length, 1.0f)),
			from + direction * 0.5f
		);

		CpuParticles3D sparks = new()
		{
			Name = "Sparks",
			Amount = 48,
			Lifetime = 0.5,
			EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
			EmissionSphereRadius = radius,
			Direction = Vector3.Up,
			Spread = 180.0f,
			InitialVelocityMin = 0.4f,
			InitialVelocityMax = 1.6f,
			Gravity = Vector3.Zero,
			Mesh = new SphereMesh { Radius = 0.03f, Height = 0.06f },
			Color = tint,
			Emitting = true,
		};

		beam.AddChild(sparks);

		OmniLight3D light = new()
		{
			Name = "BeamLight",
			LightColor = tint,
			LightEnergy = 2.5f,
			OmniRange = 6.0f,
		};

		beam.AddChild(light);

		SphereMesh muzzleMesh = new() { Radius = radius * 1.2f, Height = radius * 2.4f };
		MeshInstance3D muzzle = new()
		{
			Name = "Muzzle",
			Mesh = muzzleMesh,
			MaterialOverride = material,
		};

		muzzle.Scale = Vector3.One * 0.05f;
		beam.AddChild(muzzle);

		Tween flash = CreateTween();
		flash.TweenProperty(muzzle, "scale", Vector3.One * 1.6f, 0.1f);
		flash.TweenProperty(muzzle, "scale", Vector3.Zero, 0.25f);

		Tween tween = CreateTween();
		tween.TweenProperty(beam, "scale", new Vector3(0.2f, length, 0.2f), 0.5f);
		tween.TweenInterval(0.3f);
		tween.TweenCallback(Callable.From(beam.QueueFree));
	}
}
