using Godot;

/// <summary>
/// Indicador de etapas da sequência, em losangos luminosos.
/// </summary>
public partial class PhasePips : Control
{
	public Color ActiveColor = new Color("ffb020");
	public Color InactiveColor = new Color(0.16f, 0.23f, 0.33f, 1.0f);

	private const int PipCount = 6;

	private int _step;
	private float _time;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		CustomMinimumSize = new Vector2(180.0f, 18.0f);
	}

	public void SetStep(int step)
	{
		_step = Mathf.Clamp(step, 0, PipCount);
		QueueRedraw();
	}

	public override void _Process(double delta)
	{
		_time += (float)delta;
		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 size = Size;
		if (size.X <= 8.0f || size.Y <= 4.0f)
			return;

		float spacing = size.X / PipCount;
		float radius = Mathf.Min(size.Y * 0.36f, spacing * 0.28f);

		for (int i = 0; i < PipCount; i++)
		{
			Vector2 center = new Vector2(spacing * (i + 0.5f), size.Y * 0.5f);
			bool active = i < _step;
			bool current = i == _step - 1;

			Vector2[] diamond =
			{
				center + new Vector2(0.0f, -radius),
				center + new Vector2(radius, 0.0f),
				center + new Vector2(0.0f, radius),
				center + new Vector2(-radius, 0.0f),
			};

			if (current)
			{
				float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 5.0f);
				float glowRadius = radius * (1.7f + pulse * 0.4f);

				Vector2[] glow =
				{
					center + new Vector2(0.0f, -glowRadius),
					center + new Vector2(glowRadius, 0.0f),
					center + new Vector2(0.0f, glowRadius),
					center + new Vector2(-glowRadius, 0.0f),
				};

				DrawColoredPolygon(
					glow,
					new Color(ActiveColor.R, ActiveColor.G, ActiveColor.B, 0.14f + pulse * 0.1f)
				);
			}

			Color fill = active
				? ActiveColor.Lerp(Colors.White, current ? 0.35f : 0.0f)
				: InactiveColor;

			DrawColoredPolygon(diamond, fill);

			DrawPolyline(
				new[]
				{
					diamond[0], diamond[1], diamond[2], diamond[3], diamond[0],
				},
				active
					? new Color(1.0f, 0.92f, 0.7f, 0.85f)
					: new Color(0.3f, 0.42f, 0.56f, 0.7f),
				1.0f,
				true
			);
		}
	}
}
