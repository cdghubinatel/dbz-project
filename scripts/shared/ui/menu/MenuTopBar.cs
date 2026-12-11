using Godot;

/// <summary>
/// Barra superior decorativa do scouter: chip de status à esquerda e leitura
/// de contexto à direita. O ponto pulsa sem consultar nenhum serviço.
/// </summary>
public partial class MenuTopBar : Control
{
	public string LeftText = "BIBLIOTECA // DBZ PROJECT";
	public string RightLabel = "JOGOS DISPONÍVEIS";
	public string RightValue = "02";
	public Color Accent = new Color("ffb020");
	public bool ReduceMotion;

	private Label _dot;
	private float _time;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
		OffsetTop = 0.0f;
		OffsetBottom = 44.0f;

		BuildChip();
		BuildReading();

		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		if (_dot == null)
			return;

		if (!ReduceMotion)
			_time += (float)delta;

		float pulse = ReduceMotion ? 1.0f : 0.55f + 0.45f * Mathf.Sin(_time * 2.0f);
		_dot.Modulate = new Color(1.0f, 1.0f, 1.0f, pulse);
	}

	private void BuildChip()
	{
		PanelContainer chip = new()
		{
			MouseFilter = MouseFilterEnum.Ignore,
			Position = new Vector2(96.0f, 7.0f),
			CustomMinimumSize = new Vector2(0.0f, 30.0f),
		};

		StyleBoxFlat style = new()
		{
			BgColor = new Color(0.018f, 0.034f, 0.062f, 0.82f),
			BorderColor = new Color(Accent.R, Accent.G, Accent.B, 0.45f),
			ContentMarginLeft = 12.0f,
			ContentMarginRight = 14.0f,
			ContentMarginTop = 4.0f,
			ContentMarginBottom = 4.0f,
			CornerRadiusTopRight = 2,
			CornerRadiusBottomRight = 2,
		};

		style.BorderWidthLeft = 3;
		style.BorderWidthTop = 1;
		style.BorderWidthRight = 1;
		style.BorderWidthBottom = 1;

		chip.AddThemeStyleboxOverride("panel", style);
		AddChild(chip);

		HBoxContainer row = new() { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 8);
		chip.AddChild(row);

		_dot = MakeLabel("●", MenuTheme.BodyBold, 10, Accent);
		_dot.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(_dot);

		Label text = MakeLabel(LeftText, MenuTheme.BodyBold, 12, MenuTheme.Text);
		text.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(text);
	}

	private void BuildReading()
	{
		VBoxContainer column = new()
		{
			MouseFilter = MouseFilterEnum.Ignore,
			Alignment = BoxContainer.AlignmentMode.Center,
		};

		AddChild(column);
		column.AnchorLeft = 1.0f;
		column.AnchorRight = 1.0f;
		column.OffsetLeft = -470.0f;
		column.OffsetRight = -96.0f;
		column.OffsetTop = 2.0f;
		column.OffsetBottom = 42.0f;
		column.AddThemeConstantOverride("separation", -4);

		Label label = MakeLabel(RightLabel, MenuTheme.Body, 12, MenuTheme.Muted);
		label.HorizontalAlignment = HorizontalAlignment.Right;
		column.AddChild(label);

		Label value = MakeLabel(RightValue, MenuTheme.Title, 30, Accent);
		value.HorizontalAlignment = HorizontalAlignment.Right;
		column.AddChild(value);
	}

	private static Label MakeLabel(string text, Font font, int size, Color color)
	{
		Label label = new()
		{
			Text = text,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		if (font != null)
			label.AddThemeFontOverride("font", font);

		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}
}
