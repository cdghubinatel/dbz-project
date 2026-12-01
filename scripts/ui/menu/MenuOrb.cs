using Godot;

/// <summary>
/// Genki Dama animada do menu: núcleo em gradiente, aura pulsante,
/// anéis de energia, raios e partículas orbitando o orbe.
/// Implementação CPU via _Draw() (fallback estável).
/// </summary>
public partial class MenuOrb : Control
{
	public Color CoreColor = new Color("f4fdff");
	public Color MidColor = new Color("72e6ff");
	public Color EdgeColor = new Color("147dff");
	public Color AuraColor = new Color("ffb020");
	public Color ArcColor = new Color("9beaff");

	public bool ReduceMotion;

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

		if (size.X <= 20.0f || size.Y <= 20.0f)
			return;

		Vector2 center = size * 0.5f;
		float radius = Mathf.Min(size.X, size.Y) * 0.245f;
		float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 1.55f);
		float flare = 0.5f + 0.5f * Mathf.Sin(_time * 0.7f + 1.2f);

		// Aura externa em camadas: o brilho respira junto com a energia.
		for (int layer = 14; layer >= 1; layer--)
		{
			float spread = 1.0f + layer * 0.105f + pulse * 0.035f;
			float alpha = 0.006f + 0.0065f * (14 - layer);

			DrawCircle(
				center,
				radius * spread,
				new Color(AuraColor.R, AuraColor.G, AuraColor.B, alpha)
			);
		}

		DrawCircle(
			center,
			radius * (1.9f + pulse * 0.08f),
			new Color(CyanTint(AuraColor).R, CyanTint(AuraColor).G, CyanTint(AuraColor).B, 0.018f)
		);

		// Raios de energia saindo do núcleo.
		if (!ReduceMotion)
			DrawLightning(center, radius, pulse);

		// Halo frio próximo da superfície.
		for (int layer = 5; layer >= 1; layer--)
		{
			float spread = 1.0f + layer * 0.055f;
			DrawCircle(
				center,
				radius * spread,
				new Color(ArcColor.R, ArcColor.G, ArcColor.B, 0.018f + (5 - layer) * 0.009f)
			);
		}

		// Anéis elípticos, como as faixas de uma Genki Dama em formação.
		DrawEllipse(
			center,
			radius * (1.85f + pulse * 0.05f),
			radius * 0.46f,
			-0.28f + Mathf.Sin(_time * 0.35f) * 0.05f,
			new Color(ArcColor.R, ArcColor.G, ArcColor.B, 0.32f),
			1.8f
		);

		DrawEllipse(
			center,
			radius * (1.55f + pulse * 0.04f),
			radius * 0.33f,
			0.55f + Mathf.Sin(_time * 0.29f + 1.7f) * 0.06f,
			new Color(ArcColor.R, ArcColor.G, ArcColor.B, 0.18f),
			1.2f
		);

		DrawEllipse(
			center,
			radius * (2.2f + flare * 0.08f),
			radius * 0.18f,
			-0.1f,
			new Color(1.0f, 0.86f, 0.5f, 0.12f),
			1.0f
		);

		// Arcos girando ao redor da esfera.
		if (!ReduceMotion)
		{
			for (int i = 0; i < 4; i++)
			{
				float speed = 0.32f - i * 0.05f;
				float start = _time * speed + i * 1.45f;
				float length = 0.75f + i * 0.25f;
				float spread = radius * (1.3f + i * 0.16f);

				DrawArc(
					center,
					spread,
					start,
					start + length,
					48,
					new Color(ArcColor.R, ArcColor.G, ArcColor.B, 0.26f - i * 0.035f),
					2.0f - i * 0.25f,
					true
				);
			}
		}

		// Partículas orbitando.
		if (!ReduceMotion)
		{
			for (int i = 0; i < 34; i++)
			{
				float orbit = _time * (0.22f + (i % 6) * 0.055f) + i * 2.39996f;
				float distance = radius * (1.18f + (i % 9) * 0.1f);
				float wobble = Mathf.Sin(_time * 1.8f + i * 1.31f) * radius * 0.12f;
				Vector2 point = center + new Vector2(
					Mathf.Cos(orbit) * distance,
					Mathf.Sin(orbit) * distance * 0.52f + wobble
				);

				float twinkle = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(_time * 4.0f + i * 2.1f));
				Color particle = i % 4 == 0
					? new Color(1.0f, 0.84f, 0.42f, 0.72f * twinkle)
					: new Color(ArcColor.R, ArcColor.G, ArcColor.B, 0.66f * twinkle);

				DrawCircle(point, 1.0f + (i % 3) * 0.7f, particle);
			}
		}

		// Núcleo em gradiente radial.
		const int slices = 46;

		for (int i = slices; i >= 1; i--)
		{
			float t = (float)i / slices;
			float ringRadius = radius * t;
			Color color = EdgeColor.Lerp(MidColor, Mathf.Pow(1.0f - t, 0.55f));
			color = color.Lerp(CoreColor, Mathf.Pow(1.0f - t, 3.2f));
			DrawCircle(center, ringRadius, color);
		}

		// Brilho interno e reflexo.
		DrawCircle(
			center + new Vector2(-radius * 0.18f, -radius * 0.22f),
			radius * 0.43f,
			new Color(1.0f, 1.0f, 1.0f, 0.46f + flare * 0.1f)
		);

		DrawCircle(
			center + new Vector2(-radius * 0.28f, -radius * 0.33f),
			radius * 0.16f,
			new Color(1.0f, 1.0f, 1.0f, 0.9f)
		);

		// Anel de choque no centro da esfera.
		DrawArc(
			center,
			radius * (0.72f + pulse * 0.04f),
			0.0f,
			Mathf.Tau,
			64,
			new Color(1.0f, 1.0f, 1.0f, 0.1f + pulse * 0.08f),
			1.2f,
			true
		);

		// Linhas de velocidade ocasionais ao redor do orbe.
		if (!ReduceMotion)
		{
			for (int i = 0; i < 9; i++)
			{
				float angle = i * 0.697f + 0.2f;
				float inner = radius * (1.5f + (i % 4) * 0.2f + flare * 0.12f);
				float outer = inner + radius * (0.22f + (i % 3) * 0.1f);

				Vector2 from = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * inner;
				Vector2 to = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * outer;

				DrawLine(
					from,
					to,
					new Color(ArcColor.R, ArcColor.G, ArcColor.B, 0.07f + 0.06f * flare),
					1.0f,
					true
				);
			}
		}
	}

	private void DrawLightning(Vector2 center, float radius, float pulse)
	{
		for (int bolt = 0; bolt < 10; bolt++)
		{
			float baseAngle = bolt / 10.0f * Mathf.Tau + Mathf.Sin(_time * 0.45f + bolt) * 0.12f;
			int segments = 6;
			Vector2[] points = new Vector2[segments + 1];

			for (int segment = 0; segment <= segments; segment++)
			{
				float t = (float)segment / segments;
				float distance = radius * (1.02f + t * (0.48f + 0.22f * Mathf.Sin(_time * 2.1f + bolt * 1.8f)));
				float jitter = Mathf.Sin(_time * 9.0f + bolt * 5.3f + segment * 4.7f) * radius * 0.035f;
				Vector2 direction = new Vector2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle));
				Vector2 normal = new Vector2(-direction.Y, direction.X);
				points[segment] = center + direction * distance + normal * jitter;
			}

			DrawPolyline(
				points,
				new Color(ArcColor.R, ArcColor.G, ArcColor.B, 0.12f + pulse * 0.09f),
				3.0f,
				true
			);

			DrawPolyline(
				points,
				new Color(1.0f, 1.0f, 1.0f, 0.45f + pulse * 0.25f),
				1.1f,
				true
			);
		}
	}

	private void DrawEllipse(
		Vector2 center,
		float radiusX,
		float radiusY,
		float rotation,
		Color color,
		float width
	)
	{
		const int segments = 72;
		Vector2[] points = new Vector2[segments + 1];
		float cos = Mathf.Cos(rotation);
		float sin = Mathf.Sin(rotation);

		for (int i = 0; i <= segments; i++)
		{
			float angle = (float)i / segments * Mathf.Tau;
			float x = Mathf.Cos(angle) * radiusX;
			float y = Mathf.Sin(angle) * radiusY;
			points[i] = center + new Vector2(x * cos - y * sin, x * sin + y * cos);
		}

		DrawPolyline(points, color, width, true);
	}

	private static Color CyanTint(Color color)
	{
		return color.Lerp(new Color("54d9ff"), 0.35f);
	}
}
