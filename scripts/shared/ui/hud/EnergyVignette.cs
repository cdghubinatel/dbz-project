using Godot;

/// <summary>
/// Efeitos de tela cheia: vinheta de ki, linhas de velocidade, raios e flashes.
/// A intensidade acompanha a energia carregada.
/// </summary>
public partial class EnergyVignette : Control
{
	public Color LowColor = new Color("47d7ff");
	public Color HighColor = new Color("ffb020");

	public bool ReduceMotion;
	public bool ReduceFlashing;

	/// <summary>Intensidade alvo, de 0 a 1.</summary>
	public float Intensity { get; set; }

	private float _display;
	private float _time;
	private float _flash;
	private Color _flashColor = Colors.White;
	private Vector2[][] _bolts = System.Array.Empty<Vector2[]>();
	private float _boltTimer;
	private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		_rng.Randomize();
	}

	public void Flash(Color color, float strength = 1.0f)
	{
		if (ReduceFlashing)
			return;

		_flashColor = color;
		_flash = Mathf.Max(_flash, Mathf.Clamp(strength, 0.0f, 1.0f));
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		_display = Mathf.Lerp(_display, Mathf.Clamp(Intensity, 0.0f, 1.0f), 1.0f - Mathf.Exp(-4.0f * dt));
		_flash = Mathf.MoveToward(_flash, 0.0f, dt * 2.2f);
		_boltTimer -= dt;

		if (!ReduceMotion && _display > 0.52f)
		{
			if (_boltTimer <= 0.0f)
			{
				GenerateBolts();
				_boltTimer = _rng.RandfRange(0.05f, 0.12f);
			}
		}
		else
		{
			_bolts = System.Array.Empty<Vector2[]>();
		}

		_time += dt;
		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 size = Size;

		if (size.X <= 8.0f || size.Y <= 8.0f)
			return;

		Color energy = LowColor.Lerp(HighColor, Mathf.Clamp(_display, 0.0f, 1.0f));

		if (!ReduceMotion)
		{
			DrawSpeedLines(size, energy);
			DrawBolts();
		}

		DrawEnergyVignette(size, energy);

		if (!ReduceFlashing && _flash > 0.001f)
		{
			DrawRect(
				new Rect2(Vector2.Zero, size),
				new Color(_flashColor.R, _flashColor.G, _flashColor.B, _flash * 0.42f)
			);
		}
	}

	private void DrawSpeedLines(Vector2 size, Color energy)
	{
		if (_display < 0.12f)
			return;

		Vector2 center = size * 0.5f;
		float reach = size.Length() * 0.5f;
		const int lineCount = 40;

		for (int i = 0; i < lineCount; i++)
		{
			float angle = Mathf.Tau * i / lineCount + _time * 0.12f * (i % 2 == 0 ? 1.0f : -1.0f);
			Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
			Vector2 start = center + direction * reach;
			float jitter = 0.4f + 0.6f * ((i * 37) % 10) / 10.0f;
			float length = (38.0f + _display * 150.0f) * jitter;
			Vector2 end = start - direction * length;

			float shimmer = 0.5f + 0.5f * Mathf.Sin(_time * 7.0f + i * 1.3f);
			float alpha = (0.008f + 0.022f * _display) * shimmer;

			Color color = i % 3 == 0
				? new Color(1.0f, 0.83f, 0.42f, alpha * 0.6f)
				: new Color(energy.R, energy.G, energy.B, alpha);

			DrawLine(start, end, color, 1.0f, true);
		}
	}

	private void DrawEnergyVignette(Vector2 size, Color energy)
	{
		if (_display < 0.02f)
			return;

		const int bands = 9;
		float bandSize = 32.0f + _display * 64.0f;

		float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 4.0f);

		for (int i = 0; i < bands; i++)
		{
			float inset = i * bandSize / bands;
			float falloff = 1.0f - (float)i / bands;
			float alpha = falloff * falloff * (0.035f + 0.2f * _display) * (0.85f + 0.15f * pulse);

			DrawRect(
				new Rect2(inset, inset, size.X - inset * 2.0f, size.Y - inset * 2.0f),
				new Color(energy.R, energy.G, energy.B, alpha),
				false,
				bandSize / bands + 1.0f
			);
		}
	}

	private void DrawBolts()
	{
		if (_bolts.Length == 0)
			return;

		Color glow = new Color(1.0f, 0.92f, 0.58f, 0.1f + 0.14f * _display);
		Color core = new Color(1.0f, 1.0f, 0.95f, 0.5f + 0.3f * _display);

		foreach (Vector2[] bolt in _bolts)
		{
			DrawPolyline(bolt, glow, 7.0f, true);
			DrawPolyline(bolt, new Color(glow.R, glow.G, glow.B, glow.A * 1.6f), 3.0f, true);
			DrawPolyline(bolt, core, 1.2f, true);
		}
	}

	private void GenerateBolts()
	{
		Vector2 size = Size;
		int count = 2 + Mathf.FloorToInt(_display * 3.0f);
		_bolts = new Vector2[count][];

		for (int b = 0; b < count; b++)
		{
			int side = _rng.RandiRange(0, 3);
			Vector2 start;
			Vector2 direction;

			switch (side)
			{
				case 0:
					start = new Vector2(_rng.RandfRange(0.1f, 0.9f) * size.X, -4.0f);
					direction = new Vector2(0.0f, 1.0f);
					break;
				case 1:
					start = new Vector2(size.X + 4.0f, _rng.RandfRange(0.1f, 0.9f) * size.Y);
					direction = new Vector2(-1.0f, 0.0f);
					break;
				case 2:
					start = new Vector2(_rng.RandfRange(0.1f, 0.9f) * size.X, size.Y + 4.0f);
					direction = new Vector2(0.0f, -1.0f);
					break;
				default:
					start = new Vector2(-4.0f, _rng.RandfRange(0.1f, 0.9f) * size.Y);
					direction = new Vector2(1.0f, 0.0f);
					break;
			}

			Vector2 perpendicular = new Vector2(-direction.Y, direction.X);
			int points = 7;
			float length = _rng.RandfRange(50.0f, 130.0f) * (0.7f + _display * 0.6f);
			Vector2[] bolt = new Vector2[points];

			for (int i = 0; i < points; i++)
			{
				float progress = (float)i / (points - 1);
				float jitter = i == 0 || i == points - 1
					? 0.0f
					: _rng.RandfRange(-7.0f, 7.0f);

				bolt[i] = start + direction * (length * progress) + perpendicular * jitter;
			}

			_bolts[b] = bolt;
		}
	}
}
