using Godot;

/// <summary>
/// Fileira das sete Esferas do Dragão. Cada esfera acende conforme a
/// Genki Dama recebe energia, com brilho e estrelas desenhados em tempo real.
/// </summary>
public partial class DragonBallRow : Control
{
	public Color BallColor = new Color("ff9418");
	public Color BallHigh = new Color("ffd35c");
	public Color StarColor = new Color("b0200f");
	public Color OffColor = new Color(0.085f, 0.125f, 0.19f, 0.96f);
	public Color OffStar = new Color(0.22f, 0.3f, 0.42f, 1.0f);
	public Color OutlineColor = new Color(1.0f, 0.78f, 0.35f, 0.6f);

	private static readonly Vector2[][] StarPatterns =
	{
		new[] { Vector2.Zero },
		new[] { new Vector2(-0.32f, 0.0f), new Vector2(0.32f, 0.0f) },
		new[] { new Vector2(-0.34f, -0.18f), new Vector2(0.34f, -0.18f), new Vector2(0.0f, 0.34f) },
		new[]
		{
			new Vector2(-0.3f, -0.3f), new Vector2(0.3f, -0.3f),
			new Vector2(-0.3f, 0.3f), new Vector2(0.3f, 0.3f),
		},
		new[]
		{
			new Vector2(-0.38f, -0.38f), new Vector2(0.38f, -0.38f), Vector2.Zero,
			new Vector2(-0.38f, 0.38f), new Vector2(0.38f, 0.38f),
		},
		new[]
		{
			new Vector2(-0.38f, -0.3f), new Vector2(0.0f, -0.3f), new Vector2(0.38f, -0.3f),
			new Vector2(-0.38f, 0.3f), new Vector2(0.0f, 0.3f), new Vector2(0.38f, 0.3f),
		},
		new[]
		{
			Vector2.Zero,
			new Vector2(-0.42f, -0.22f), new Vector2(0.42f, -0.22f),
			new Vector2(-0.42f, 0.22f), new Vector2(0.42f, 0.22f),
			new Vector2(-0.2f, 0.46f), new Vector2(0.2f, 0.46f),
		},
	};

	private readonly float[] _pop = new float[7];
	private float _target;
	private float _shown;
	private int _lit;
	private float _time;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		CustomMinimumSize = new Vector2(200.0f, 40.0f);
	}

	public void SetProgress(float value)
	{
		_target = Mathf.Clamp(value, 0.0f, 1.0f);
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		_shown = Mathf.Lerp(_shown, _target, 1.0f - Mathf.Exp(-8.0f * dt));
		if (Mathf.Abs(_shown - _target) < 0.002f)
			_shown = _target;

		int lit = Mathf.FloorToInt(_shown * 7.0f + 0.0001f);

		if (lit > _lit)
		{
			for (int i = _lit; i < lit; i++)
				_pop[i] = 1.0f;
		}

		_lit = lit;

		for (int i = 0; i < 7; i++)
			_pop[i] = Mathf.MoveToward(_pop[i], 0.0f, dt * 2.0f);

		_time += dt;
		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 size = Size;
		if (size.X <= 8.0f || size.Y <= 8.0f)
			return;

		float spacing = size.X / 7.0f;
		float radius = Mathf.Min(size.Y * 0.38f, spacing * 0.34f);

		// Linha de conexão entre as esferas.
		float centerY = size.Y * 0.5f;
		DrawLine(
			new Vector2(spacing * 0.5f, centerY),
			new Vector2(spacing * 6.5f, centerY),
			new Color(1.0f, 0.75f, 0.3f, 0.12f),
			1.0f
		);

		for (int i = 0; i < 7; i++)
		{
			bool lit = i < _lit;
			float bob = Mathf.Sin(_time * 1.8f + i * 0.9f) * 1.1f;
			Vector2 center = new Vector2(spacing * (i + 0.5f), centerY + bob);
			float scale = 1.0f + _pop[i] * 0.34f;

			if (lit)
			{
				for (int glow = 3; glow >= 1; glow--)
				{
					DrawCircle(
						center,
						radius * (1.0f + glow * 0.5f) * scale,
						new Color(BallColor.R, BallColor.G, BallColor.B, 0.025f + 0.022f * glow)
					);
				}
			}

			DrawCircle(center, radius * scale, lit ? BallColor : OffColor);

			if (lit)
			{
				DrawCircle(
					center + new Vector2(-radius * 0.2f, -radius * 0.24f),
					radius * 0.58f * scale,
					new Color(BallHigh.R, BallHigh.G, BallHigh.B, 0.9f)
				);

				DrawCircle(
					center + new Vector2(-radius * 0.34f, -radius * 0.4f),
					radius * 0.2f * scale,
					new Color(1.0f, 0.98f, 0.85f, 0.45f)
				);
			}

			DrawArc(
				center,
				radius * scale,
				0.0f,
				Mathf.Tau,
				32,
				lit ? OutlineColor : new Color(0.22f, 0.31f, 0.44f, 0.7f),
				1.4f,
				true
			);

			Vector2[] pattern = StarPatterns[i];

			foreach (Vector2 star in pattern)
			{
				DrawCircle(
					center + star * radius * 0.6f * scale,
					radius * 0.125f * scale,
					lit ? StarColor : OffStar
				);
			}

			if (lit)
			{
				float twinkle = 0.5f + 0.5f * Mathf.Sin(_time * 3.1f + i * 1.7f);
				DrawCircle(
					center + new Vector2(-radius * 0.36f, -radius * 0.42f),
					radius * 0.11f * scale * twinkle,
					new Color(1.0f, 1.0f, 1.0f, 0.8f * twinkle)
				);
			}
		}
	}
}
