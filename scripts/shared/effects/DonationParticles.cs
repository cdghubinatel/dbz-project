using Godot;

/// <summary>
/// Partículas de doação: efeito visual de energia saindo do público (mãos
/// detectadas) e fluindo em direção à Genki Dama durante o carregamento.
/// Como o protocolo de pose envia apenas contagens (não posições individuais),
/// as partículas surgem em um círculo ao redor do orbe, simulando mãos ao
/// redor do público, e convergem para o núcleo.
/// </summary>
public partial class DonationParticles : Node3D
{
	[Export] public GenkiDamaController GenkiDama;

	[ExportGroup("Emissão")]
	[Export] public float MaxEmissionRate = 30.0f; // partículas por segundo por pessoa
	[Export] public float MinEmissionRate = 2.0f;
	[Export] public float OrbitRadius = 3.0f; // raio do círculo de "mãos do público"
	[Export] public float OrbitHeight = 0.5f; // altura do círculo

	[ExportGroup("Movimento")]
	[Export] public float Lifetime = 1.2f; // tempo de vida de cada partícula
	[Export] public float Size = 0.08f; // tamanho das partículas

	[ExportGroup("Cores")]
	[Export] public Color StartColor = new Color("54d9ff"); // ciano claro
	[Export] public Color EndColor = new Color("f4fdff"); // branco brilhante

	private float _lastRaisedCount = 0.0f;
	private float _emissionTimer = 0.0f;
	private bool _emitting;

	public override void _Ready()
	{
		if (GenkiDama == null)
		{
			GenkiDama = GetNodeOrNull<GenkiDamaController>("..");
			if (GenkiDama == null)
			{
				GenkiDama = GetTree().Root.FindChild("GenkiDama", true, false) as GenkiDamaController;
			}
		}
	}

	public override void _Process(double delta)
	{
		if (!_emitting || GenkiDama == null)
			return;

		float raised = GenkiDama.GetEnergy() > 0.01f ? _lastRaisedCount : 0.0f;

		// Atualizar taxa de emissão baseada no número de pessoas doando
		float t = Mathf.Clamp(raised / 8.0f, 0.0f, 1.0f);
		float targetRate = Mathf.Lerp(MinEmissionRate, MaxEmissionRate, t);
		float emissionDelta = targetRate * (float)delta;

		// Emitir partículas individualmente (contínuo)
		_emissionTimer += emissionDelta;
		while (_emissionTimer >= 1.0f)
		{
			EmitOneParticle();
			_emissionTimer -= 1.0f;
		}
	}

	/// <summary>
	/// Chama quando a contagem de mãos levantadas muda.
	/// </summary>
	public void OnRaisedCountChanged(int raisedCount)
	{
		_lastRaisedCount = raisedCount;
		_emitting = raisedCount > 0;
	}

	private void EmitOneParticle()
	{
		if (GenkiDama == null)
			return;

		// Posição inicial: círculo ao redor do orbe (simulando mãos do público)
		float angle = (float)GD.RandRange(0.0, Mathf.Tau);
		float radius = OrbitRadius + (float)GD.RandRange(-0.5f, 0.5f);
		Vector3 startPos =
			GenkiDama.GlobalPosition +
			new Vector3(Mathf.Cos(angle) * radius, OrbitHeight + (float)GD.RandRange(-0.3f, 0.3f), Mathf.Sin(angle) * radius);

		// Criar um nó temporário para a partícula
		var particle = new Node3D
		{
			GlobalPosition = startPos,
			Name = "DonationParticle"
		};

		var mesh = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = Size },
			Scale = new Vector3(1.0f, 1.0f, 1.0f),
		};

		// Material emissivo simples
		var mat = new StandardMaterial3D
		{
			AlbedoColor = StartColor,
			EmissionEnabled = true,
			Emission = StartColor,
			EmissionEnergyMultiplier = 4.0f,
			ShadingMode = StandardMaterial3D.ShadingModeEnum.Unshaded,
		};
		mesh.MaterialOverride = mat;

		particle.AddChild(mesh);
		AddChild(particle);

		// Tween: mover em direção ao orbe e desaparecer
		var travelTime = (float)GD.RandRange(0.6f, 1.0f);
		var tween = CreateTween();
		tween.TweenProperty(particle, "GlobalPosition", GenkiDama.GlobalPosition + Vector3.Up * 0.2f, travelTime)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.Out);
		tween.TweenProperty(mesh, "Modulate", new Color(1.0f, 1.0f, 1.0f, 0.0f), Lifetime)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.In);
		tween.TweenProperty(mesh, "Scale", Vector3.Zero, Lifetime * 0.5f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.In);
		tween.TweenCallback(Callable.From(() => particle.QueueFree()));
	}
}
