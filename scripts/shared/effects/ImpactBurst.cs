using Godot;

/// <summary>Explosão branca-azulada usada no impacto da Genki Dama.</summary>
public partial class ImpactBurst : Node3D
{
	[Export]
	public GpuParticles3D Particles;

	[Export]
	public OmniLight3D Flash;

	[Export]
	public float FlashEnergy = 14.0f;

	[Export]
	public float FlashDuration = 0.9f;

	public override void _Ready()
	{
		if (Particles == null)
			Particles = GetNodeOrNull<GpuParticles3D>("Particles");
		if (Flash == null)
			Flash = GetNodeOrNull<OmniLight3D>("Flash");

		HideBurst();
	}

	public void Play(Vector3 position)
	{
		GlobalPosition = position;

		if (Particles != null)
		{
			Particles.Restart();
			Particles.Emitting = true;
		}

		if (Flash != null)
		{
			Flash.LightEnergy = FlashEnergy;

			var tween = CreateTween();
			tween.TweenProperty(Flash, "light_energy", 0.0f, FlashDuration)
				.SetTrans(Tween.TransitionType.Quad)
				.SetEase(Tween.EaseType.Out);
		}
	}

	public void HideBurst()
	{
		if (Particles != null)
			Particles.Emitting = false;

		if (Flash != null)
			Flash.LightEnergy = 0.0f;
	}
}
