using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Seletor de jogos do projeto DBZ, apresentado como um terminal de missões.
/// A lista vem do <see cref="GameCatalog"/> e o dossiê lateral acompanha o foco.
/// </summary>
public partial class GameSelect : Control
{
	private readonly Dictionary<string, MenuCard> _cards = new();
	private IReadOnlyList<GameSelectGame> _games = Array.Empty<GameSelectGame>();
	private GameCatalogEntry _initial;

	private HudPanel _dossier;
	private Control _previewBody;
	private VBoxContainer _previewColumn;
	private Label _previewKicker;
	private Label _previewTitle;
	private Label _previewDescription;
	private HBoxContainer _previewChips;
	private Emblem _previewEmblem;
	private ScrollContainer _scroll;
	private MenuFade _fade;
	private Tween _previewTween;
	private bool _transitioning;
	private bool _reduceMotion;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();
		_reduceMotion = GameSettings.ReduceMotion || GameSettings.CalmMode;

		foreach (string problem in GameCatalog.Validate())
			GD.PushError($"GameSelect: {problem}");

		_games = GameSelectModel.Build(GameCatalog.All, path => ResourceLoader.Exists(path));
		_initial = GameCatalog.ResolveLast(GameSettings.LastGameId);

		if (_initial != null)
			GD.Print($"GameSelect: pose args = {GameCatalog.BuildPoseArgs(_initial)}");

		BuildInterface();
		GD.Print($"GameSelect: {_games.Count} jogo(s) disponível(is).");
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

		BuildBackground();
		BuildTopBar();
		BuildLeftColumn();
		BuildDossier();
		BuildHintBar();

		if (DisplayServer.GetName() != "headless")
			BuildMusic();

		_fade = new MenuFade { Name = "Fade" };
		AddChild(_fade);

