using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Menu do duelo como briefing de combate: modos à esquerda e a ficha do
/// confronto Goku × Kid Buu à direita.
/// </summary>
public partial class DuelMenu : Control
{
	private readonly IdleTimer _idle = new(20.0);
	private readonly Dictionary<string, MenuCard> _cards = new();
	private DuelStatsData _stats;

	private HudPanel _dossier;
	private VBoxContainer _modeColumn;
	private Label _modeTitle;
	private Label _modeDescription;
	private HBoxContainer _modeTags;
	private Emblem _modeEmblem;
	private MenuFade _fade;
	private Tween _modeTween;
	private bool _transitioning;
	private bool _reduceMotion;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();
		DuelStats.EnsureLoaded();
		_stats = DuelStats.Data;
		_reduceMotion = GameSettings.ReduceMotion || GameSettings.CalmMode;
		SetProcess(true);

		BuildInterface();
		CallDeferred(MethodName.FocusInitial);
	}

	public override void _Process(double delta)
	{
		if (_transitioning)
			return;

		if (_idle.Tick(delta))
		{
			DuelLaunch.StartAttract();
			GetTree().ChangeSceneToFile(DuelMenuModes.DuelScene);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventKey or InputEventMouseButton)
			_idle.Reset();
	}

	public override void _Notification(int what)
	{
		// Ao voltar o foco, o tempo parado fora da janela não deve abrir a
		// atração imediatamente.
		if (what == NotificationWMWindowFocusIn)
			_idle.Reset();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		_idle.Reset();

		if (@event.IsActionPressed("ui_cancel") && !_transitioning)
			LeaveToShell();
	}

	private void BuildInterface()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Stop;

		BuildBackground();
		BuildEnergyBand();
		BuildTopBar();
		BuildModeColumn();
		BuildDossier();
		BuildHintBar();

		if (DisplayServer.GetName() != "headless")
			BuildMusic();

		_fade = new MenuFade { Name = "Fade" };
		AddChild(_fade);

		GD.Print($"DuelMenu: {DuelMenuModes.All.Count} modos carregados.");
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
			Color = new Color(0.05f, 0.03f, 0.015f, 0.38f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(tint);
		tint.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		MenuBackdrop backdrop = new()
		{
			Name = "Atmosphere",
			ReduceMotion = _reduceMotion,
			GlowCenter = new Vector2(0.72f, 0.44f),
			GlowTint = MenuTheme.Orange,
			GlowStrength = 0.85f,
		};

		AddChild(backdrop);
		backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
	}

	private void BuildEnergyBand()
	{
		EnergyBand band = new()
		{
			Name = "EnergyBand",
			Accent = MenuTheme.Cyan,
			Secondary = MenuTheme.Gold,
			ReduceMotion = _reduceMotion,
		};

		AddChild(band);
		band.AnchorLeft = 0.0f;
		band.AnchorRight = 1.0f;
		band.AnchorTop = 1.0f / 3.0f;
		band.AnchorBottom = 2.0f / 3.0f;
		band.OffsetLeft = 0.0f;
		band.OffsetRight = 0.0f;
		band.OffsetTop = 0.0f;
		band.OffsetBottom = 0.0f;
	}

	private void BuildTopBar()
	{
		MenuTopBar top = new()
		{
			Name = "TopBar",
			LeftText = "ARENA // DUELO KAMEHAMEHA",
			RightLabel = "MELHOR CARGA",
			RightValue = BestChargeText(),
			Accent = MenuTheme.Orange,
			ReduceMotion = _reduceMotion,
		};

		AddChild(top);
	}

	private void BuildModeColumn()
	{
		VBoxContainer column = new()
		{
			Name = "Modes",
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
		column.AddThemeConstantOverride("separation", 10);

		Label kicker = MakeLabel(
			"DBZ PROJECT // DUELO KAMEHAMEHA",
			MenuTheme.BodyBold,
			12,
			MenuTheme.Cyan
		);

		column.AddChild(kicker);

		Label title = MakeLabel("ESCOLHA O DESAFIO", MenuTheme.Title, 64, MenuTheme.Gold);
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
		column.AddChild(new Control { CustomMinimumSize = new Vector2(0.0f, 4.0f) });

		foreach (DuelMenuMode mode in DuelMenuModes.All)
		{
			MenuCard card = new()
			{
				Name = $"Mode{mode.Id}",
				Index = mode.Index,
				Title = mode.Title,
				Subtitle = mode.Subtitle,
				Accent = new Color(mode.AccentHex),
				EmblemKind = mode.Emblem,
				ReduceMotion = _reduceMotion,
			};

			card.FocusEntered += () => ShowMode(mode);
			card.Pressed += () => Activate(mode);
			column.AddChild(card);
			_cards[mode.Id] = card;
		}
	}

	private void BuildDossier()
	{
		_dossier = new HudPanel
		{
			Name = "Dossier",
			Cut = 22.0f,
			Accent = MenuTheme.Orange,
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

		Control body = new() { MouseFilter = MouseFilterEnum.Ignore };
		margin.AddChild(body);

		_modeColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		body.AddChild(_modeColumn);
		_modeColumn.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_modeColumn.AddThemeConstantOverride("separation", 10);

		HBoxContainer header = new() { MouseFilter = MouseFilterEnum.Ignore };
		header.AddThemeConstantOverride("separation", 14);
		_modeColumn.AddChild(header);

		_modeEmblem = new Emblem
		{
			Kind = MenuEmblemKind.Versus,
			Accent = MenuTheme.Orange,
			ReduceMotion = _reduceMotion,
			CustomMinimumSize = new Vector2(64.0f, 64.0f),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};

		header.AddChild(_modeEmblem);

		Label versus = MakeLabel("GOKU × KID BUU", MenuTheme.Title, 38, MenuTheme.Text);
		versus.VerticalAlignment = VerticalAlignment.Center;
		header.AddChild(versus);

		ColorRect divider = new()
		{
			Color = new Color(MenuTheme.Gold.R, MenuTheme.Gold.G, MenuTheme.Gold.B, 0.28f),
			CustomMinimumSize = new Vector2(0.0f, 1.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		_modeColumn.AddChild(divider);

		_modeColumn.AddChild(MakeLabel("MODO EM FOCO", MenuTheme.BodyBold, 12, MenuTheme.Muted));

		_modeTitle = MakeLabel("", MenuTheme.Title, 34, MenuTheme.GoldSoft);
		_modeColumn.AddChild(_modeTitle);

		_modeDescription = MakeLabel("", MenuTheme.Body, 15, MenuTheme.Text);
		_modeDescription.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_modeDescription.CustomMinimumSize = new Vector2(0.0f, 76.0f);
		_modeColumn.AddChild(_modeDescription);

		_modeTags = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		_modeTags.AddThemeConstantOverride("separation", 8);
		_modeColumn.AddChild(_modeTags);

		_modeColumn.AddChild(
			new Control
			{
				MouseFilter = MouseFilterEnum.Ignore,
				SizeFlagsVertical = SizeFlags.ExpandFill,
			}
		);

		Label records = MakeLabel(RecordsText(), MenuTheme.BodyBold, 12, MenuTheme.Muted);
		_modeColumn.AddChild(records);
	}

	private void BuildHintBar()
	{
		MenuHintBar hints = new()
		{
			Name = "Hints",
			Hints = new[]
			{
				("↑↓", "NAVEGAR"),
				("ENTER", "CONFIRMAR"),
				("ESC", "VOLTAR"),
			},
			ShowDragonBalls = true,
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

	private void ShowMode(DuelMenuMode mode)
	{
		if (mode == null || _dossier == null)
			return;

		Color accent = new(mode.AccentHex);

		_dossier.Accent = accent;
		_dossier.QueueRedraw();

		_modeTitle.Text = mode.Title;
		_modeDescription.Text = mode.Description;
		_modeEmblem.Kind = mode.Emblem;
		_modeEmblem.Accent = accent;
		_modeEmblem.QueueRedraw();
		RebuildTags(mode.Tags, accent);

		_modeTween?.Kill();

		if (_reduceMotion)
		{
			_modeColumn.Modulate = Colors.White;
			_modeColumn.Position = Vector2.Zero;
			return;
		}

		_modeColumn.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.25f);
		_modeColumn.Position = new Vector2(-10.0f, 0.0f);

		_modeTween = CreateTween();
		_modeTween.SetParallel(true);
		_modeTween
			.TweenProperty(_modeColumn, "modulate", Colors.White, 0.15f)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.Out);
		_modeTween
			.TweenProperty(_modeColumn, "position", Vector2.Zero, 0.15f)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.Out);
	}

	private void RebuildTags(string[] tags, Color accent)
	{
		foreach (Node child in _modeTags.GetChildren())
		{
			_modeTags.RemoveChild(child);
			child.QueueFree();
		}

		foreach (string tag in tags)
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

			Label label = MakeLabel(tag, MenuTheme.BodyBold, 11, accent);
			cap.AddChild(label);
			_modeTags.AddChild(cap);
		}
	}

	private void FocusInitial()
	{
		DuelMenuMode mode = DuelMenuModes.Resolve(GameSettings.DuelMode);

		if (!_cards.TryGetValue(mode.Id, out MenuCard card))
			return;

		card.GrabFocus();
		ShowMode(mode);
	}

	private void Activate(DuelMenuMode mode)
	{
		if (_transitioning || mode == null)
			return;

		_transitioning = true;

		_fade.FadeOut(() =>
		{
			Error error = GetTree().ChangeSceneToFile(mode.ScenePath);

			if (error == Error.Ok)
			{
				if (mode.PersistsMode)
				{
					GameSettings.DuelMode = mode.Id;
					GameSettings.Save();
				}

				return;
			}

			GD.PushError($"DuelMenu: falha ao abrir '{mode.Id}': {error}");
			_transitioning = false;
			_fade.FadeIn();
		});
	}

	private void LeaveToShell()
	{
		_transitioning = true;

		_fade.FadeOut(() =>
		{
			Error error = GetTree().ChangeSceneToFile(DuelMenuModes.ShellScene);

			if (error == Error.Ok)
				return;

			GD.PushError($"DuelMenu: falha ao voltar ao seletor: {error}");
			_transitioning = false;
			_fade.FadeIn();
		});
	}

	private string BestChargeText()
	{
		return _stats.BestCharge > 0.0f ? $"{_stats.BestCharge * 100.0f:0}%" : "—";
	}

	private string RecordsText()
	{
		string tournaments = _stats.TournamentsCompleted > 0
			? _stats.TournamentsCompleted.ToString()
			: "—";
		string matches = _stats.TournamentMatches > 0
			? _stats.TournamentMatches.ToString()
			: "—";
		string charge = _stats.BestCharge > 0.0f
			? $"{_stats.BestCharge * 100.0f:0}%"
			: "—";

		return $"TORNEIOS {tournaments} // LUTAS {matches} // MELHOR CARGA {charge}";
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
