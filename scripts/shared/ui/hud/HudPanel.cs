using Godot;

/// <summary>
/// Moldura angular inspirada nos painéis do scouter e nas HUDs dos jogos de DBZ.
/// Desenha o fundo, o brilho da borda e os cantos chanfrados.
/// </summary>
public partial class HudPanel : Control
{
	public Color Accent = new Color("ff9a24");
	public Color Fill = new Color(0.027f, 0.043f, 0.075f, 0.82f);
	public float Cut = 18.0f;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		Resized += QueueRedraw;
	}

	public override void _Draw()
	{
		Vector2 size = Size;
		if (size.X <= 1.0f || size.Y <= 1.0f)
			return;

		float cut = Mathf.Min(Cut, Mathf.Min(size.X, size.Y) * 0.4f);

		Vector2[] points =
		{
			new Vector2(cut, 0.0f),
			new Vector2(size.X, 0.0f),
			new Vector2(size.X, size.Y - cut),
			new Vector2(size.X - cut, size.Y),
			new Vector2(0.0f, size.Y),
			new Vector2(0.0f, cut),
		};

		Vector2[] closed = Close(points);

		// Halo externo em camadas: dá o aspecto de energia vazando pela moldura.
		for (int layer = 6; layer >= 1; layer--)
		{
			float alpha = 0.018f + 0.012f * (6 - layer);
			DrawPolyline(
				closed,
				new Color(Accent.R, Accent.G, Accent.B, alpha),
				layer * 2.2f,
				true
			);
		}

		DrawColoredPolygon(points, Fill);

		// Brilho diagonal no topo, como o reflexo de um visor.
		Vector2[] sheen =
		{
			new Vector2(cut, 0.0f),
			new Vector2(size.X, 0.0f),
			new Vector2(size.X, size.Y * 0.32f),
			new Vector2(cut + (size.X - cut) * 0.46f, size.Y * 0.32f),
		};

		DrawColoredPolygon(sheen, new Color(Accent.R, Accent.G, Accent.B, 0.05f));

		DrawLine(
			new Vector2(cut, 0.0f),
			new Vector2(size.X, 0.0f),
			new Color(1.0f, 1.0f, 1.0f, 0.16f),
			1.0f
		);

		DrawPolyline(
			closed,
			new Color(Accent.R, Accent.G, Accent.B, 0.62f),
			1.6f,
			true
		);

		// Barra de identificação na lateral esquerda.
		DrawRect(
			new Rect2(0.0f, cut + 4.0f, 3.0f, size.Y - cut * 2.0f - 8.0f),
			new Color(Accent.R, Accent.G, Accent.B, 0.9f)
		);

		Color bracket = Accent.Lightened(0.35f);

		// Cantoneiras brilhantes.
		DrawLine(new Vector2(cut + 8.0f, 4.0f), new Vector2(cut + 34.0f, 4.0f), bracket, 2.0f, true);
		DrawLine(new Vector2(size.X - 34.0f, 4.0f), new Vector2(size.X - 8.0f, 4.0f), bracket, 2.0f, true);
		DrawLine(new Vector2(4.0f, size.Y - cut - 20.0f), new Vector2(4.0f, size.Y - cut - 6.0f), bracket, 2.0f, true);
		DrawLine(new Vector2(size.X - cut - 20.0f, size.Y - 4.0f), new Vector2(size.X - cut - 6.0f, size.Y - 4.0f), bracket, 2.0f, true);
	}

	private static Vector2[] Close(Vector2[] points)
	{
		Vector2[] closed = new Vector2[points.Length + 1];
		points.CopyTo(closed, 0);
		closed[points.Length] = points[0];
		return closed;
	}
}
