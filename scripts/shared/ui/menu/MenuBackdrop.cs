using Godot;

/// <summary>
/// Atmosfera do menu: gradientes para leitura, grade de scouter,
/// linhas de velocidade, brasas de ki e cantoneiras de interface.
/// </summary>
public partial class MenuBackdrop : Control
{
	private static readonly Color Deep = new Color(0.006f, 0.016f, 0.042f);
	private static readonly Color Cyan = new Color("54d9ff");
	private static readonly Color Gold = new Color("ffb020");

	public bool ReduceMotion;
	public bool ShowGlow = true;
	public Vector2 GlowCenter = new Vector2(0.775f, 0.48f);
	public Color GlowTint = new Color("ffb020");
	public float GlowStrength = 1.0f;

	private float _time;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		Resized += QueueRedraw;
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		_time += (float)delta;
		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 size = Size;

		if (size.X <= 40.0f || size.Y <= 40.0f)
			return;

		DrawLeftGradient(size);
		DrawVerticalGradients(size);
		DrawBackdropGlow(size);
		DrawScouterGrid(size);

		if (!ReduceMotion)
			DrawSpeedLines(size);

		DrawScanLines(size);

		if (!ReduceMotion)
			DrawEmbers(size);

		DrawFrame(size);
	}

	private void DrawLeftGradient(Vector2 size)
	{
		const int strips = 76;
		float width = size.X * 0.72f;

		for (int i = 0; i < strips; i++)
		{
			float t = (float)i / strips;
			float alpha = Mathf.Lerp(0.9f, 0.0f, Mathf.Pow(t, 0.7f));

			DrawRect(
				new Rect2(
					width * t,
					0.0f,
					width / strips + 1.0f,
					size.Y
				),
				new Color(Deep.R, Deep.G, Deep.B, alpha)
			);
		}
	}

	private void DrawVerticalGradients(Vector2 size)
	{
		const int strips = 56;
		float topHeight = size.Y * 0.46f;
		float bottomHeight = size.Y * 0.36f;

		for (int i = 0; i < strips; i++)
		{
			float t = (float)i / strips;

			DrawRect(
				new Rect2(
					0.0f,
					topHeight * t,
					size.X,
					topHeight / strips + 1.0f
				),
				new Color(Deep.R, Deep.G, Deep.B, Mathf.Lerp(0.7f, 0.0f, t))
			);

			DrawRect(
				new Rect2(
					0.0f,
					size.Y - bottomHeight * (1.0f - t),
					size.X,
					bottomHeight / strips + 1.0f
				),
				new Color(Deep.R, Deep.G, Deep.B, Mathf.Lerp(0.0f, 0.78f, t))
			);
		}
	}

	private void DrawBackdropGlow(Vector2 size)
	{
		if (!ShowGlow)
			return;

		Vector2 orbCenter = new Vector2(size.X * GlowCenter.X, size.Y * GlowCenter.Y);
		float baseRadius = Mathf.Min(size.X, size.Y) * 0.2f;

		for (int layer = 10; layer >= 1; layer--)
		{
			float radius = baseRadius * (1.0f + layer * 0.32f);

			DrawCircle(
				orbCenter,
				radius,
				new Color(
					0.08f,
					0.35f,
					0.62f,
					(0.008f + (10 - layer) * 0.0018f) * GlowStrength
				)
			);
		}

		float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 1.2f);

		for (int layer = 4; layer >= 1; layer--)
		{
			DrawCircle(
				orbCenter,
				baseRadius * (1.1f + layer * 0.5f + pulse * 0.04f),
				new Color(
					GlowTint.R,
					GlowTint.G,
					GlowTint.B,
					(0.004f + (4 - layer) * 0.003f) * GlowStrength
				)
			);
		}
	}

	private void DrawScouterGrid(Vector2 size)
	{
		float startX = size.X * 0.56f;
		float spacing = 74.0f;

		for (float x = startX; x < size.X; x += spacing)
		{
			float fade = Mathf.Clamp((x - startX) / (size.X - startX), 0.0f, 1.0f);
			DrawLine(
				new Vector2(x, 0.0f),
				new Vector2(x, size.Y),
				new Color(Cyan.R, Cyan.G, Cyan.B, 0.015f + fade * 0.02f),
				1.0f
			);
		}

		for (float y = size.Y * 0.16f; y < size.Y * 0.9f; y += spacing)
		{
			DrawLine(
				new Vector2(startX, y),
				new Vector2(size.X, y),
				new Color(Cyan.R, Cyan.G, Cyan.B, 0.016f),
				1.0f
			);
		}
	}

	private void DrawSpeedLines(Vector2 size)
	{
		for (int i = 0; i < 16; i++)
		{
			float cycle = 4.5f + (i % 5) * 1.2f;
			float progress = Mathf.PosMod(_time * (0.08f + (i % 4) * 0.018f) + i * 0.137f, 1.0f);
			float y = size.Y * (0.1f + Mathf.PosMod(i * 0.173f, 0.8f));
			float length = 70.0f + (i % 6) * 42.0f;
			float x = Mathf.Lerp(size.X * 0.5f, size.X + length, progress);
			float alpha = Mathf.Sin(progress * Mathf.Pi) * 0.09f;

			DrawLine(
				new Vector2(x, y),
				new Vector2(x + length, y - length * 0.12f),
				new Color(1.0f, 0.86f, 0.5f, alpha),
				1.0f + (i % 3) * 0.4f,
				true
			);
		}
	}

	private void DrawScanLines(Vector2 size)
	{
		for (float y = 0.0f; y < size.Y; y += 8.0f)
		{
			DrawLine(
				new Vector2(0.0f, y),
				new Vector2(size.X, y),
				new Color(0.6f, 0.86f, 1.0f, 0.012f),
				1.0f
			);
		}
	}

	private void DrawEmbers(Vector2 size)
	{
		for (int i = 0; i < 46; i++)
		{
			float seed = i * 7.31f;
			float speed = 0.012f + (i % 7) * 0.004f;
			float x = Mathf.PosMod(seed * 97.0f + Mathf.Sin(_time * 0.2f + i) * 30.0f, size.X);
			float y = Mathf.PosMod(seed * 53.0f - _time * speed * size.Y * 4.0f, size.Y);
			float twinkle = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(_time * 2.2f + i * 1.7f));
			float radius = 0.8f + (i % 4) * 0.55f;
			Color color = i % 5 == 0
				? new Color(Gold.R, Gold.G, Gold.B, 0.3f * twinkle)
				: new Color(Cyan.R, Cyan.G, Cyan.B, 0.2f * twinkle);

			DrawCircle(new Vector2(x, y), radius, color);
		}
	}

	private void DrawFrame(Vector2 size)
	{
		float margin = 26.0f;
		Color bracket = new Color(Gold.R, Gold.G, Gold.B, 0.5f);
		Color soft = new Color(1.0f, 1.0f, 1.0f, 0.09f);

		DrawLine(new Vector2(margin, margin), new Vector2(margin + 58.0f, margin), bracket, 2.0f, true);
		DrawLine(new Vector2(margin, margin), new Vector2(margin, margin + 58.0f), bracket, 2.0f, true);
		DrawLine(new Vector2(size.X - margin - 58.0f, margin), new Vector2(size.X - margin, margin), bracket, 2.0f, true);
		DrawLine(new Vector2(size.X - margin, margin), new Vector2(size.X - margin, margin + 58.0f), bracket, 2.0f, true);
		DrawLine(new Vector2(margin, size.Y - margin), new Vector2(margin + 58.0f, size.Y - margin), bracket, 2.0f, true);
		DrawLine(new Vector2(margin, size.Y - margin - 58.0f), new Vector2(margin, size.Y - margin), bracket, 2.0f, true);
		DrawLine(new Vector2(size.X - margin - 58.0f, size.Y - margin), new Vector2(size.X - margin, size.Y - margin), bracket, 2.0f, true);
		DrawLine(new Vector2(size.X - margin, size.Y - margin - 58.0f), new Vector2(size.X, size.Y - margin), bracket, 2.0f, true);

		DrawLine(
			new Vector2(margin + 70.0f, margin),
			new Vector2(size.X * 0.5f, margin),
			new Color(Gold.R, Gold.G, Gold.B, 0.14f),
			1.0f
		);

		DrawLine(
			new Vector2(size.X * 0.6f, size.Y - margin),
			new Vector2(size.X - margin - 70.0f, size.Y - margin),
			soft,
			1.0f
		);
	}
}
