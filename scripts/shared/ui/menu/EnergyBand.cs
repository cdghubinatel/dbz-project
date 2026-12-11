using Godot;

/// <summary>
/// Fitas de energia do Kamehameha atrás dos painéis do Duelo. O desenho é
/// inclinado e ondula lentamente; com ReduceMotion a fase fica congelada.
/// </summary>
public partial class EnergyBand : Control
{
	public Color Accent = new Color("ff7a1a");
	public Color Secondary = new Color("54d9ff");
	public bool ReduceMotion;

	private const int Segments = 32;
	private readonly Vector2[] _points = new Vector2[Segments + 1];
	private float _time;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Resized += QueueRedraw;
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		if (!ReduceMotion)
			_time += (float)delta;

		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 size = Size;

		if (size.X <= 40.0f || size.Y <= 40.0f)
			return;

		DrawSetTransform(size * 0.5f, Mathf.DegToRad(-8.0f));

		float width = size.X * 1.3f;
		float amplitude = size.Y * 0.032f;

		for (int ribbon = 0; ribbon < 4; ribbon++)
		{
			float baseY = (ribbon - 1.5f) * size.Y * 0.085f;
			float phase = ribbon * 0.9f + _time * 0.55f;

			for (int i = 0; i <= Segments; i++)
			{
				float t = (float)i / Segments;
				float x = (t - 0.5f) * width;
				float y =
					baseY
					+ Mathf.Sin(t * Mathf.Tau * 1.35f + phase) * amplitude
					+ Mathf.Sin(t * Mathf.Tau * 0.55f - phase * 0.6f) * amplitude * 0.4f;

				_points[i] = new Vector2(x, y);
			}

			Color halo = ribbon % 2 == 0 ? Accent : Secondary;
			float haloAlpha = 0.05f + ribbon * 0.014f;
			float coreAlpha = 0.25f + ribbon * 0.06f;

			DrawPolyline(
				_points,
				new Color(halo.R, halo.G, halo.B, haloAlpha),
				22.0f - ribbon * 3.0f,
				true
			);

			DrawPolyline(
				_points,
				new Color(0.82f, 0.95f, 1.0f, coreAlpha),
				4.0f + (ribbon % 2) * 1.2f,
				true
			);
		}

		DrawSetTransform(Vector2.Zero, 0.0f);
	}
}
