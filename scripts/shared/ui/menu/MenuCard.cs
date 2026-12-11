using Godot;

/// <summary>
/// Card de menu com índice, emblema, título e subtítulo. Encapsula os estilos
/// normal/hover/foco e a animação de destaque para manter as telas enxutas.
/// </summary>
public partial class MenuCard : Button
{
	public string Index = "";
	public string Title = "";
	public string Subtitle = "";
	public Color Accent = new Color("ffb020");
	public MenuEmblemKind EmblemKind = MenuEmblemKind.System;
	public bool ReduceMotion;

	private Label _arrow;
	private ColorRect _edge;
	private Tween _focusTween;

	public override void _Ready()
	{
		Text = "";
		FocusMode = FocusModeEnum.All;
		MouseDefaultCursorShape = CursorShape.PointingHand;
		CustomMinimumSize = new Vector2(0.0f, 84.0f);
		SizeFlagsHorizontal = SizeFlags.ExpandFill;

		BuildStyles();
		BuildContent();

		FocusEntered += OnFocusEntered;
		FocusExited += OnFocusExited;
		MouseEntered += OnMouseEntered;
	}

	private void BuildStyles()
	{
		StyleBoxFlat normal = new()
		{
			BgColor = new Color(0.018f, 0.034f, 0.062f, 0.78f),
			BorderColor = new Color(1.0f, 1.0f, 1.0f, 0.08f),
			ContentMarginLeft = 20.0f,
			ContentMarginRight = 18.0f,
			ContentMarginTop = 8.0f,
			ContentMarginBottom = 8.0f,
			CornerRadiusTopRight = 3,
			CornerRadiusBottomRight = 3,
		};

		normal.BorderWidthLeft = 3;
		normal.BorderWidthTop = 1;
		normal.BorderWidthRight = 1;
		normal.BorderWidthBottom = 1;

		StyleBoxFlat hover = new()
		{
			BgColor = new Color(0.10f, 0.055f, 0.020f, 0.94f),
			BorderColor = new Color(Accent.R, Accent.G, Accent.B, 0.9f),
			ShadowColor = new Color(Accent.R, Accent.G, Accent.B, 0.18f),
			ShadowSize = 10,
			ContentMarginLeft = 20.0f,
			ContentMarginRight = 18.0f,
			ContentMarginTop = 8.0f,
			ContentMarginBottom = 8.0f,
			CornerRadiusTopRight = 3,
			CornerRadiusBottomRight = 3,
		};

		hover.BorderWidthLeft = 5;
		hover.BorderWidthTop = 1;
		hover.BorderWidthRight = 1;
		hover.BorderWidthBottom = 1;

		StyleBoxFlat focus = new()
		{
			BgColor = Colors.Transparent,
			BorderColor = new Color(Accent.R, Accent.G, Accent.B, 0.95f),
			ShadowColor = new Color(Accent.R, Accent.G, Accent.B, 0.22f),
			ShadowSize = 8,
			DrawCenter = false,
		};

		focus.BorderWidthLeft = 5;
		focus.BorderWidthTop = 1;
		focus.BorderWidthRight = 1;
		focus.BorderWidthBottom = 1;
		focus.CornerRadiusTopRight = 3;
		focus.CornerRadiusBottomRight = 3;

		AddThemeStyleboxOverride("normal", normal);
		AddThemeStyleboxOverride("hover", hover);
		AddThemeStyleboxOverride("pressed", hover);
		AddThemeStyleboxOverride("focus", focus);
	}

	private void BuildContent()
	{
		_edge = new ColorRect
		{
			Color = new Color(Accent.R, Accent.G, Accent.B, 0.62f),
			MouseFilter = MouseFilterEnum.Ignore,
			Modulate = new Color(1.0f, 1.0f, 1.0f, 0.72f),
		};

		AddChild(_edge);
		_edge.SetAnchorsAndOffsetsPreset(LayoutPreset.LeftWide);
		_edge.OffsetRight = 3.0f;

		HBoxContainer row = new() { MouseFilter = MouseFilterEnum.Ignore };
		row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		row.OffsetLeft = 20.0f;
		row.OffsetRight = -18.0f;
		row.OffsetTop = 6.0f;
		row.OffsetBottom = -6.0f;
		row.AddThemeConstantOverride("separation", 12);
		AddChild(row);

		Label index = MakeLabel(Index, MenuTheme.Title, 26, Accent);
		index.CustomMinimumSize = new Vector2(38.0f, 0.0f);
		index.VerticalAlignment = VerticalAlignment.Center;
		index.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.82f);
		row.AddChild(index);

		Emblem emblem = new()
		{
			Kind = EmblemKind,
			Accent = Accent,
			ReduceMotion = ReduceMotion,
			CustomMinimumSize = new Vector2(50.0f, 50.0f),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		row.AddChild(emblem);

		VBoxContainer labels = new()
		{
			MouseFilter = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			Alignment = BoxContainer.AlignmentMode.Center,
		};

		labels.AddThemeConstantOverride("separation", -1);
		row.AddChild(labels);

		Label title = MakeLabel(Title, MenuTheme.BodyBold, 22, MenuTheme.Text);
		labels.AddChild(title);

		Label subtitle = MakeLabel(Subtitle, MenuTheme.Body, 12, MenuTheme.Muted);
		subtitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		labels.AddChild(subtitle);

		_arrow = MakeLabel("›", MenuTheme.Title, 32, Accent);
		_arrow.VerticalAlignment = VerticalAlignment.Center;
		_arrow.CustomMinimumSize = new Vector2(22.0f, 0.0f);
		_arrow.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.45f);
		row.AddChild(_arrow);
	}

	private void OnFocusEntered()
	{
		_focusTween?.Kill();

		if (ReduceMotion)
		{
			_arrow.Modulate = new Color(Accent.R, Accent.G, Accent.B, 1.0f);
			_edge.OffsetRight = 6.0f;
			_edge.Modulate = Colors.White;
			return;
		}

		_focusTween = CreateTween();
		_focusTween.SetParallel(true);
		_focusTween.TweenProperty(_arrow, "modulate", new Color(Accent.R, Accent.G, Accent.B, 1.0f), 0.15f);
		_focusTween.TweenProperty(_edge, "offset_right", 6.0f, 0.15f);
		_focusTween.TweenProperty(_edge, "modulate", Colors.White, 0.15f);
	}

	private void OnFocusExited()
	{
		_focusTween?.Kill();

		if (ReduceMotion)
		{
			_arrow.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.45f);
			_edge.OffsetRight = 3.0f;
			_edge.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.72f);
			return;
		}

		_focusTween = CreateTween();
		_focusTween.SetParallel(true);
		_focusTween.TweenProperty(_arrow, "modulate", new Color(1.0f, 1.0f, 1.0f, 0.45f), 0.15f);
		_focusTween.TweenProperty(_edge, "offset_right", 3.0f, 0.15f);
		_focusTween.TweenProperty(_edge, "modulate", new Color(1.0f, 1.0f, 1.0f, 0.72f), 0.15f);
	}

	private void OnMouseEntered()
	{
		if (!Disabled)
			GrabFocus();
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
