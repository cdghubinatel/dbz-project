using Godot;

/// <summary>
/// Emblema procedural dos menus: orbe, onda Kamehameha, confronto, dupla,
/// treino, chave de torneio, voltar e retículo de scouter. Sem texturas.
/// </summary>
public partial class Emblem : Control
{
	public MenuEmblemKind Kind = MenuEmblemKind.System;
	public Color Accent = new Color("54d9ff");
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
		if (!ReduceMotion)
			_time += (float)delta;

		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 size = Size;

		if (size.X <= 8.0f || size.Y <= 8.0f)
			return;

		Vector2 center = size * 0.5f;
		float radius = Mathf.Min(size.X, size.Y) * 0.42f;
		float pulse = ReduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(_time * 1.4f);

		switch (Kind)
		{
			case MenuEmblemKind.GenkiDama:
				DrawGenkiDama(center, radius, pulse);
				break;
			case MenuEmblemKind.Kamehameha:
				DrawKamehameha(center, radius, pulse);
				break;
			case MenuEmblemKind.Versus:
				DrawVersus(center, radius, pulse);
				break;
			case MenuEmblemKind.Duo:
				DrawDuo(center, radius);
				break;
			case MenuEmblemKind.Training:
				DrawTraining(center, radius, pulse);
				break;
			case MenuEmblemKind.Tournament:
				DrawTournament(center, radius);
				break;
			case MenuEmblemKind.Back:
				DrawBack(center, radius);
				break;
			default:
				DrawSystem(center, radius, pulse);
				break;
		}
	}

	private void DrawGenkiDama(Vector2 center, float radius, float pulse)
	{
		for (int layer = 4; layer >= 1; layer--)
		{
			DrawCircle(
				center,
				radius * (1.05f + layer * 0.12f + pulse * 0.03f),
				new Color(Accent.R, Accent.G, Accent.B, 0.05f)
			);
		}

		DrawCircle(center, radius * 0.82f, new Color(Accent.R, Accent.G, Accent.B, 0.85f));
		DrawCircle(center, radius * 0.64f, new Color(0.38f, 0.86f, 1.0f, 0.95f));
		DrawCircle(center, radius * 0.4f, new Color(0.92f, 0.99f, 1.0f, 1.0f));

		DrawEllipse(
			center,
			radius * 1.16f,
			radius * 0.3f,
			-0.22f,
			new Color(0.75f, 0.95f, 1.0f, 0.45f),
			1.6f
		);

		DrawEllipse(
			center,
			radius * 0.98f,
			radius * 0.22f,
			0.5f,
			new Color(Accent.R, Accent.G, Accent.B, 0.55f),
			1.2f
		);

		for (int i = 0; i < 6; i++)
		{
			float angle = i / 6.0f * Mathf.Tau + 0.3f;
			Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
			Vector2 from = center + direction * radius * 1.12f;
			Vector2 to = center + direction * radius * (1.34f + pulse * 0.08f);

			DrawLine(
				from,
				to,
				new Color(0.85f, 0.97f, 1.0f, 0.55f),
				2.0f,
				true
			);
		}
	}

	private void DrawKamehameha(Vector2 center, float radius, float pulse)
	{
		Vector2[] wave =
		{
			center + new Vector2(-radius * 0.9f, -radius * 0.5f),
			center + new Vector2(radius * 0.45f, 0.0f),
			center + new Vector2(-radius * 0.9f, radius * 0.5f),
		};

		DrawPolyline(wave, new Color(Accent.R, Accent.G, Accent.B, 0.28f), radius * 0.5f, true);
		DrawPolyline(wave, new Color(0.33f, 0.84f, 1.0f, 0.9f), radius * 0.3f, true);
		DrawPolyline(wave, new Color(1.0f, 1.0f, 1.0f, 0.95f), radius * 0.11f, true);

		DrawCircle(
			center + new Vector2(-radius * 0.2f, 0.0f),
			radius * (0.18f + pulse * 0.03f),
			new Color(0.85f, 0.97f, 1.0f, 0.35f)
		);

		for (int i = 0; i < 3; i++)
		{
			float y = center.Y + (i - 1) * radius * 0.3f;

			DrawLine(
				new Vector2(center.X - radius * 1.2f, y),
				new Vector2(center.X - radius * 0.85f, y),
				new Color(0.85f, 0.97f, 1.0f, 0.45f),
				1.6f,
				true
			);
		}
	}

	private void DrawVersus(Vector2 center, float radius, float pulse)
	{
		Vector2[] left =
		{
			center + new Vector2(-radius * 0.18f, -radius * 0.52f),
			center + new Vector2(-radius * 0.82f, 0.0f),
			center + new Vector2(-radius * 0.18f, radius * 0.52f),
		};

		Vector2[] right =
		{
			center + new Vector2(radius * 0.18f, -radius * 0.52f),
			center + new Vector2(radius * 0.82f, 0.0f),
			center + new Vector2(radius * 0.18f, radius * 0.52f),
		};

		DrawPolyline(left, new Color(Accent.R, Accent.G, Accent.B, 0.95f), radius * 0.2f, true);
		DrawPolyline(right, new Color(0.33f, 0.84f, 1.0f, 0.95f), radius * 0.2f, true);

		DrawCircle(
			center,
			radius * (0.26f + pulse * 0.05f),
			new Color(1.0f, 0.95f, 0.8f, 0.45f)
		);

		DrawCircle(center, radius * 0.12f, new Color(1.0f, 1.0f, 1.0f, 0.9f));
	}

	private void DrawDuo(Vector2 center, float radius)
	{
		Vector2 left = center + new Vector2(-radius * 0.38f, 0.0f);
		Vector2 right = center + new Vector2(radius * 0.38f, 0.0f);

		DrawLine(left, right, new Color(0.75f, 0.95f, 1.0f, 0.4f), 2.0f, true);
		DrawCircle(left, radius * 0.3f, new Color(Accent.R, Accent.G, Accent.B, 0.9f));
		DrawCircle(right, radius * 0.3f, new Color(0.33f, 0.84f, 1.0f, 0.9f));
		DrawArc(left, radius * 0.3f, 0.0f, Mathf.Tau, 32, new Color(1.0f, 1.0f, 1.0f, 0.6f), 1.2f, true);
		DrawArc(right, radius * 0.3f, 0.0f, Mathf.Tau, 32, new Color(1.0f, 1.0f, 1.0f, 0.6f), 1.2f, true);
	}

	private void DrawTraining(Vector2 center, float radius, float pulse)
	{
		DrawArc(center, radius * 0.85f, 0.0f, Mathf.Tau, 48, new Color(Accent.R, Accent.G, Accent.B, 0.45f), 1.4f, true);
		DrawArc(center, radius * 0.55f, 0.0f, Mathf.Tau, 40, new Color(Accent.R, Accent.G, Accent.B, 0.7f), 1.6f, true);
		DrawArc(center, radius * 0.28f, 0.0f, Mathf.Tau, 32, new Color(1.0f, 1.0f, 1.0f, 0.8f), 1.4f, true);

		DrawCircle(center, radius * (0.08f + pulse * 0.02f), new Color(1.0f, 1.0f, 1.0f, 0.95f));

		for (int i = 0; i < 4; i++)
		{
			float angle = i * Mathf.Pi * 0.5f;
			Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

			DrawLine(
				center + direction * radius * 0.92f,
				center + direction * radius * 1.16f,
				new Color(Accent.R, Accent.G, Accent.B, 0.8f),
				2.0f,
				true
			);
		}
	}

	private void DrawTournament(Vector2 center, float radius)
	{
		float[] leftY = { -0.5f, -0.17f, 0.17f, 0.5f };
		float[] midY = { -0.33f, 0.33f };

		for (int i = 0; i < leftY.Length; i++)
		{
			float y = center.Y + leftY[i] * radius;
			DrawCircle(new Vector2(center.X - radius * 0.78f, y), radius * 0.07f, Accent);
		}

		for (int i = 0; i < midY.Length; i++)
		{
			float y = center.Y + midY[i] * radius;
			Vector2 node = new Vector2(center.X, y);

			DrawCircle(node, radius * 0.075f, new Color(0.75f, 0.95f, 1.0f, 0.95f));
			DrawLine(
				new Vector2(center.X - radius * 0.78f, center.Y + leftY[i * 2] * radius),
				new Vector2(center.X - radius * 0.42f, y),
				new Color(Accent.R, Accent.G, Accent.B, 0.55f),
				1.4f,
				true
			);
			DrawLine(
				new Vector2(center.X - radius * 0.78f, center.Y + leftY[i * 2 + 1] * radius),
				new Vector2(center.X - radius * 0.42f, y),
				new Color(Accent.R, Accent.G, Accent.B, 0.55f),
				1.4f,
				true
			);
			DrawLine(
				new Vector2(center.X - radius * 0.42f, y),
				node,
				new Color(Accent.R, Accent.G, Accent.B, 0.7f),
				1.6f,
				true
			);
		}

		Vector2 final = new Vector2(center.X + radius * 0.78f, center.Y);
		DrawLine(new Vector2(center.X, center.Y - radius * 0.33f), final, new Color(Accent.R, Accent.G, Accent.B, 0.75f), 1.6f, true);
		DrawLine(new Vector2(center.X, center.Y + radius * 0.33f), final, new Color(Accent.R, Accent.G, Accent.B, 0.75f), 1.6f, true);
		DrawCircle(final, radius * 0.1f, new Color(1.0f, 0.95f, 0.8f, 0.95f));
	}

	private void DrawBack(Vector2 center, float radius)
	{
		for (int i = 0; i < 3; i++)
		{
			float offset = i * radius * 0.24f;

			DrawPolyline(
				new[]
				{
					center + new Vector2(radius * 0.3f - offset, -radius * 0.55f),
					center + new Vector2(-radius * 0.42f - offset, 0.0f),
					center + new Vector2(radius * 0.3f - offset, radius * 0.55f),
				},
				new Color(Accent.R, Accent.G, Accent.B, 0.9f - i * 0.2f),
				2.4f,
				true
			);
		}
	}

	private void DrawSystem(Vector2 center, float radius, float pulse)
	{
		DrawArc(center, radius * 0.9f, -0.7f, 0.7f, 24, new Color(Accent.R, Accent.G, Accent.B, 0.8f), 2.0f, true);
		DrawArc(center, radius * 0.9f, Mathf.Pi - 0.7f, Mathf.Pi + 0.7f, 24, new Color(Accent.R, Accent.G, Accent.B, 0.8f), 2.0f, true);
		DrawArc(center, radius * 0.5f, 0.0f, Mathf.Tau, 32, new Color(Accent.R, Accent.G, Accent.B, 0.45f), 1.2f, true);

		DrawLine(center + new Vector2(-radius * 1.15f, 0.0f), center + new Vector2(-radius * 0.7f, 0.0f), Accent, 1.6f, true);
		DrawLine(center + new Vector2(radius * 0.7f, 0.0f), center + new Vector2(radius * 1.15f, 0.0f), Accent, 1.6f, true);
		DrawLine(center + new Vector2(0.0f, -radius * 1.15f), center + new Vector2(0.0f, -radius * 0.7f), Accent, 1.6f, true);
		DrawLine(center + new Vector2(0.0f, radius * 0.7f), center + new Vector2(0.0f, radius * 1.15f), Accent, 1.6f, true);

		DrawCircle(center, radius * (0.12f + pulse * 0.03f), new Color(1.0f, 1.0f, 1.0f, 0.9f));

		for (int i = 0; i < 3; i++)
		{
			float angle = i / 3.0f * Mathf.Tau + pulse * 0.4f;
			Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * 0.62f;
			DrawCircle(point, radius * 0.05f, new Color(Accent.R, Accent.G, Accent.B, 0.8f));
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
		const int segments = 48;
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
}