		if (_games.Count == 0 && _dossier != null)
			_dossier.Visible = false;
	}

	private void BuildBackground()
	{
		ColorRect background = new()
		{
			Name = "BackgroundBase",
			Color = new Color(0.012f, 0.025f, 0.055f, 1.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(background);
		background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		TextureRect photo = new()
		{
			Name = "BackgroundPhoto",
			Texture = GD.Load<Texture2D>("res://assets/environments/background.jpg"),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(photo);
		photo.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		ColorRect tint = new()
		{
			Name = "BackgroundTint",
			Color = new Color(0.02f, 0.05f, 0.10f, 0.42f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(tint);
		tint.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		MenuBackdrop backdrop = new()
		{
			Name = "Atmosphere",
			ReduceMotion = _reduceMotion,
			GlowCenter = new Vector2(0.74f, 0.5f),
			GlowTint = MenuTheme.Gold,
			GlowStrength = 1.0f,
		};

		AddChild(backdrop);
		backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
	}

	private void BuildTopBar()
	{
		MenuTopBar top = new()
		{
			Name = "TopBar",
			LeftText = "BIBLIOTECA // DBZ PROJECT",
			RightLabel = "JOGOS DISPONÍVEIS",
			RightValue = _games.Count.ToString("00"),
			Accent = MenuTheme.Gold,
			ReduceMotion = _reduceMotion,
		};

		AddChild(top);
	}

	private void BuildLeftColumn()
	{
		VBoxContainer column = new()
		{
			Name = "Missions",
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(column);
		column.AnchorLeft = 0.0f;
		column.AnchorRight = 0.0f;
		column.AnchorTop = 0.5f;
		column.AnchorBottom = 0.5f;
		column.OffsetLeft = 96.0f;
		column.OffsetRight = 760.0f;
		column.OffsetTop = -330.0f;
		column.OffsetBottom = 330.0f;
		column.AddThemeConstantOverride("separation", 12);

		Label kicker = MakeLabel(
			"DBZ PROJECT // TERMINAL DE MISSÕES",
			MenuTheme.BodyBold,
			12,
			MenuTheme.Cyan
		);

		column.AddChild(kicker);

		Label title = MakeLabel("ESCOLHA SUA BATALHA", MenuTheme.Title, 64, MenuTheme.Gold);
		title.AddThemeColorOverride("font_outline_color", new Color("3d1200"));
		title.AddThemeConstantOverride("outline_size", 10);
		column.AddChild(title);

		ColorRect rule = new()
		{
			Color = new Color(MenuTheme.Gold.R, MenuTheme.Gold.G, MenuTheme.Gold.B, 0.35f),
			CustomMinimumSize = new Vector2(0.0f, 1.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		column.AddChild(rule);
		column.AddChild(new Control { CustomMinimumSize = new Vector2(0.0f, 2.0f) });

		HudPanel panel = new()
		{
			Name = "MissionList",
			Cut = 18.0f,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(0.0f, 250.0f),
		};

		column.AddChild(panel);

		MarginContainer margin = new() { MouseFilter = MouseFilterEnum.Ignore };
		margin.AddThemeConstantOverride("margin_left", 18);
		margin.AddThemeConstantOverride("margin_right", 18);
		margin.AddThemeConstantOverride("margin_top", 16);
		margin.AddThemeConstantOverride("margin_bottom", 16);
		panel.AddChild(margin);
		margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		_scroll = new ScrollContainer
		{
			Name = "Cards",
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
			VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
			FollowFocus = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};

		margin.AddChild(_scroll);

		VBoxContainer cards = new()
		{
			Name = "CardStack",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		cards.AddThemeConstantOverride("separation", 10);
		_scroll.AddChild(cards);

		if (_games.Count == 0)
		{
			Label empty = MakeLabel(
				"NENHUM JOGO DISPONÍVEL // VERIFIQUE O CATÁLOGO",
				MenuTheme.BodyBold,
				18,
				MenuTheme.Danger
			);

			empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			cards.AddChild(empty);
			return;
		}

		for (int i = 0; i < _games.Count; i++)
		{
			GameSelectGame game = _games[i];

			MenuCard card = new()
			{
				Name = $"Game{game.Entry.Id.Replace("-", string.Empty)}",
				Index = (i + 1).ToString("00"),
				Title = game.Entry.Title,
				Subtitle = game.Entry.Description,
				Accent = new Color(game.Preview.AccentHex),
				EmblemKind = game.Preview.Emblem,
				ReduceMotion = _reduceMotion,
			};

			card.FocusEntered += () => ShowPreview(game);
			card.Pressed += () => Open(game.Entry);
			cards.AddChild(card);
			_cards[game.Entry.Id] = card;
		}
	}

	private void BuildDossier()
	{
		_dossier = new HudPanel
		{
			Name = "Dossier",
			Cut = 22.0f,
			Accent = MenuTheme.Gold,
		};

		AddChild(_dossier);
		_dossier.AnchorLeft = 1.0f;
		_dossier.AnchorRight = 1.0f;
		_dossier.AnchorTop = 0.5f;
		_dossier.AnchorBottom = 0.5f;
		_dossier.OffsetLeft = -830.0f;
		_dossier.OffsetRight = -96.0f;
		_dossier.OffsetTop = -330.0f;
		_dossier.OffsetBottom = 330.0f;

		MarginContainer margin = new() { MouseFilter = MouseFilterEnum.Ignore };
		margin.AddThemeConstantOverride("margin_left", 32);
		margin.AddThemeConstantOverride("margin_right", 32);
		margin.AddThemeConstantOverride("margin_top", 28);
		margin.AddThemeConstantOverride("margin_bottom", 28);
		_dossier.AddChild(margin);
		margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		_previewBody = new Control { MouseFilter = MouseFilterEnum.Ignore };
		margin.AddChild(_previewBody);

		_previewColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		_previewBody.AddChild(_previewColumn);
		_previewColumn.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_previewColumn.AddThemeConstantOverride("separation", 10);

		_previewKicker = MakeLabel("MISSÃO SELECIONADA", MenuTheme.BodyBold, 12, MenuTheme.Gold);
		_previewColumn.AddChild(_previewKicker);

		_previewEmblem = new Emblem
		{
			CustomMinimumSize = new Vector2(120.0f, 120.0f),
			SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
		};

		_previewColumn.AddChild(_previewEmblem);

		_previewTitle = MakeLabel("", MenuTheme.Title, 44, MenuTheme.GoldSoft);
		_previewColumn.AddChild(_previewTitle);

		_previewDescription = MakeLabel("", MenuTheme.Body, 16, MenuTheme.Text);
		_previewDescription.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_previewDescription.CustomMinimumSize = new Vector2(0.0f, 84.0f);
		_previewColumn.AddChild(_previewDescription);

		_previewChips = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		_previewChips.AddThemeConstantOverride("separation", 8);
		_previewColumn.AddChild(_previewChips);

		_previewColumn.AddChild(
			new Control
			{
				MouseFilter = MouseFilterEnum.Ignore,
				SizeFlagsVertical = SizeFlags.ExpandFill,
			}
		);

		Label hint = MakeLabel("ENTER // ABRIR MISSÃO", MenuTheme.BodyBold, 12, MenuTheme.Gold);
		_previewColumn.AddChild(hint);
	}

	private void BuildHintBar()
	{
		MenuHintBar hints = new()
		{
			Name = "Hints",
			Hints = new[]
			{
				("↑↓", "NAVEGAR"),
				("ENTER", "INICIAR"),
				("Q", "SAIR"),
			},
			ShowDragonBalls = true,
			BallsWidth = 374.0f,
			Copyright = "FAN PROJECT // GODOT 4.7 + C# // SEM FINS COMERCIAIS",
		};

		AddChild(hints);
	}

	private void BuildMusic()
	{
		BackgroundMusic music = new()
		{
			Name = "Music",
			StreamPath = "res://assets/audio/music/dbz_soundtrack.mp3",
			TargetVolumeDb = -15.0f,
			FadeInSeconds = 2.5f,
			Loop = true,
		};

		AddChild(music);
	}

	private void ShowPreview(GameSelectGame game)
	{
		if (game == null || _dossier == null)
			return;

		Color accent = new(game.Preview.AccentHex);

		_dossier.Accent = accent;
		_dossier.QueueRedraw();

		_previewKicker.Text = game.Preview.Kicker;
		_previewKicker.AddThemeColorOverride("font_color", accent);
		_previewTitle.Text = game.Entry.Title;
		_previewDescription.Text = game.Entry.Description;

		_previewEmblem.Kind = game.Preview.Emblem;
		_previewEmblem.Accent = accent;
		_previewEmblem.QueueRedraw();

		RebuildChips(game.Preview.Chips, accent);

		_previewTween?.Kill();

		if (_reduceMotion)
		{
			_previewColumn.Modulate = Colors.White;
			_previewColumn.Position = Vector2.Zero;
			return;
		}

		_previewColumn.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.25f);
		_previewColumn.Position = new Vector2(-10.0f, 0.0f);

		_previewTween = CreateTween();
		_previewTween.SetParallel(true);
		_previewTween
			.TweenProperty(_previewColumn, "modulate", Colors.White, 0.15f)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.Out);
		_previewTween
			.TweenProperty(_previewColumn, "position", Vector2.Zero, 0.15f)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.Out);
	}

	private void RebuildChips(string[] chips, Color accent)
	{
		foreach (Node child in _previewChips.GetChildren())
		{
			_previewChips.RemoveChild(child);
			child.QueueFree();
		}

		foreach (string chip in chips)
		{
			PanelContainer cap = new() { MouseFilter = MouseFilterEnum.Ignore };

			StyleBoxFlat style = new()
			{
				BgColor = new Color(accent.R, accent.G, accent.B, 0.10f),
				BorderColor = new Color(accent.R, accent.G, accent.B, 0.45f),
				ContentMarginLeft = 9.0f,
				ContentMarginRight = 9.0f,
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

			Label label = MakeLabel(chip, MenuTheme.BodyBold, 11, accent);
			cap.AddChild(label);
			_previewChips.AddChild(cap);
		}
	}

	private void FocusInitial()
	{
		if (_games.Count == 0)
			return;

		GameSelectGame target = _games[0];

		if (_initial != null)
		{
			foreach (GameSelectGame game in _games)
			{
				if (string.Equals(game.Entry.Id, _initial.Id, StringComparison.Ordinal))
				{
					target = game;
					break;
				}
			}
		}

		if (!_cards.TryGetValue(target.Entry.Id, out MenuCard card))
			return;

		card.GrabFocus();
		ShowPreview(target);

		if (!card.IsVisibleInTree())
			_scroll.EnsureControlVisible(card);
	}

	private void Open(GameCatalogEntry entry)
	{
		if (_transitioning || entry == null)
			return;

		_transitioning = true;

		_fade.FadeOut(() =>
		{
			Error error = GetTree().ChangeSceneToFile(entry.ScenePath);

			if (error == Error.Ok)
			{
				GameSettings.LastGameId = entry.Id;
				GameSettings.Save();
				GD.Print($"GameSelect: abrindo '{entry.Id}'.");
				return;
			}

			GD.PushError($"GameSelect: falha ao abrir '{entry.Id}': {error}");
			_transitioning = false;
			_fade.FadeIn();
		});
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
