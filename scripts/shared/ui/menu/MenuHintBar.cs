using Godot;

/// <summary>
/// Rodapé de atalhos no formato TECLA AÇÃO, com as sete esferas opcionais e
/// um copyright discreto à direita.
/// </summary>
public partial class MenuHintBar : Control
{
	public (string Key, string Action)[] Hints = System.Array.Empty<(string, string)>();
	public string Copyright = "";
	public bool ShowDragonBalls = true;
	public float BallsWidth = 320.0f;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		BuildFooter();
		BuildCopyright();
	}

	private void BuildFooter()
	{
		VBoxContainer footer = new()
		{
			MouseFilter = MouseFilterEnum.Ignore,
			Alignment = BoxContainer.AlignmentMode.End,
		};

		AddChild(footer);
		footer.AnchorLeft = 0.0f;
		footer.AnchorTop = 1.0f;
		footer.AnchorRight = 0.0f;
		footer.AnchorBottom = 1.0f;
		footer.OffsetLeft = 96.0f;
		footer.OffsetRight = 780.0f;
		footer.OffsetTop = -118.0f;
		footer.OffsetBottom = -20.0f;
		footer.AddThemeConstantOverride("separation", 8);

		if (ShowDragonBalls)
		{
			DragonBallRow balls = new()
			{
				CustomMinimumSize = new Vector2(BallsWidth, 36.0f),
				SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
				MouseFilter = MouseFilterEnum.Ignore,
			};

			footer.AddChild(balls);
			balls.SetProgress(1.0f);
		}

		HBoxContainer row = new() { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 10);
		footer.AddChild(row);

		foreach ((string key, string action) in Hints)
			row.AddChild(BuildHint(key, action));
	}

	private static Control BuildHint(string key, string action)
	{
		PanelContainer cap = new() { MouseFilter = MouseFilterEnum.Ignore };

		StyleBoxFlat style = new()
		{
			BgColor = new Color(0.018f, 0.034f, 0.062f, 0.82f),
			BorderColor = new Color(MenuTheme.Gold.R, MenuTheme.Gold.G, MenuTheme.Gold.B, 0.45f),
			ContentMarginLeft = 8.0f,
			ContentMarginRight = 8.0f,
			ContentMarginTop = 3.0f,
			ContentMarginBottom = 3.0f,
			CornerRadiusTopLeft = 2,
			CornerRadiusTopRight = 2,
			CornerRadiusBottomLeft = 2,
			CornerRadiusBottomRight = 2,
		};

		style.BorderWidthLeft = 1;
		style.BorderWidthTop = 1;
		style.BorderWidthRight = 1;
		style.BorderWidthBottom = 1;

		cap.AddThemeStyleboxOverride("panel", style);

		HBoxContainer row = new() { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 7);
		cap.AddChild(row);

		Label keyLabel = MakeLabel(key, MenuTheme.BodyBold, 11, MenuTheme.GoldSoft);
		keyLabel.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(keyLabel);

		Label actionLabel = MakeLabel(action, MenuTheme.Body, 11, MenuTheme.Muted);
		actionLabel.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(actionLabel);

		return cap;
	}

	private void BuildCopyright()
	{
		if (string.IsNullOrWhiteSpace(Copyright))
			return;

		Label label = MakeLabel(Copyright, MenuTheme.Body, 10, MenuTheme.Muted);
		label.HorizontalAlignment = HorizontalAlignment.Right;
		label.VerticalAlignment = VerticalAlignment.Bottom;
		label.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.7f);
		AddChild(label);

		label.AnchorLeft = 1.0f;
		label.AnchorTop = 1.0f;
		label.AnchorRight = 1.0f;
		label.AnchorBottom = 1.0f;
		label.OffsetLeft = -560.0f;
		label.OffsetRight = -96.0f;
		label.OffsetTop = -44.0f;
		label.OffsetBottom = -20.0f;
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
