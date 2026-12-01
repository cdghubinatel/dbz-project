using Godot;

/// <summary>
/// Barra de ki segmentada, com preenchimento em gradiente, brilho,
/// varredura de luz e pulso quando a energia sobe.
/// </summary>
public partial class KiBar : Control
{
	public Color LowColor = new Color("47d7ff");
	public Color MidColor = new Color("c9f6ff");
	public Color HighColor = new Color("fff0b8");
	public Color EmptyColor = new Color(0.045f, 0.075f, 0.115f, 0.98f);

	public float ReadyThreshold = 0.995f;

	private static readonly float[] Milestones = { 0.25f, 0.5f, 0.75f };

	private float _target;
	private float _display;
	private float _pulse;
	private float _time;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		CustomMinimumSize = new Vector2(120.0f, 26.0f);
	}

	public void SetValue(float value)
	{
		_target = Mathf.Clamp(value, 0.0f, 1.0f);
	}

	public void Pulse(float amount = 1.0f)
	{
		_pulse = Mathf.Max(_pulse, Mathf.Clamp(amount, 0.0f, 1.0f));
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		_display = Mathf.Lerp(_display, _target, 1.0f - Mathf.Exp(-10.0f * dt));
		if (Mathf.Abs(_display - _target) < 0.0005f)
			_display = _target;

		_pulse = Mathf.MoveToward(_pulse, 0.0f, dt * 2.2f);
		_time += dt;

		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 size = Size;
		if (size.X <= 4.0f || size.Y <= 4.0f)
			return;

		float energy = Mathf.Clamp(_display, 0.0f, 1.0f);
		Color edge = ColorAt(energy);

		// Halo externo que cresce com a energia.
		if (energy > 0.001f)
		{
			for (int layer = 4; layer >= 1; layer--)
			{
				float grow = layer * 3.0f;
				float alpha = 0.014f + 0.012f * layer + _pulse * 0.02f;
				DrawRect(
					new Rect2(-grow * 0.5f, -grow, size.X + grow, size.Y + grow * 2.0f),
					new Color(edge.R, edge.G, edge.B, alpha)
				);
			}
		}

		DrawRect(new Rect2(Vector2.Zero, size), new Color(0.015f, 0.028f, 0.05f, 0.96f));

		Rect2 inner = new Rect2(3.0f, 3.0f, size.X - 6.0f, size.Y - 6.0f);
		DrawRect(inner, EmptyColor);

		float fillWidth = inner.Size.X * energy;

		if (fillWidth > 0.5f)
		{
			const int slices = 32;

			for (int i = 0; i < slices; i++)
			{
				float t0 = (float)i / slices;
				float t1 = (float)(i + 1) / slices;
				float x0 = inner.Position.X + inner.Size.X * t0;
				float x1 = inner.Position.X + inner.Size.X * t1;

				if (x0 >= inner.Position.X + fillWidth)
					break;

				x1 = Mathf.Min(x1, inner.Position.X + fillWidth);

				DrawRect(
					new Rect2(x0, inner.Position.Y, x1 - x0 + 0.6f, inner.Size.Y),
					ColorAt(t0 + 0.5f / slices)
				);
			}

			// Linha de luz no topo do preenchimento.
			DrawRect(
				new Rect2(inner.Position.X, inner.Position.Y, fillWidth, 2.0f),
				new Color(1.0f, 1.0f, 1.0f, 0.35f)
			);

			// Varredura de brilho.
			float band = Mathf.PosMod(_time * 0.24f, 1.0f) * (inner.Size.X + 120.0f) - 80.0f;
			float bandWidth = 46.0f;
			float shineStart = Mathf.Max(inner.Position.X + band, inner.Position.X);
			float shineEnd = Mathf.Min(inner.Position.X + band + bandWidth, inner.Position.X + fillWidth);

			if (shineEnd > shineStart)
			{
				float sliceWidth = (shineEnd - shineStart) / 5.0f;

				for (int i = 0; i < 5; i++)
				{
					float alpha = 0.03f + 0.045f * (1.0f - Mathf.Abs(i - 2.0f) / 2.0f);
					DrawRect(
						new Rect2(shineStart + i * sliceWidth, inner.Position.Y, sliceWidth, inner.Size.Y),
						new Color(1.0f, 1.0f, 1.0f, alpha)
					);
				}
			}

			// Ponta energizada.
			float tipX = inner.Position.X + fillWidth;
			float tipY = inner.Position.Y + inner.Size.Y * 0.5f;

			DrawCircle(
				new Vector2(tipX, tipY),
				5.0f + _pulse * 6.0f,
				new Color(1.0f, 1.0f, 0.9f, 0.16f + _pulse * 0.2f)
			);

			DrawCircle(
				new Vector2(tipX, tipY),
				2.2f + _pulse * 2.4f,
				new Color(1.0f, 1.0f, 1.0f, 0.95f)
			);
		}

		// Divisórias das células.
		const int cells = 24;

		for (int i = 1; i < cells; i++)
		{
			float x = inner.Position.X + inner.Size.X * i / cells;
			DrawLine(
				new Vector2(x, inner.Position.Y),
				new Vector2(x, inner.Position.Y + inner.Size.Y),
				new Color(0.0f, 0.0f, 0.0f, 0.32f),
				1.0f
			);
		}

		// Marcadores de 25 / 50 / 75%.
		foreach (float milestone in Milestones)
		{
			float x = inner.Position.X + inner.Size.X * milestone;
			Color color = milestone <= energy
				? new Color(1.0f, 1.0f, 1.0f, 0.55f)
				: new Color(1.0f, 1.0f, 1.0f, 0.12f);

			DrawLine(
				new Vector2(x, inner.Position.Y - 1.0f),
				new Vector2(x, inner.Position.Y + inner.Size.Y + 1.0f),
				color,
				1.0f
			);
		}

		// Pulso branco quando a barra está cheia.
		if (energy >= ReadyThreshold)
		{
			float alpha = 0.05f + 0.05f * (0.5f + 0.5f * Mathf.Sin(_time * 6.0f));
			DrawRect(inner, new Color(1.0f, 1.0f, 1.0f, alpha));
		}

		DrawRect(
			new Rect2(Vector2.Zero, size),
			new Color(edge.R, edge.G, edge.B, 0.55f),
			false,
			1.5f
		);

		// Pequenos encaixes nos cantos, como um medidor de scouter.
		DrawLine(new Vector2(0.0f, 0.0f), new Vector2(9.0f, 0.0f), ColorAt(0.5f), 2.0f);
		DrawLine(new Vector2(size.X - 9.0f, size.Y), new Vector2(size.X, size.Y), ColorAt(0.5f), 2.0f);
	}

	private Color ColorAt(float t)
	{
		t = Mathf.Clamp(t, 0.0f, 1.0f);

		if (t < 0.55f)
			return LowColor.Lerp(MidColor, t / 0.55f);

		return MidColor.Lerp(HighColor, (t - 0.55f) / 0.45f);
	}
}
