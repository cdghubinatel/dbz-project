using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Seletor de jogos do projeto DBZ. Monta um card por jogo habilitado do
/// <see cref="GameCatalog"/> e abre a cena de entrada escolhida.
/// </summary>
public partial class GameSelect : Control
{
	private static readonly Color Gold = new Color("ffb020");
	private static readonly Color Cyan = new Color("54d9ff");
	private static readonly Color Text = new Color("eaf6ff");
	private static readonly Color Muted = new Color("93aac1");
	private static readonly Color Danger = new Color("ff5a3c");

	private Font _fontTitle;
	private Font _fontBody;
	private Font _fontBodyBold;

	private readonly Dictionary<string, Button> _buttons = new();
	private GameCatalogEntry _initial;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();

		_fontTitle = GD.Load<FontFile>("res://assets/fonts/Bangers-Regular.ttf");
		_fontBody = GD.Load<FontFile>("res://assets/fonts/Rajdhani-SemiBold.ttf");
		_fontBodyBold = GD.Load<FontFile>("res://assets/fonts/Rajdhani-Bold.ttf");

		foreach (string problem in GameCatalog.Validate())
			GD.PushError($"GameSelect: {problem}");

		_initial = GameCatalog.ResolveLast(GameSettings.LastGameId);

		if (_initial != null)
			GD.Print($"GameSelect: pose args = {GameCatalog.BuildPoseArgs(_initial)}");

		BuildInterface();
		CallDeferred(MethodName.FocusInitial);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Q)
			GetTree().Quit();
	}

	private void BuildInterface()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Stop;

		ColorRect background = new ColorRect
		{
			Name = "Background",
			Color = new Color(0.012f, 0.025f, 0.055f, 1.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(background);
		background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		MenuBackdrop backdrop = new MenuBackdrop { Name = "Atmosphere" };
		AddChild(backdrop);
		backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		VBoxContainer column = new VBoxContainer
		{
			Name = "Games",
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 0.5f,
			AnchorBottom = 0.5f,
			OffsetLeft = -420.0f,
			OffsetRight = 420.0f,
			OffsetTop = -300.0f,
			OffsetBottom = 300.0f,
		};

		column.AddThemeConstantOverride("separation", 14);
		AddChild(column);

		Label kicker = MakeLabel("DBZ PROJECT  //  SELECIONE UM JOGO", _fontBodyBold, 16, Cyan);
		column.AddChild(kicker);

		Label title = MakeLabel("ESCOLHA SUA BATALHA", _fontTitle, 72, Gold, true);
		title.AddThemeColorOverride("font_outline_color", new Color("3d1200"));
		title.AddThemeConstantOverride("outline_size", 10);
		column.AddChild(title);

		ColorRect rule = new ColorRect
		{
			Color = new Color(Gold.R, Gold.G, Gold.B, 0.35f),
			CustomMinimumSize = new Vector2(0.0f, 1.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		column.AddChild(rule);
		column.AddChild(new Control { CustomMinimumSize = new Vector2(0.0f, 4.0f) });

		int added = 0;
		var seenIds = new HashSet<string>(StringComparer.Ordinal);

		foreach (GameCatalogEntry entry in GameCatalog.All)
		{
			if (string.IsNullOrWhiteSpace(entry.Id) || !seenIds.Add(entry.Id))
				continue;

			if (!entry.Enabled || !FileAccess.FileExists(entry.ScenePath))
				continue;

			column.AddChild(BuildCard(entry));
			added++;
		}

		if (added == 0)
		{
			Label empty = MakeLabel(
				"NENHUM JOGO DISPONÍVEL  //  VERIFIQUE O CATÁLOGO",
				_fontBodyBold,
				18,
				Danger
			);

			column.AddChild(empty);
		}

		Label footer = MakeLabel(
			"ENTER  CONFIRMAR     Q  SAIR",
			_fontBody,
			13,
			Muted
		);

		footer.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild(footer);

		GD.Print($"GameSelect: {added} jogo(s) disponível(is).");
	}

	private Button BuildCard(GameCatalogEntry entry)
	{
		Button button = new Button
		{
			Name = $"Game{entry.Id.Replace("-", string.Empty)}",
			Text = $"{entry.Title}\n{entry.Description}",
			CustomMinimumSize = new Vector2(0.0f, 92.0f),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			FocusMode = FocusModeEnum.All,
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};

		button.AddThemeFontOverride("font", _fontBodyBold);
		button.AddThemeFontSizeOverride("font_size", 24);
		button.AddThemeColorOverride("font_color", Text);
		button.AddThemeColorOverride("font_hover_color", Gold);
		button.AddThemeColorOverride("font_focus_color", Gold);

		StyleBoxFlat normal = new StyleBoxFlat
		{
			BgColor = new Color(0.018f, 0.034f, 0.062f, 0.86f),
			BorderColor = new Color(Gold.R, Gold.G, Gold.B, 0.18f),
			ContentMarginLeft = 24.0f,
			ContentMarginRight = 20.0f,
			CornerRadiusTopRight = 4,
			CornerRadiusBottomRight = 4,
		};

		normal.BorderWidthLeft = 4;
		normal.BorderWidthTop = 1;
		normal.BorderWidthRight = 1;
		normal.BorderWidthBottom = 1;

		StyleBoxFlat hover = (StyleBoxFlat)normal.Duplicate();
		hover.BgColor = new Color(0.115f, 0.062f, 0.022f, 0.94f);
		hover.BorderColor = new Color(Gold.R, Gold.G, Gold.B, 0.9f);
		hover.BorderWidthLeft = 6;

		button.AddThemeStyleboxOverride("normal", normal);
		button.AddThemeStyleboxOverride("hover", hover);
		button.AddThemeStyleboxOverride("pressed", hover);
		button.AddThemeStyleboxOverride("focus", hover);

		button.Pressed += () => Open(entry);
		_buttons[entry.Id] = button;

		return button;
	}

	private void Open(GameCatalogEntry entry)
	{
		if (entry == null || !entry.Enabled || !FileAccess.FileExists(entry.ScenePath))
			return;

		Error error = GetTree().ChangeSceneToFile(entry.ScenePath);

		if (error != Error.Ok)
		{
			GD.PushError($"GameSelect: falha ao abrir '{entry.Id}': {error}");
			return;
		}

		GameSettings.LastGameId = entry.Id;
		GameSettings.Save();

		GD.Print($"GameSelect: abrindo '{entry.Id}'.");
	}

	private void FocusInitial()
	{
		if (_initial != null && _buttons.TryGetValue(_initial.Id, out Button button))
		{
			button.GrabFocus();
			return;
		}

		foreach (Button candidate in _buttons.Values)
		{
			candidate.GrabFocus();
			return;
		}
	}

	private Label MakeLabel(string text, Font font, int size, Color color, bool outline = false)
	{
		Label label = new Label
		{
			Text = text,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		if (font != null)
			label.AddThemeFontOverride("font", font);

		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);

		if (outline)
		{
			label.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.8f));
			label.AddThemeConstantOverride("outline_size", 6);
		}

		return label;
	}
}
