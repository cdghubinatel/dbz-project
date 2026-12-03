using Godot;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

/// <summary>
/// Menu principal com a temática de Dragon Ball Z: visualizador de scouter,
/// Esferas do Dragão, aura de ki e uma Genki Dama viva ao fundo.
/// A interface é montada em código para concentrar layout e animações.
/// </summary>
public partial class MainMenu : Control
{
	private const string CameraGameScene = "res://scenes/games/genki-dama/MainCamera.tscn";
	private const string KeyboardGameScene = "res://scenes/games/genki-dama/Main.tscn";

	private static readonly Color Gold = new Color("ffb020");
	private static readonly Color GoldSoft = new Color("ffd36a");
	private static readonly Color Orange = new Color("ff7a1a");
	private static readonly Color Cyan = new Color("54d9ff");
	private static readonly Color Text = new Color("eaf6ff");
	private static readonly Color Muted = new Color("93aac1");
	private static readonly Color Danger = new Color("ff5a3c");

	private Font _fontTitle;
	private Font _fontBody;
	private Font _fontBodyBold;

	private Control _overlayLayer;
	private Control _howToOverlay;
	private Control _creditsOverlay;
	private Control _settingsOverlay;
	private Control _startModeOverlay;
	private Label _lastModeLabel;
	private ColorRect _fade;

	private const string PoseControlBase = "http://127.0.0.1:5006";

	private OptionButton _cameraSelect;
	private Label _cameraStatus;
	private Label _roiStatus;
	private Button _calibrateButton;
	private readonly List<int> _cameraIndices = new();
	private bool _suppressCameraSelection;
	private Button _firstButton;
	private Button _lastFocused;
	private MenuOrb _orb;
	private MenuBackdrop _backdrop;
	private DragonBallRow _dragonBalls;
	private Label _onlineDot;
	private Label _scouterStatusLabel;
	private string _scouterState = "offline";
	private float _scouterPollElapsed = 2.0f;
	private bool _scouterPolling;
	private Label _startGlyph;
	private Label _energyReadout;

	private readonly List<Button> _menuButtons = new();

	private bool _overlayOpen;
	private bool _transitioning;
	private float _time;

	// Attract Mode
	private bool _attractMode = false;
	private float _inactivityTimer = 0.0f;
	private const float AttractModeDelay = 60.0f; // 60 segundos sem input
	private Label _attractPromptLabel;
	private float _attractOrbitAngle = 0.0f;
	private Vector3 _attractOrbitCenter;
	private float _attractOrbitRadius = 350.0f;

	private PoseServiceManager _poseServiceManager;

	public override void _Ready()
	{
		KioskMode.ApplyIfRequested();
		GameSettings.EnsureLoaded();

		_fontTitle = GD.Load<FontFile>("res://assets/fonts/Bangers-Regular.ttf");
		_fontBody = GD.Load<FontFile>("res://assets/fonts/Rajdhani-SemiBold.ttf");
		_fontBodyBold = GD.Load<FontFile>("res://assets/fonts/Rajdhani-Bold.ttf");

		// Inicia o serviço de pose se o modo salvo exigir câmera
		SetupPoseServiceManager();

		BuildInterface();
		BuildOverlays();
		BuildFade();
		AddMusic();
		GameSettings.ApplyAudio();
		ApplyMenuMotion();
		ApplyCalmMode();

		CallDeferred(MethodName.FocusFirstButton);
	}

	private void SetupPoseServiceManager()
	{
		// Só inicia se o modo salvo for Câmera ou Câmera+Teclado.
		// Teclado puro e rede local não usam a câmera.
		if (GameSettings.SelectedInputMode != InputMode.Camera &&
			GameSettings.SelectedInputMode != InputMode.CameraKeyboard)
			return;

		var poseManager = new PoseServiceManager
		{
			Name = "PoseServiceManager",
			AutoStart = true,
			AutoStop = true,
			StartupDelaySeconds = 1.0f,
			// Passa argumentos padrão; o usuário pode sobrescrever nas configurações
			PoseServiceArgs = GameCatalog.BuildPoseArgs(GameCatalog.Find(GameCatalog.GenkiDamaId))
		};

		AddChild(poseManager);
		_poseServiceManager = poseManager;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;

		// Track inactivity for attract mode
		if (!_attractMode && !_overlayOpen && !_transitioning)
		{
			_inactivityTimer += dt;
			if (_inactivityTimer >= AttractModeDelay)
			{
				EnterAttractMode();
			}
		}

		if (_attractMode)
		{
			UpdateAttractMode(dt);
		}

		if (_onlineDot != null)
		{
			Color dotColor = ScouterColor();
			_onlineDot.AddThemeColorOverride("font_color", dotColor);

			float blink = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(_time * 3.5f));
			_onlineDot.Modulate = new Color(1.0f, 1.0f, 1.0f, blink);
		}

		_scouterPollElapsed += dt;

		if (_scouterPollElapsed >= 2.0f && !_scouterPolling)
		{
			_scouterPollElapsed = 0.0f;
			RefreshScouterStatus();
		}

		if (_startGlyph != null)
		{
			float pulse = 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(_time * 3.2f));
			_startGlyph.Modulate = new Color(1.0f, 1.0f, 1.0f, pulse);
		}

		if (_energyReadout != null)
		{
			float shimmer = 0.78f + 0.22f * (0.5f + 0.5f * Mathf.Sin(_time * 2.4f));
			_energyReadout.Modulate = new Color(1.0f, 1.0f, 1.0f, shimmer);
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		// Reset inactivity timer on any input
		if (!_attractMode)
		{
			_inactivityTimer = 0.0f;
		}
		else
		{
			// Any input exits attract mode - DON'T consume the event,
			// let it propagate to buttons after they're re-enabled
			ExitAttractMode();
			// Don't SetInputAsHandled - let the event continue to buttons
			return;
		}

		if (@event.IsActionPressed("ui_cancel"))
		{
			if (_overlayOpen)
			{
				CloseOverlays();
				GetViewport().SetInputAsHandled();
			}

			return;
		}

		if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Q)
		{
			if (!_transitioning)
				GetTree().Quit();
		}
	}

	// --- Attract Mode (Totem) -----------------------------------------

	private void EnterAttractMode()
	{
		_attractMode = true;
		_inactivityTimer = 0.0f;

		// DON'T disable menu buttons - keep them interactive
		// Just hide top bar chips to reduce clutter
		if (_scouterStatusLabel != null)
			_scouterStatusLabel.Visible = false;
		if (_energyReadout != null)
			_energyReadout.Visible = false;

		// Create attract prompt label
		_attractPromptLabel = new Label
		{
			Name = "AttractPrompt",
			Text = "LEVANTE AS MÃOS  //  DOE SUA ENERGIA",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = MouseFilterEnum.Ignore,
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = -600.0f,
			OffsetRight = 600.0f,
			OffsetTop = -180.0f,
			OffsetBottom = -100.0f,
		};

		_attractPromptLabel.AddThemeFontSizeOverride("font_size", 28);
		_attractPromptLabel.AddThemeColorOverride("font_color", Gold);
		_attractPromptLabel.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.95f));
		_attractPromptLabel.AddThemeConstantOverride("outline_size", 6);

		if (_fontTitle != null)
			_attractPromptLabel.AddThemeFontOverride("font", _fontTitle);

		AddChild(_attractPromptLabel);

		// Store orb center for orbit animation
		_attractOrbitCenter = new Vector3(_orb.GlobalPosition.X, _orb.GlobalPosition.Y, 0);

		GD.Print("MainMenu: Attract mode ativado.");
	}

	private void ExitAttractMode()
	{
		if (!_attractMode)
			return;

		_attractMode = false;
		_inactivityTimer = 0.0f;

		// Buttons were never disabled, so no need to re-enable

		// Restore top bar
		if (_scouterStatusLabel != null)
			_scouterStatusLabel.Visible = true;
		if (_energyReadout != null)
			_energyReadout.Visible = true;

		// Remove attract prompt
		if (_attractPromptLabel != null && GodotObject.IsInstanceValid(_attractPromptLabel))
		{
			_attractPromptLabel.QueueFree();
			_attractPromptLabel = null;
		}

		// Restore orb position (it may have been moved by orbit)
		if (_orb != null)
		{
			Tween tween = CreateTween();
			tween.TweenProperty(_orb, "position", new Vector2(-445.0f, 0.0f), 0.5f)
				.SetTrans(Tween.TransitionType.Cubic)
				.SetEase(Tween.EaseType.Out);
		}

		GD.Print("MainMenu: Attract mode desativado.");
	}

	private void UpdateAttractMode(float delta)
	{
		// Orbit the Genki Dama orb around the center
		_attractOrbitAngle += delta * 0.35f; // Slow orbit
		float x = _attractOrbitCenter.X + Mathf.Cos(_attractOrbitAngle) * _attractOrbitRadius;
		float y = _attractOrbitCenter.Y + Mathf.Sin(_attractOrbitAngle) * _attractOrbitRadius * 0.3f;

		if (_orb != null)
		{
			_orb.Position = new Vector2(x, y);
		}

		// Pulse the attract prompt
		if (_attractPromptLabel != null)
		{
			float pulse = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(_time * 2.8f));
			_attractPromptLabel.Modulate = new Color(1.0f, 1.0f, 1.0f, pulse);
		}

		// Also pulse the start glyph more intensely
		if (_startGlyph != null)
		{
			float pulse = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(_time * 4.0f));
			_startGlyph.Modulate = new Color(1.0f, 1.0f, 1.0f, pulse);
		}
	}

	private void FocusFirstButton()
	{
		_firstButton?.GrabFocus();
	}

	// --- Interface principal -----------------------------------------

	private void BuildInterface()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Stop;

		Control background = new Control { Name = "Background", MouseFilter = MouseFilterEnum.Ignore };
		AddChild(background);
		background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		TextureRect photo = new TextureRect
		{
			Name = "KameScenery",
			Texture = GD.Load<Texture2D>("res://assets/environments/background.jpg"),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		background.AddChild(photo);
		photo.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		ColorRect tint = new ColorRect
		{
			Color = new Color(0.015f, 0.03f, 0.075f, 0.42f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		background.AddChild(tint);
		tint.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		MenuBackdrop backdrop = new MenuBackdrop { Name = "Atmosphere" };
		_backdrop = backdrop;
		background.AddChild(backdrop);
		backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		BuildTopBar();
		BuildMissionPanel();
		BuildNetworkInfo();
		BuildFooterHints();

		Control leftColumn = new Control
		{
			Name = "LeftColumn",
			AnchorLeft = 0.0f,
			AnchorRight = 0.0f,
			AnchorTop = 0.5f,
			AnchorBottom = 0.5f,
			OffsetLeft = 96.0f,
			OffsetRight = 716.0f,
			OffsetTop = -430.0f,
			OffsetBottom = 430.0f,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(leftColumn);

		BuildLogo(leftColumn);
		BuildMenuButtons(leftColumn);
		BuildDragonBallFooter(this);

		_orb = new MenuOrb
		{
			Name = "GenkiDama",
			AnchorLeft = 1.0f,
			AnchorRight = 1.0f,
			AnchorTop = 0.5f,
			AnchorBottom = 0.5f,
			OffsetLeft = -800.0f,
			OffsetRight = -90.0f,
			OffsetTop = -340.0f,
			OffsetBottom = 350.0f,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(_orb);

		// O orbe fica atrás da coluna de texto, mas acima do cenário.
		MoveChild(_orb, background.GetIndex() + 1);
	}

	private void BuildTopBar()
	{
		HBoxContainer left = new HBoxContainer
		{
			Position = new Vector2(96.0f, 38.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		left.AddThemeConstantOverride("separation", 12);
		AddChild(left);

		PanelContainer chip = BuildChip(new Color(Cyan.R, Cyan.G, Cyan.B, 0.55f));
		left.AddChild(chip);

		HBoxContainer chipRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		chipRow.AddThemeConstantOverride("separation", 8);
		chip.AddChild(chipRow);

		_onlineDot = new Label
		{
			Text = "●",
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		_onlineDot.AddThemeFontSizeOverride("font_size", 10);
		_onlineDot.AddThemeColorOverride("font_color", new Color("6bffa0"));
		chipRow.AddChild(_onlineDot);

		Label online = MakeLabel("SENSOR  //  VERIFICANDO", _fontBodyBold, 12, Cyan);
		online.VerticalAlignment = VerticalAlignment.Center;
		_scouterStatusLabel = online;
		chipRow.AddChild(online);

		Label divider = MakeLabel("  ◆  ", _fontBody, 10, new Color(Muted.R, Muted.G, Muted.B, 0.5f));
		left.AddChild(divider);

		Label tag = MakeLabel("SAGA MAJIN BUU", _fontBody, 12, Muted);
		tag.VerticalAlignment = VerticalAlignment.Center;
		left.AddChild(tag);

		HBoxContainer right = new HBoxContainer
		{
			AnchorLeft = 1.0f,
			AnchorRight = 1.0f,
			OffsetLeft = -470.0f,
			OffsetRight = -96.0f,
			OffsetTop = 38.0f,
			OffsetBottom = 72.0f,
			Alignment = BoxContainer.AlignmentMode.End,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		right.AddThemeConstantOverride("separation", 10);
		AddChild(right);

		Label powerLabel = MakeLabel("PODER DE LUTA", _fontBodyBold, 12, Muted);
		powerLabel.VerticalAlignment = VerticalAlignment.Center;
		right.AddChild(powerLabel);

		_energyReadout = MakeLabel("9.999", _fontTitle, 34, GoldSoft, true);
		_energyReadout.VerticalAlignment = VerticalAlignment.Center;
		right.AddChild(_energyReadout);

		PanelContainer powerChip = BuildChip(new Color(Gold.R, Gold.G, Gold.B, 0.55f));
		right.AddChild(powerChip);

		Label unit = MakeLabel("KI", _fontBodyBold, 12, GoldSoft);
		unit.VerticalAlignment = VerticalAlignment.Center;
		powerChip.AddChild(unit);
	}

	private void BuildLogo(Control parent)
	{
		VBoxContainer logo = new VBoxContainer
		{
			Position = new Vector2(0.0f, 0.0f),
			Size = new Vector2(620.0f, 300.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		logo.AddThemeConstantOverride("separation", 2);
		parent.AddChild(logo);

		HBoxContainer kickerRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		kickerRow.AddThemeConstantOverride("separation", 10);
		logo.AddChild(kickerRow);

		ColorRect kickerBar = new ColorRect
		{
			Color = Orange,
			CustomMinimumSize = new Vector2(42.0f, 3.0f),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		kickerRow.AddChild(kickerBar);

		Label kicker = MakeLabel("PROTOCOLO ÔMEGA  //  A TERRA EM PERIGO", _fontBodyBold, 14, Gold);
		kickerRow.AddChild(kicker);

		Label title = MakeLabel("GENKI DAMA", _fontTitle, 124, Gold, true);
		title.AddThemeColorOverride("font_outline_color", new Color("3d1200"));
		title.AddThemeConstantOverride("outline_size", 14);
		title.AddThemeColorOverride("font_shadow_color", new Color(0.0f, 0.0f, 0.0f, 0.55f));
		title.AddThemeConstantOverride("shadow_offset_x", 8);
		title.AddThemeConstantOverride("shadow_offset_y", 9);
		title.AddThemeConstantOverride("shadow_outline_size", 4);
		title.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
		logo.AddChild(title);

		HBoxContainer subtitleRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		subtitleRow.AddThemeConstantOverride("separation", 10);
		logo.AddChild(subtitleRow);

		ColorRect tick = new ColorRect
		{
			Color = new Color(Cyan.R, Cyan.G, Cyan.B, 0.85f),
			CustomMinimumSize = new Vector2(5.0f, 24.0f),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		subtitleRow.AddChild(tick);

		Label subtitle = MakeLabel("A ÚLTIMA ESPERANÇA DA TERRA", _fontBodyBold, 23, Cyan);
		subtitleRow.AddChild(subtitle);

		Label description = MakeLabel(
			"Reúna o ki de todos os seres vivos, forme a Genki Dama\ne detenha o Kid Buu antes que o planeta desapareça.",
			_fontBody,
			17,
			new Color(0.86f, 0.92f, 0.97f, 0.86f)
		);

		description.Position = new Vector2(2.0f, 12.0f);
		description.Size = new Vector2(560.0f, 54.0f);
		description.AddThemeConstantOverride("line_spacing", 2);
		logo.AddChild(description);

		Label playHint = MakeLabel("DICA  //  O GATE DE PARTICIPAÇÃO É AJUSTÁVEL EM CONFIGURAÇÕES", _fontBodyBold, 11, new Color(GoldSoft.R, GoldSoft.G, GoldSoft.B, 0.8f));
		logo.AddChild(playHint);
	}

	private void BuildMenuButtons(Control parent)
	{
		VBoxContainer menu = new VBoxContainer
		{
			Name = "MenuButtons",
			Position = new Vector2(0.0f, 338.0f),
			Size = new Vector2(460.0f, 360.0f),
		};

		menu.AddThemeConstantOverride("separation", 8);
		parent.AddChild(menu);

		_firstButton = BuildMenuButton(
			menu,
			"01",
			"INICIAR BATALHA",
			"Assuma o controle de Goku e reúna a energia da Terra",
			Gold,
			OnStartPressed
		);

		BuildMenuButton(
			menu,
			"02",
			"COMO JOGAR",
			"Controles, objetivo e sequência da batalha",
			Cyan,
			() => OpenOverlay(_howToOverlay)
		);

		BuildMenuButton(
			menu,
			"03",
			"CONFIGURAÇÕES",
			"Jogabilidade, câmera, áudio e acessibilidade",
			Cyan,
			() =>
			{
				OpenOverlay(_settingsOverlay);
				RefreshPoseControl();
			}
		);

		BuildMenuButton(
			menu,
			"04",
			"CRÉDITOS",
			"Conheça o projeto e os guerreiros por trás dele",
			GoldSoft,
			() => OpenOverlay(_creditsOverlay)
		);

		BuildMenuButton(
			menu,
			"05",
			"SAIR",
			"Encerrar a transmissão do scouter",
			Danger,
			() => GetTree().Quit()
		);

		BuildMenuButton(
			menu,
			"06",
			"VOLTAR AOS JOGOS",
			"Escolher outro jogo do projeto DBZ",
			Muted,
			() =>
			{
				GameSettings.LastGameId = GameCatalog.GenkiDamaId;
				GameSettings.Save();
				GetTree().ChangeSceneToFile("res://scenes/shell/GameSelect.tscn");
			}
		);
	}

	private Button BuildMenuButton(
		Control parent,
		string index,
		string title,
		string subtitle,
		Color accent,
		System.Action onPressed
	)
	{
		Button button = new Button
		{
			Name = title.Replace(" ", string.Empty),
			CustomMinimumSize = new Vector2(460.0f, 64.0f),
			FocusMode = FocusModeEnum.All,
			MouseDefaultCursorShape = CursorShape.PointingHand,
			MouseFilter = MouseFilterEnum.Stop,
		};

		StyleBoxFlat normal = new StyleBoxFlat
		{
			BgColor = new Color(0.018f, 0.034f, 0.062f, 0.78f),
			BorderColor = new Color(1.0f, 1.0f, 1.0f, 0.08f),
			ContentMarginLeft = 18.0f,
			ContentMarginRight = 16.0f,
			ContentMarginTop = 8.0f,
			ContentMarginBottom = 8.0f,
		};

		normal.BorderWidthLeft = 3;
		normal.BorderWidthTop = 1;
		normal.BorderWidthRight = 1;
		normal.BorderWidthBottom = 1;
		normal.CornerRadiusTopRight = 3;
		normal.CornerRadiusBottomRight = 3;

		StyleBoxFlat hover = new StyleBoxFlat
		{
			BgColor = new Color(0.115f, 0.062f, 0.022f, 0.94f),
			BorderColor = new Color(accent.R, accent.G, accent.B, 0.9f),
			ShadowColor = new Color(accent.R, accent.G, accent.B, 0.18f),
			ShadowSize = 10,
			ContentMarginLeft = 18.0f,
			ContentMarginRight = 16.0f,
			ContentMarginTop = 8.0f,
			ContentMarginBottom = 8.0f,
		};

		hover.BorderWidthLeft = 5;
		hover.BorderWidthTop = 1;
		hover.BorderWidthRight = 1;
		hover.BorderWidthBottom = 1;
		hover.CornerRadiusTopRight = 3;
		hover.CornerRadiusBottomRight = 3;

		StyleBoxFlat focus = new StyleBoxFlat
		{
			BgColor = new Color(0.105f, 0.058f, 0.022f, 0.78f),
			BorderColor = new Color(accent.R, accent.G, accent.B, 0.95f),
			DrawCenter = true,
		};

		focus.BorderWidthLeft = 5;
		focus.BorderWidthTop = 1;
		focus.BorderWidthRight = 1;
		focus.BorderWidthBottom = 1;
		focus.CornerRadiusTopRight = 3;
		focus.CornerRadiusBottomRight = 3;

		button.AddThemeStyleboxOverride("normal", normal);
		button.AddThemeStyleboxOverride("hover", hover);
		button.AddThemeStyleboxOverride("pressed", hover);
		button.AddThemeStyleboxOverride("focus", focus);

		ColorRect accentEdge = new ColorRect
		{
			Color = new Color(accent.R, accent.G, accent.B, 0.62f),
			MouseFilter = MouseFilterEnum.Ignore,
			AnchorTop = 0.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = 0.0f,
			OffsetRight = 3.0f,
		};

		button.AddChild(accentEdge);

		HBoxContainer row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		row.OffsetLeft = 20.0f;
		row.OffsetRight = -18.0f;
		row.OffsetTop = 6.0f;
		row.OffsetBottom = -6.0f;
		row.AddThemeConstantOverride("separation", 10);
		button.AddChild(row);

		Label number = MakeLabel(index, _fontTitle, 27, accent);
		number.CustomMinimumSize = new Vector2(38.0f, 0.0f);
		number.VerticalAlignment = VerticalAlignment.Center;
		number.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.78f);
		row.AddChild(number);

		ColorRect rule = new ColorRect
		{
			Color = new Color(accent.R, accent.G, accent.B, 0.38f),
			CustomMinimumSize = new Vector2(1.0f, 30.0f),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		row.AddChild(rule);

		VBoxContainer labels = new VBoxContainer
		{
			MouseFilter = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			Alignment = BoxContainer.AlignmentMode.Center,
		};

		labels.AddThemeConstantOverride("separation", -1);
		row.AddChild(labels);

		Label titleLabel = MakeLabel(title, _fontBodyBold, 22, Text);
		labels.AddChild(titleLabel);

		Label subtitleLabel = MakeLabel(subtitle, _fontBody, 12, Muted);
		subtitleLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		labels.AddChild(subtitleLabel);

		Label arrow = MakeLabel("›", _fontTitle, 34, accent);
		arrow.VerticalAlignment = VerticalAlignment.Center;
		arrow.CustomMinimumSize = new Vector2(22.0f, 0.0f);
		arrow.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.45f);
		row.AddChild(arrow);

		if (title == "INICIAR BATALHA")
			_startGlyph = arrow;

		button.Pressed += onPressed;
		_menuButtons.Add(button);

		button.FocusEntered += () =>
		{
			_lastFocused = button;
			accentAnimate(button, arrow, accent);
		};

		button.FocusExited += () =>
		{
			Tween tween = CreateTween();
			tween.TweenProperty(arrow, "modulate", new Color(1.0f, 1.0f, 1.0f, 0.45f), 0.15f);
		};

		button.MouseEntered += () =>
		{
			if (!_overlayOpen)
				button.GrabFocus();
		};

		parent.AddChild(button);
		return button;
	}

	private void accentAnimate(Button button, Label arrow, Color accent)
	{
		arrow.Modulate = new Color(accent.R, accent.G, accent.B, 1.0f);

		Tween tween = CreateTween();
		tween.TweenProperty(arrow, "modulate", new Color(1.0f, 1.0f, 1.0f, 0.95f), 0.2f);
	}

	private void BuildMissionPanel()
	{
		HudPanel panel = new HudPanel
		{
			Name = "MissionBriefing",
			Accent = new Color(Gold.R, Gold.G, Gold.B, 0.85f),
			Cut = 16.0f,
			AnchorLeft = 1.0f,
			AnchorRight = 1.0f,
			AnchorTop = 0.0f,
			AnchorBottom = 0.0f,
			OffsetLeft = -488.0f,
			OffsetRight = -96.0f,
			OffsetTop = 102.0f,
			OffsetBottom = 238.0f,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(panel);

		Label kicker = MakeLabel("MISSÃO ATUAL", _fontBodyBold, 12, GoldSoft);
		kicker.Position = new Vector2(24.0f, 14.0f);
		panel.AddChild(kicker);

		Label objective = MakeLabel("DETER O KID BUU", _fontBodyBold, 28, Text, true);
		objective.Position = new Vector2(23.0f, 38.0f);
		panel.AddChild(objective);

		Label detail = MakeLabel(
			"FORJE A GENKI DAMA ANTES DO ÚLTIMO CICLO",
			_fontBody,
			12,
			Muted
		);

		detail.Position = new Vector2(25.0f, 82.0f);
		panel.AddChild(detail);

		HBoxContainer status = new HBoxContainer
		{
			Position = new Vector2(24.0f, 106.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		status.AddThemeConstantOverride("separation", 8);
		panel.AddChild(status);

		Label statusDot = MakeLabel("●", _fontBody, 9, new Color("6bffa0"));
		statusDot.VerticalAlignment = VerticalAlignment.Center;
		status.AddChild(statusDot);

		Label statusText = MakeLabel("ALVO LOCALIZADO  //  AMEAÇA ÔMEGA", _fontBodyBold, 11, new Color("b7e9ff"));
		statusText.VerticalAlignment = VerticalAlignment.Center;
		status.AddChild(statusText);
	}

	private void BuildNetworkInfo()
	{
		// Obter IP local da máquina
		string localIp = GetLocalIpAddress();

		Control networkPanel = new Control
		{
			Name = "NetworkInfo",
			AnchorLeft = 1.0f,
			AnchorRight = 1.0f,
			AnchorTop = 0.0f,
			AnchorBottom = 0.0f,
			OffsetLeft = -488.0f,
			OffsetRight = -96.0f,
			OffsetTop = 250.0f,
			OffsetBottom = 430.0f,
			MouseFilter = MouseFilterEnum.Ignore,
			// Só faz sentido quando o último modo jogado foi REDE LOCAL.
			Visible = GameSettings.SelectedInputMode == InputMode.Network,
		};

		AddChild(networkPanel);

		HudPanel panel = new HudPanel
		{
			Name = "NetworkPanel",
			Accent = new Color(Cyan.R, Cyan.G, Cyan.B, 0.85f),
			Cut = 16.0f,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		networkPanel.AddChild(panel);

		Label kicker = MakeLabel("MODO COOP REDE LOCAL", _fontBodyBold, 11, Cyan);
		kicker.Position = new Vector2(24.0f, 14.0f);
		panel.AddChild(kicker);

		Label ipLabel = MakeLabel(localIp, _fontTitle, 24, Text, true);
		ipLabel.Position = new Vector2(24.0f, 42.0f);
		ipLabel.Size = new Vector2(300.0f, 0.0f);
		panel.AddChild(ipLabel);

		Label hint = MakeLabel(
			"Ao iniciar a batalha, escaneie o QR Code exibido na tela.",
			_fontBody,
			12,
			Muted
		);
		hint.Position = new Vector2(24.0f, 82.0f);
		hint.Size = new Vector2(220.0f, 0.0f);
		hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		panel.AddChild(hint);

		Label hint2 = MakeLabel(
			"Toque na tela para doar energia à Genki Dama",
			_fontBody,
			11,
			GoldSoft
		);
		hint2.Position = new Vector2(24.0f, 126.0f);
		hint2.Size = new Vector2(220.0f, 0.0f);
		hint2.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		panel.AddChild(hint2);
	}

	private string GetLocalIpAddress()
	{
		return NetworkAddress.GetPrimaryLanIPv4()?.ToString() ?? "127.0.0.1";
	}

	private void BuildDragonBallFooter(Control parent)
	{
		VBoxContainer group = new VBoxContainer
		{
			AnchorLeft = 0.0f,
			AnchorRight = 0.0f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = 96.0f,
			OffsetRight = 516.0f,
			OffsetTop = -150.0f,
			OffsetBottom = -68.0f,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		group.AddThemeConstantOverride("separation", 4);
		parent.AddChild(group);

		_dragonBalls = new DragonBallRow
		{
			Name = "MenuDragonBalls",
			CustomMinimumSize = new Vector2(374.0f, 46.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		group.AddChild(_dragonBalls);
		_dragonBalls.SetProgress(1.0f);

		Label caption = MakeLabel(
			"AS SETE ESFERAS DESPERTARAM  //  O DESEJO SERÁ CONCEDIDO",
			_fontBodyBold,
			11,
			new Color(GoldSoft.R, GoldSoft.G, GoldSoft.B, 0.8f)
		);

		group.AddChild(caption);
	}

	private void BuildFooterHints()
	{
		HBoxContainer hints = new HBoxContainer
		{
			AnchorLeft = 0.0f,
			AnchorRight = 0.0f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = 96.0f,
			OffsetRight = 780.0f,
			OffsetTop = -46.0f,
			OffsetBottom = -20.0f,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		hints.AddThemeConstantOverride("separation", 18);
		AddChild(hints);

		AddFooterHint(hints, "ENTER", "CONFIRMAR");
		AddFooterHint(hints, "ESC", "VOLTAR");
		AddFooterHint(hints, "Q", "SAIR");

		Label copyright = MakeLabel(
			"FAN PROJECT  //  GODOT 4.7 + C#  //  SEM FINS COMERCIAIS",
			_fontBody,
			10,
			new Color(Muted.R, Muted.G, Muted.B, 0.7f)
		);

		copyright.AnchorLeft = 1.0f;
		copyright.AnchorRight = 1.0f;
		copyright.AnchorTop = 1.0f;
		copyright.AnchorBottom = 1.0f;
		copyright.OffsetLeft = -560.0f;
		copyright.OffsetRight = -96.0f;
		copyright.OffsetTop = -44.0f;
		copyright.OffsetBottom = -20.0f;
		copyright.HorizontalAlignment = HorizontalAlignment.Right;
		AddChild(copyright);
	}

	private void AddFooterHint(Control parent, string key, string action)
	{
		HBoxContainer hint = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		hint.AddThemeConstantOverride("separation", 6);
		parent.AddChild(hint);

		PanelContainer cap = new PanelContainer
		{
			CustomMinimumSize = new Vector2(44.0f, 24.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		StyleBoxFlat capStyle = new StyleBoxFlat
		{
			BgColor = new Color(0.02f, 0.04f, 0.07f, 0.9f),
			BorderColor = new Color(Gold.R, Gold.G, Gold.B, 0.45f),
			ContentMarginLeft = 6.0f,
			ContentMarginRight = 6.0f,
			ContentMarginTop = 2.0f,
			ContentMarginBottom = 2.0f,
			CornerRadiusTopLeft = 2,
			CornerRadiusTopRight = 2,
			CornerRadiusBottomLeft = 2,
			CornerRadiusBottomRight = 2,
		};

		capStyle.BorderWidthLeft = 1;
		capStyle.BorderWidthTop = 1;
		capStyle.BorderWidthRight = 1;
		capStyle.BorderWidthBottom = 1;
		cap.AddThemeStyleboxOverride("panel", capStyle);

		Label keyLabel = MakeLabel(key, _fontBodyBold, 11, GoldSoft);
		keyLabel.HorizontalAlignment = HorizontalAlignment.Center;
		keyLabel.VerticalAlignment = VerticalAlignment.Center;
		cap.AddChild(keyLabel);
		hint.AddChild(cap);

		Label actionLabel = MakeLabel(action, _fontBody, 11, Muted);
		actionLabel.VerticalAlignment = VerticalAlignment.Center;
		hint.AddChild(actionLabel);
	}

	// --- Sobreposições (como jogar / créditos) ------------------------

	private void BuildOverlays()
	{
		_overlayLayer = new Control
		{
			Name = "Overlays",
			Visible = false,
			MouseFilter = MouseFilterEnum.Stop,
		};

		AddChild(_overlayLayer);
		_overlayLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		(Control Root, VBoxContainer Body) howTo = BuildOverlayBase("BRIEFING DE COMBATE", "COMO JOGAR", Cyan);
		_howToOverlay = howTo.Root;

		AddParagraph(
			howTo.Body,
			"Kid Buu destruiu tudo o que encontrou. A única chance da Terra é reunir a energia de todos os seres vivos e formar uma Genki Dama capaz de apagá-lo de uma vez.",
			16,
			Text
		);

		AddSectionLabel(howTo.Body, "CONTROLES", Gold);

		AddControlRow(howTo.Body, "+", "ADICIONAR ALIADO", "Adiciona uma pessoa com a mão levantada nos modos teclado e misto.", Gold);
		AddControlRow(howTo.Body, "-", "REMOVER ALIADO", "Remove uma pessoa da corrente de ki nos modos teclado e misto.", Gold);
		AddControlRow(howTo.Body, "R", "RESETAR", "Zera a contagem de aliados e a energia reunida.", Gold);
		AddControlRow(howTo.Body, "F5", "REINICIAR", "Recomeça a batalha desde o início.", Cyan);
		AddControlRow(howTo.Body, "ESC", "VOLTAR", "Fecha esta janela ou volta ao menu.", Cyan);

		AddSectionLabel(howTo.Body, "GATE DE PARTICIPAÇÃO", GoldSoft);

		AddParagraph(
			howTo.Body,
			"A energia só é contabilizada durante o carregamento. O padrão exige pelo menos 4 pessoas e 70% delas com as mãos levantadas; sem isso, a barra para em 85%. Esses valores podem ser ajustados em Configurações.",
			15,
			Muted
		);

		AddSectionLabel(howTo.Body, "SEQUÊNCIA", GoldSoft);

		AddParagraph(
			howTo.Body,
			"Assista à chegada de Buu e ao pedido de Goku. Quando o carregamento começar, levante as mãos para a câmera ou use + no modo teclado. No modo misto, as duas contagens se somam. Ao cumprir o gate, a barra chega a 100%, Goku lança a Genki Dama e a batalha segue até o impacto final.",
			15,
			Muted
		);

		AddOverlayFooter(howTo.Body, Cyan);

		_settingsOverlay = BuildSettingsOverlay().Root;
		_creditsOverlay = BuildCreditsOverlay().Root;
		_startModeOverlay = BuildStartModeOverlay().Root;
	}

	private void AddOverlayFooter(VBoxContainer body, Color accent)
	{
		body.AddChild(new Control
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore,
		});

		Button close = BuildSimpleButton("VOLTAR AO MENU", accent);
		close.Name = "CloseButton";
		close.Pressed += CloseOverlays;
		body.AddChild(close);
	}

	private Button BuildSimpleButton(string text, Color accent)
	{
		Button button = new Button
		{
			Text = text,
			CustomMinimumSize = new Vector2(240.0f, 48.0f),
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
			FocusMode = FocusModeEnum.All,
			MouseDefaultCursorShape = CursorShape.PointingHand,
			Alignment = HorizontalAlignment.Center,
		};

		button.AddThemeFontOverride("font", _fontBodyBold);
		button.AddThemeFontSizeOverride("font_size", 16);
		button.AddThemeColorOverride("font_color", new Color(0.02f, 0.03f, 0.05f));
		button.AddThemeColorOverride("font_hover_color", new Color(0.02f, 0.03f, 0.05f));
		button.AddThemeColorOverride("font_pressed_color", new Color(0.02f, 0.03f, 0.05f));
		button.AddThemeColorOverride("font_focus_color", new Color(0.02f, 0.03f, 0.05f));

		StyleBoxFlat normal = new StyleBoxFlat
		{
			BgColor = new Color(accent.R, accent.G, accent.B, 0.9f),
			BorderColor = new Color(1.0f, 1.0f, 1.0f, 0.35f),
			ContentMarginLeft = 18.0f,
			ContentMarginRight = 18.0f,
			CornerRadiusTopLeft = 3,
			CornerRadiusTopRight = 3,
			CornerRadiusBottomLeft = 3,
			CornerRadiusBottomRight = 3,
		};

		normal.BorderWidthLeft = 1;
		normal.BorderWidthTop = 1;
		normal.BorderWidthRight = 1;
		normal.BorderWidthBottom = 1;

		StyleBoxFlat hover = (StyleBoxFlat)normal.Duplicate();
		hover.BgColor = accent.Lightened(0.22f);
		hover.ShadowColor = new Color(accent.R, accent.G, accent.B, 0.35f);
		hover.ShadowSize = 12;

		StyleBoxFlat focus = new StyleBoxFlat
		{
			BgColor = Colors.Transparent,
			BorderColor = new Color(1.0f, 1.0f, 1.0f, 0.9f),
			DrawCenter = false,
		};

		focus.BorderWidthLeft = 2;
		focus.BorderWidthTop = 2;
		focus.BorderWidthRight = 2;
		focus.BorderWidthBottom = 2;
		focus.CornerRadiusTopLeft = 3;
		focus.CornerRadiusTopRight = 3;
		focus.CornerRadiusBottomLeft = 3;
		focus.CornerRadiusBottomRight = 3;

		button.AddThemeStyleboxOverride("normal", normal);
		button.AddThemeStyleboxOverride("hover", hover);
		button.AddThemeStyleboxOverride("pressed", hover);
		button.AddThemeStyleboxOverride("focus", focus);
		return button;
	}

	private (Control Root, VBoxContainer Body) BuildOverlayBase(string kickerText, string titleText, Color accent)
	{
		Control root = new Control
		{
			Name = titleText.Replace(" ", string.Empty),
			Visible = false,
			MouseFilter = MouseFilterEnum.Stop,
		};

		_overlayLayer.AddChild(root);
		root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		ColorRect dim = new ColorRect
		{
			Color = new Color(0.0f, 0.01f, 0.03f, 0.78f),
			MouseFilter = MouseFilterEnum.Stop,
		};

		root.AddChild(dim);
		dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		HudPanel panel = new HudPanel
		{
			Name = "Panel",
			Accent = accent,
			Cut = 24.0f,
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 0.5f,
			AnchorBottom = 0.5f,
			OffsetLeft = -520.0f,
			OffsetRight = 520.0f,
			OffsetTop = -380.0f,
			OffsetBottom = 380.0f,
		};

		root.AddChild(panel);

		MarginContainer margin = new MarginContainer
		{
			Name = "Margin",
			MouseFilter = MouseFilterEnum.Ignore,
		};

		margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		margin.AddThemeConstantOverride("margin_left", 48);
		margin.AddThemeConstantOverride("margin_right", 48);
		margin.AddThemeConstantOverride("margin_top", 36);
		margin.AddThemeConstantOverride("margin_bottom", 32);
		panel.AddChild(margin);

		VBoxContainer body = new VBoxContainer
		{
			Name = "Body",
			MouseFilter = MouseFilterEnum.Ignore,
		};

		body.AddThemeConstantOverride("separation", 10);
		margin.AddChild(body);

		Label kicker = MakeLabel(kickerText, _fontBodyBold, 12, accent);
		body.AddChild(kicker);

		Label title = MakeLabel(titleText, _fontTitle, 54, Text, true);
		title.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.8f));
		title.AddThemeConstantOverride("outline_size", 8);
		body.AddChild(title);

		ColorRect divider = new ColorRect
		{
			Color = new Color(accent.R, accent.G, accent.B, 0.35f),
			CustomMinimumSize = new Vector2(0.0f, 1.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		body.AddChild(divider);

		body.AddChild(new Control { CustomMinimumSize = new Vector2(0.0f, 2.0f) });

		return (root, body);
	}

	private (Control Root, VBoxContainer Body) BuildCreditsOverlay()
	{
		(Control root, VBoxContainer body) = BuildOverlayBase("FICHA DE MISSÃO", "CRÉDITOS", GoldSoft);

		AddSectionLabel(body, "UM FAN PROJECT DE DRAGON BALL Z", Gold);

		AddParagraph(
			body,
			"Genki Dama é uma demonstração técnica criada com Godot 4.7 e C#. Toda a interface, os efeitos de ki e a sequência de combate foram construídos para homenagear o arco de Majin Buu.",
			16,
			Text
		);

		AddSectionLabel(body, "EQUIPE", GoldSoft);

		AddCreditRow(body, "DIREÇÃO E CÓDIGO", "Projeto Genki Dama");
		AddCreditRow(body, "ENGINE", "Godot 4.7 + .NET 8 / C#");
		AddCreditRow(body, "CENÁRIO 3D", "Kame House + Goku + Kid Buu");
		AddCreditRow(body, "TRILHA E VOZES", "Dragon Ball Z");
		AddCreditRow(body, "TIPOGRAFIA", "Bangers & Rajdhani  //  SIL Open Font License");

		AddSectionLabel(body, "AVISO", Danger);

		AddParagraph(
			body,
			"Dragon Ball Z e todos os personagens pertencem a Bird Studio, Shueisha e Toei Animation. Este é um projeto de fãs, gratuito e sem fins comerciais.",
			13,
			Muted
		);

		AddCreditRow(body, "VERSÃO", "1.0  //  MENU + SEQUÊNCIA DE BATALHA");

		AddOverlayFooter(body, GoldSoft);

		return (root, body);
	}

	private (Control Root, VBoxContainer Body) BuildStartModeOverlay()
	{
		(Control root, VBoxContainer body) = BuildOverlayBase(
			"MODO DE ENTRADA",
			"INICIAR BATALHA",
			Gold
		);

		AddParagraph(
			body,
			"Escolha como a participação será contada nesta partida. O modo escolhido fica salvo para a próxima vez.",
			14,
			Muted
		);

		_lastModeLabel = MakeLabel("", _fontBodyBold, 12, GoldSoft);
		body.AddChild(_lastModeLabel);

		AddStartModeRow(
			body,
			InputMode.Camera,
			"CÂMERA",
			"Usa apenas o serviço de pose. Ideal para a operação pública.",
			Gold
		);

		AddStartModeRow(
			body,
			InputMode.Keyboard,
			"TECLADO",
			"Usa apenas +, - e R. Ideal para testar o gate e a sequência sem câmera.",
			Cyan
		);

		AddStartModeRow(
			body,
			InputMode.CameraKeyboard,
			"CÂMERA + TECLADO",
			"Soma a câmera à contagem manual. Útil para ensaios com poucas pessoas.",
			GoldSoft
		);

		AddStartModeRow(
			body,
			InputMode.Network,
			"REDE LOCAL",
			"Vários dispositivos se conectam via Wi-Fi (escaneie o QR Code na tela). Cada um doa energia independente.",
			new Color("00ffcc")
		);

		AddOverlayFooter(body, Gold);

		root.Name = "StartModeOverlay";

		return (root, body);
	}

	private void AddStartModeRow(
		VBoxContainer body,
		InputMode mode,
		string title,
		string description,
		Color accent
	)
	{
		AddSectionLabel(body, title, accent);
		AddParagraph(body, description, 13, Muted);

		Button button = BuildSimpleButton($"INICIAR  //  {title}", accent);
		button.Name = $"Start{InputModeInfo.ToId(mode)}";
		button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		button.CustomMinimumSize = new Vector2(0.0f, 46.0f);
		button.Pressed += () => BeginBattle(mode);
		body.AddChild(button);
	}

	private (Control Root, VBoxContainer Body) BuildSettingsOverlay()
	{
		(Control root, VBoxContainer body) = BuildOverlayBase(
			"PREFERÊNCIAS",
			"CONFIGURAÇÕES",
			Cyan
		);

		AddParagraph(
			body,
			"Alterações de jogabilidade valem para a próxima batalha. Áudio e acessibilidade também podem ser ajustados durante o menu. Câmera e área de participação são aplicadas imediatamente pelo serviço de pose.",
			13,
			Muted
		);

		ScrollContainer scroll = new ScrollContainer
		{
			Name = "SettingsScroll",
			SizeFlagsVertical = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(0.0f, 420.0f),
			MouseFilter = MouseFilterEnum.Stop,
		};

		body.AddChild(scroll);

		VBoxContainer content = new VBoxContainer
		{
			Name = "SettingsContent",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		content.AddThemeConstantOverride("separation", 4);
		scroll.AddChild(content);

		AddCameraSection(content);

		AddSectionLabel(content, "JOGABILIDADE", Gold);

		AddSettingsToggle(
			content,
			"GATE DE PARTICIPAÇÃO",
			"Exige um número mínimo de pessoas e uma porcentagem com as mãos levantadas.",
			GameSettings.ParticipationGateEnabled,
			value =>
			{
				GameSettings.ParticipationGateEnabled = value;
				SaveSettings();
			}
		);

		AddSettingsSlider(
			content,
			"MÍNIMO DE PESSOAS",
			"Pessoas necessárias para liberar o teto de 100%.",
			1.0f,
			30.0f,
			1.0f,
			GameSettings.MinPeople,
			value => $"{value:0}",
			value =>
			{
				GameSettings.MinPeople = Mathf.RoundToInt(value);
				SaveSettings();
			}
		);

		AddSettingsSlider(
			content,
			"PARTICIPAÇÃO MÍNIMA",
			"Porcentagem das pessoas detectadas que precisam estar com as mãos levantadas.",
			40.0f,
			100.0f,
			5.0f,
			GameSettings.MinParticipation * 100.0f,
			value => $"{value:0}%",
			value =>
			{
				GameSettings.MinParticipation = value / 100.0f;
				SaveSettings();
			}
		);

		AddSettingsSlider(
			content,
			"TETO BLOQUEADO",
			"Onde a barra para enquanto o gate não for cumprido.",
			50.0f,
			100.0f,
			5.0f,
			GameSettings.LockedCap * 100.0f,
			value => $"{value:0}%",
			value =>
			{
				GameSettings.LockedCap = value / 100.0f;
				SaveSettings();
			}
		);

		AddSettingsSlider(
			content,
			"PESSOAS EFETIVAS MÁXIMAS",
			"Limite de pessoas que aceleram a carga; o restante continua contando na HUD.",
			1.0f,
			30.0f,
			1.0f,
			GameSettings.MaxEffectivePeople,
			value => $"{value:0}",
			value =>
			{
				GameSettings.MaxEffectivePeople = Mathf.RoundToInt(value);
				SaveSettings();
			}
		);

		AddSettingsSlider(
			content,
			"TAXA POR PESSOA",
			"Energia por pessoa por segundo. Valores altos enchem a barra mais rápido.",
			2.0f,
			20.0f,
			1.0f,
			GameSettings.RatePerPerson * 100.0f,
			value => $"{value / 100.0f:0.00}",
			value =>
			{
				GameSettings.RatePerPerson = value / 100.0f;
				SaveSettings();
			}
		);

		AddSectionLabel(content, "USABILIDADE", GoldSoft);

		AddSettingsSlider(
			content,
			"VOLUME GERAL",
			"Volume de todos os canais.",
			0.0f,
			100.0f,
			5.0f,
			GameSettings.MasterVolume * 100.0f,
			value => $"{value:0}%",
			value =>
			{
				GameSettings.MasterVolume = value / 100.0f;
				GameSettings.ApplyAudio();
				SaveSettings();
			}
		);

		AddSettingsSlider(
			content,
			"VOLUME DA MÚSICA",
			"Trilha sonora de fundo.",
			0.0f,
			100.0f,
			5.0f,
			GameSettings.MusicVolume * 100.0f,
			value => $"{value:0}%",
			value =>
			{
				GameSettings.MusicVolume = value / 100.0f;
				GameSettings.ApplyAudio();
				SaveSettings();
			}
		);

		AddSettingsSlider(
			content,
			"VOLUME DAS VOZES",
			"Falas de Goku e Kid Buu.",
			0.0f,
			100.0f,
			5.0f,
			GameSettings.VoiceVolume * 100.0f,
			value => $"{value:0}%",
			value =>
			{
				GameSettings.VoiceVolume = value / 100.0f;
				GameSettings.ApplyAudio();
				SaveSettings();
			}
		);

		AddSettingsToggle(
			content,
			"PAINEL DO SENSOR",
			"Exibe o painel com pessoas detectadas, mãos levantadas e estado do gate.",
			GameSettings.ShowSensorPanel,
			value =>
			{
				GameSettings.ShowSensorPanel = value;
				SaveSettings();
			}
		);

		AddSettingsToggle(
			content,
			"LEGENDAS",
			"Exibe legendas das falas durante a batalha.",
			GameSettings.ShowSubtitles,
			value =>
			{
				GameSettings.ShowSubtitles = value;
				SaveSettings();
			}
		);

		AddSettingsToggle(
			content,
			"REDUZIR MOVIMENTO",
			"Remove linhas de velocidade, raios e animações mais intensas da HUD e do menu.",
			GameSettings.ReduceMotion,
			value =>
			{
				GameSettings.ReduceMotion = value;
				SaveSettings();
				ApplyMenuMotion();
			}
		);

		AddSettingsToggle(
			content,
			"REDUZIR FLASHES",
			"Evita flashes de tela cheia, mantendo o restante do feedback visual.",
			GameSettings.ReduceFlashing,
			value =>
			{
				GameSettings.ReduceFlashing = value;
				SaveSettings();
			}
		);

		AddSettingsToggle(
			content,
			"MODO CALMO",
			"Sem flashes, áudio reduzido e sem pressão de tempo. Ideal para neurodivergência e ansiedade.",
			GameSettings.CalmMode,
			value =>
			{
				GameSettings.CalmMode = value;
				SaveSettings();
				ApplyCalmMode();
			}
		);

		Button reset = BuildSimpleButton("RESTAURAR PADRÕES", Gold);
		reset.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		reset.Pressed += ResetSettings;
		content.AddChild(reset);

		AddOverlayFooter(body, Cyan);

		return (root, body);
	}

	private void ResetSettings()
	{
		GameSettings.ResetToDefaults();
		GameSettings.ApplyAudio();
		ApplyMenuMotion();
		Callable.From(RebuildSettingsOverlay).CallDeferred();
	}

	private void RebuildSettingsOverlay()
	{
		if (_settingsOverlay != null)
		{
			_settingsOverlay.QueueFree();
			_settingsOverlay = null;
		}

		_settingsOverlay = BuildSettingsOverlay().Root;
		ApplyMenuMotion();
		OpenOverlay(_settingsOverlay);
		RefreshPoseControl();
	}

	private void ApplyMenuMotion()
	{
		if (_backdrop != null)
			_backdrop.ReduceMotion = GameSettings.ReduceMotion;

		if (_orb != null)
			_orb.ReduceMotion = GameSettings.ReduceMotion;
	}

	private void ApplyCalmMode()
	{
		if (_backdrop != null)
			_backdrop.ReduceMotion = GameSettings.CalmMode || GameSettings.ReduceMotion;

		if (_orb != null)
			_orb.ReduceMotion = GameSettings.CalmMode || GameSettings.ReduceMotion;

		GD.Print($"MainMenu: Modo calmo {(GameSettings.CalmMode ? "ativado" : "desativado")}.");
	}

	private void AddCameraSection(VBoxContainer parent)
	{
		AddSectionLabel(parent, "CÂMERA", Gold);

		HBoxContainer row = new HBoxContainer
		{
			CustomMinimumSize = new Vector2(0.0f, 44.0f),
		};

		row.AddThemeConstantOverride("separation", 12);
		parent.AddChild(row);

		VBoxContainer texts = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		texts.AddThemeConstantOverride("separation", 0);
		row.AddChild(texts);

		texts.AddChild(MakeLabel("CÂMERA DE CAPTURA", _fontBodyBold, 15, Text));

		Label description = MakeLabel(
			"Usada pelo serviço de pose. Trocar de câmera reinicia o rastreamento.",
			_fontBody,
			12,
			Muted
		);

		description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		texts.AddChild(description);

		_cameraSelect = new OptionButton
		{
			CustomMinimumSize = new Vector2(220.0f, 32.0f),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			FocusMode = FocusModeEnum.All,
			Disabled = true,
		};

		_cameraSelect.AddThemeFontOverride("font", _fontBody);
		_cameraSelect.AddItem("Serviço offline");
		_cameraSelect.ItemSelected += OnCameraSelected;
		row.AddChild(_cameraSelect);

		HBoxContainer actions = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		actions.AddThemeConstantOverride("separation", 8);
		parent.AddChild(actions);

		Button refresh = BuildSimpleButton("ATUALIZAR CÂMERAS", Cyan);
		refresh.CustomMinimumSize = new Vector2(200.0f, 40.0f);
		refresh.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		refresh.Pressed += RefreshPoseControl;
		actions.AddChild(refresh);

		_calibrateButton = BuildSimpleButton("CALIBRAR ÁREA", Gold);
		_calibrateButton.CustomMinimumSize = new Vector2(200.0f, 40.0f);
		_calibrateButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_calibrateButton.Disabled = true;
		_calibrateButton.Pressed += OnCalibratePressed;
		actions.AddChild(_calibrateButton);

		_cameraStatus = MakeLabel(
			"SERVIÇO DE POSE: verificando...",
			_fontBodyBold,
			12,
			Muted
		);

		_cameraStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		parent.AddChild(_cameraStatus);

		_roiStatus = MakeLabel("ÁREA DE PARTICIPAÇÃO: --", _fontBody, 12, Muted);
		_roiStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		parent.AddChild(_roiStatus);
	}

	private bool IsCameraUiValid()
	{
		return _cameraSelect != null
			&& GodotObject.IsInstanceValid(_cameraSelect)
			&& _cameraStatus != null
			&& GodotObject.IsInstanceValid(_cameraStatus)
			&& _roiStatus != null
			&& GodotObject.IsInstanceValid(_roiStatus)
			&& _calibrateButton != null
			&& GodotObject.IsInstanceValid(_calibrateButton)
			&& _settingsOverlay != null
			&& _settingsOverlay.Visible;
	}

	private void SetCameraControlsEnabled(bool enabled)
	{
		if (_cameraSelect != null && GodotObject.IsInstanceValid(_cameraSelect))
			_cameraSelect.Disabled = !enabled;

		if (_calibrateButton != null && GodotObject.IsInstanceValid(_calibrateButton))
			_calibrateButton.Disabled = !enabled;
	}

	private void RefreshPoseControl()
	{
		if (!IsCameraUiValid())
			return;

		// Garante que o serviço de pose está rodando
		EnsurePoseServiceRunning();

		SetCameraControlsEnabled(false);
		_cameraStatus.Text = "SERVIÇO DE POSE: verificando...";
		_cameraStatus.AddThemeColorOverride("font_color", Muted);
		_roiStatus.Text = "ÁREA DE PARTICIPAÇÃO: --";

		PoseControlRequest(
			"/status",
			"GET",
			"",
			payload =>
			{
				if (!IsCameraUiValid())
					return;

				string status = payload.TryGetProperty("status", out JsonElement statusValue)
					? statusValue.GetString() ?? "?"
					: "?";
				int detected = payload.TryGetProperty("detected", out JsonElement detectedValue)
					? detectedValue.GetInt32()
					: 0;
				int raised = payload.TryGetProperty("raised", out JsonElement raisedValue)
					? raisedValue.GetInt32()
					: 0;

				_cameraStatus.Text =
					$"SERVIÇO ONLINE · {status.ToUpperInvariant()} · "
					+ $"{detected} pessoas · {raised} com as mãos";

				_cameraStatus.AddThemeColorOverride(
					"font_color",
					status == "offline" ? Danger : GoldSoft
				);

				if (
					payload.TryGetProperty("roi", out JsonElement roi)
					&& roi.ValueKind == JsonValueKind.Array
					&& roi.GetArrayLength() == 4
				)
				{
					float[] values = new float[4];
					int index = 0;

					foreach (JsonElement component in roi.EnumerateArray())
					{
						if (index < values.Length)
							values[index++] = component.GetSingle();
					}

					float x = values[0] * 100.0f;
					float y = values[1] * 100.0f;
					float width = values[2] * 100.0f;
					float height = values[3] * 100.0f;

					_roiStatus.Text =
						$"ÁREA: x {x:0}% · y {y:0}% · "
						+ $"largura {width:0}% · altura {height:0}%";
				}

				RefreshCameras();
			},
			ShowPoseOffline
		);
	}

	private void EnsurePoseServiceRunning()
	{
		// Se já temos um manager e o processo está vivo, não faz nada
		if (_poseServiceManager != null && GodotObject.IsInstanceValid(_poseServiceManager))
		{
			// Verifica se o processo interno ainda está rodando via reflection
			// Como não temos acesso direto, assumimos que se o nó existe, está ok
			return;
		}

		// Cria novo PoseServiceManager
		var poseManager = new PoseServiceManager
		{
			Name = "PoseServiceManager",
			AutoStart = true,
			AutoStop = true,
			StartupDelaySeconds = 0.5f, // Mais rápido no refresh manual
			PoseServiceArgs = GameCatalog.BuildPoseArgs(GameCatalog.Find(GameCatalog.GenkiDamaId))
		};

		AddChild(poseManager);
		_poseServiceManager = poseManager;
		
		GD.Print("MainMenu: PoseServiceManager iniciado via refresh de câmeras.");
	}

	private void RefreshCameras()
	{
		if (!IsCameraUiValid())
			return;

		PoseControlRequest(
			"/cameras",
			"GET",
			"",
			payload =>
			{
				if (!IsCameraUiValid())
					return;

				int current = payload.TryGetProperty("current", out JsonElement currentValue)
					? currentValue.GetInt32()
					: 0;

				_cameraIndices.Clear();
				_cameraSelect.Clear();

				if (
					payload.TryGetProperty("cameras", out JsonElement cameras)
					&& cameras.ValueKind == JsonValueKind.Array
				)
				{
					foreach (JsonElement camera in cameras.EnumerateArray())
					{
						if (
							!camera.TryGetProperty("index", out JsonElement indexValue)
							|| !indexValue.TryGetInt32(out int cameraIndex)
						)
							continue;

						_cameraIndices.Add(cameraIndex);
						_cameraSelect.AddItem($"Câmera {cameraIndex}");
					}
				}

				_suppressCameraSelection = true;

				if (_cameraIndices.Count == 0)
				{
					_cameraSelect.AddItem("Nenhuma câmera encontrada");
					_cameraSelect.Selected = 0;
					_cameraSelect.Disabled = true;
					_calibrateButton.Disabled = true;
				}
				else
				{
					int selected = _cameraIndices.IndexOf(current);
					_cameraSelect.Selected = selected >= 0 ? selected : 0;
					_cameraSelect.Disabled = false;
					_calibrateButton.Disabled = false;
				}

				_suppressCameraSelection = false;
			},
			error =>
			{
				ShowPoseOffline(error);
			}
		);
	}

	private void OnCameraSelected(long index)
	{
		if (_suppressCameraSelection || !IsCameraUiValid())
			return;

		// Garante que o serviço está rodando antes de trocar de câmera
		EnsurePoseServiceRunning();

		int selected = (int)index;
		if (selected < 0 || selected >= _cameraIndices.Count)
			return;

		int camera = _cameraIndices[selected];
		SetCameraControlsEnabled(false);
		_cameraStatus.Text = $"SELECIONANDO CÂMERA {camera}...";
		_cameraStatus.AddThemeColorOverride("font_color", Muted);

		PoseControlRequest(
			"/camera",
			"POST",
			$"{{\"index\":{camera}}}",
			_ =>
			{
				if (!IsCameraUiValid())
					return;

				_cameraStatus.Text = $"TROCANDO PARA A CÂMERA {camera}...";
				GetTree().CreateTimer(0.8).Timeout += RefreshPoseControl;
			},
			error =>
			{
				if (!IsCameraUiValid())
					return;

				_cameraStatus.Text = $"FALHA AO TROCAR DE CÂMERA · {error}";
				_cameraStatus.AddThemeColorOverride("font_color", Danger);
				SetCameraControlsEnabled(true);
			}
		);
	}

	private void OnCalibratePressed()
	{
		if (!IsCameraUiValid())
			return;

		// Garante que o serviço está rodando antes de calibrar
		EnsurePoseServiceRunning();

		SetCameraControlsEnabled(false);
		_cameraStatus.Text = "ABRINDO A JANELA DE CALIBRAÇÃO NO SERVIÇO...";
		_cameraStatus.AddThemeColorOverride("font_color", Muted);

		PoseControlRequest(
			"/calibrate",
			"POST",
			"{}",
			_ =>
			{
				if (!IsCameraUiValid())
					return;

				_cameraStatus.Text =
					"CALIBRAÇÃO ABERTA: arraste na janela do serviço. "
					+ "Enter salva e Esc cancela.";
				_cameraStatus.AddThemeColorOverride("font_color", GoldSoft);
				GetTree().CreateTimer(1.2).Timeout += RefreshPoseControl;
			},
			error =>
			{
				if (!IsCameraUiValid())
					return;

				_cameraStatus.Text = $"FALHA AO ABRIR CALIBRAÇÃO · {error}";
				_cameraStatus.AddThemeColorOverride("font_color", Danger);
				SetCameraControlsEnabled(true);
			}
		);
	}

	private void ShowPoseOffline(string message)
	{
		if (!IsCameraUiValid())
			return;

		_cameraIndices.Clear();
		_suppressCameraSelection = true;
		_cameraSelect.Clear();
		_cameraSelect.AddItem("Serviço offline");
		_cameraSelect.Selected = 0;
		_cameraSelect.Disabled = true;
		_suppressCameraSelection = false;

		_calibrateButton.Disabled = true;

		_cameraStatus.Text = $"SERVIÇO DE POSE OFFLINE · {message}";
		_cameraStatus.AddThemeColorOverride("font_color", Danger);
		_roiStatus.Text =
			"Inicie tools/run_pose_service.py para liberar câmera e área de participação.";
		_roiStatus.AddThemeColorOverride("font_color", Muted);
	}

	private Color ScouterColor()
	{
		return _scouterState switch
		{
			"ok" => new Color("6bffa0"),
			"warming_up" => GoldSoft,
			"stale" => Orange,
			_ => Danger,
		};
	}

	private void RefreshScouterStatus()
	{
		if (_scouterStatusLabel == null || !GodotObject.IsInstanceValid(_scouterStatusLabel))
			return;

		_scouterPolling = true;

		PoseControlRequest(
			"/status",
			"GET",
			"",
			payload =>
			{
				_scouterPolling = false;

				if (_scouterStatusLabel == null || !GodotObject.IsInstanceValid(_scouterStatusLabel))
					return;

				string status = payload.TryGetProperty("status", out JsonElement statusValue)
					? statusValue.GetString() ?? "offline"
					: "offline";
				int detected = payload.TryGetProperty("detected", out JsonElement detectedValue)
					? detectedValue.GetInt32()
					: 0;
				int raised = payload.TryGetProperty("raised", out JsonElement raisedValue)
					? raisedValue.GetInt32()
					: 0;

				_scouterState = status;

				_scouterStatusLabel.Text = status switch
				{
					"ok" when detected > 0 => $"SENSOR  //  ONLINE · {raised}/{detected}",
					"ok" => "SENSOR  //  ONLINE",
					"warming_up" => "SENSOR  //  AQUECENDO",
					"stale" => "SENSOR  //  SINAL INSTÁVEL",
					_ => "SENSOR  //  OFFLINE",
				};

				_scouterStatusLabel.AddThemeColorOverride("font_color", ScouterColor());
			},
			_ =>
			{
				_scouterPolling = false;

				if (_scouterStatusLabel == null || !GodotObject.IsInstanceValid(_scouterStatusLabel))
					return;

				_scouterState = "offline";
				_scouterStatusLabel.Text = "SENSOR  //  OFFLINE";
				_scouterStatusLabel.AddThemeColorOverride("font_color", Danger);
			}
		);
	}

	private void PoseControlRequest(
		string path,
		string method,
		string body,
		Action<JsonElement> onSuccess,
		Action<string> onError
	)
	{
		HttpRequest request = new HttpRequest
		{
			Timeout = 3.0f,
		};

		AddChild(request);

		request.RequestCompleted += (result, responseCode, _headers, responseBody) =>
		{
			try
			{
				if ((HttpRequest.Result)result != HttpRequest.Result.Success)
				{
					onError($"sem resposta do serviço ({result})");
					return;
				}

				string text = Encoding.UTF8.GetString(responseBody);

				using JsonDocument document = JsonDocument.Parse(text);
				JsonElement payload = document.RootElement.Clone();

				if (responseCode >= 400)
				{
					string detail = payload.TryGetProperty("error", out JsonElement error)
						? error.GetString() ?? $"HTTP {responseCode}"
						: $"HTTP {responseCode}";

					onError(detail);
					return;
				}

				onSuccess(payload);
			}
			catch (Exception error)
			{
				onError(error.Message);
			}
			finally
			{
				request.QueueFree();
			}
		};

		HttpClient.Method httpMethod = method == "POST"
			? HttpClient.Method.Post
			: HttpClient.Method.Get;

		Error errorCode = request.Request(
			$"{PoseControlBase}{path}",
			new[] { "Content-Type: application/json" },
			httpMethod,
			body
		);

		if (errorCode != Error.Ok)
		{
			request.QueueFree();
			onError($"falha ao abrir HTTP ({errorCode})");
		}
	}

	private void AddSettingsToggle(
		VBoxContainer parent,
		string title,
		string description,
		bool value,
		System.Action<bool> onChange
	)
	{
		HBoxContainer row = new HBoxContainer
		{
			CustomMinimumSize = new Vector2(0.0f, 42.0f),
		};

		row.AddThemeConstantOverride("separation", 12);
		parent.AddChild(row);

		VBoxContainer texts = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		texts.AddThemeConstantOverride("separation", 0);
		row.AddChild(texts);

		Label titleLabel = MakeLabel(title, _fontBodyBold, 15, Text);
		texts.AddChild(titleLabel);

		Label descriptionLabel = MakeLabel(description, _fontBody, 12, Muted);
		descriptionLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		texts.AddChild(descriptionLabel);

		CheckBox toggle = new CheckBox
		{
			ButtonPressed = value,
			CustomMinimumSize = new Vector2(48.0f, 30.0f),
			FocusMode = FocusModeEnum.All,
			MouseFilter = MouseFilterEnum.Stop,
		};

		toggle.AddThemeFontOverride("font", _fontBody);
		toggle.Toggled += pressed => onChange(pressed);
		row.AddChild(toggle);
	}

	private void AddSettingsSlider(
		VBoxContainer parent,
		string title,
		string description,
		float min,
		float max,
		float step,
		float value,
		System.Func<float, string> format,
		System.Action<float> onChange
	)
	{
		HBoxContainer row = new HBoxContainer
		{
			CustomMinimumSize = new Vector2(0.0f, 44.0f),
		};

		row.AddThemeConstantOverride("separation", 12);
		parent.AddChild(row);

		VBoxContainer texts = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		texts.AddThemeConstantOverride("separation", 0);
		row.AddChild(texts);

		Label titleLabel = MakeLabel(title, _fontBodyBold, 15, Text);
		texts.AddChild(titleLabel);

		Label descriptionLabel = MakeLabel(description, _fontBody, 12, Muted);
		descriptionLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		texts.AddChild(descriptionLabel);

		HBoxContainer controls = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		controls.AddThemeConstantOverride("separation", 8);
		row.AddChild(controls);

		HSlider slider = new HSlider
		{
			MinValue = min,
			MaxValue = max,
			Step = step,
			Value = value,
			CustomMinimumSize = new Vector2(210.0f, 24.0f),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			FocusMode = FocusModeEnum.All,
		};

		Label valueLabel = MakeLabel(format(value), _fontBodyBold, 13, GoldSoft);

		valueLabel.CustomMinimumSize = new Vector2(70.0f, 0.0f);
		valueLabel.HorizontalAlignment = HorizontalAlignment.Right;
		valueLabel.SizeFlagsVertical = SizeFlags.ShrinkCenter;

		slider.ValueChanged += changed =>
		{
			valueLabel.Text = format((float)changed);
			onChange((float)changed);
		};

		controls.AddChild(slider);
		controls.AddChild(valueLabel);
	}

	private static void SaveSettings()
	{
		GameSettings.Save();
	}

	private void AddSectionLabel(VBoxContainer body, string text, Color color)
	{
		Label label = MakeLabel(text, _fontBodyBold, 12, color);
		body.AddChild(label);
	}

	private void AddParagraph(VBoxContainer body, string text, int size, Color color)
	{
		Label label = MakeLabel(text, _fontBody, size, color);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		body.AddChild(label);
	}

	private void AddControlRow(VBoxContainer body, string key, string title, string description, Color accent)
	{
		HBoxContainer row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 14);
		body.AddChild(row);

		PanelContainer cap = new PanelContainer
		{
			CustomMinimumSize = new Vector2(56.0f, 36.0f),
			SizeFlagsVertical = SizeFlags.ShrinkBegin,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		StyleBoxFlat capStyle = new StyleBoxFlat
		{
			BgColor = new Color(0.025f, 0.05f, 0.085f, 0.95f),
			BorderColor = new Color(accent.R, accent.G, accent.B, 0.55f),
			ContentMarginLeft = 6.0f,
			ContentMarginRight = 6.0f,
			ContentMarginTop = 2.0f,
			ContentMarginBottom = 2.0f,
			CornerRadiusTopLeft = 3,
			CornerRadiusTopRight = 3,
			CornerRadiusBottomLeft = 3,
			CornerRadiusBottomRight = 3,
		};

		capStyle.BorderWidthLeft = 1;
		capStyle.BorderWidthTop = 1;
		capStyle.BorderWidthRight = 1;
		capStyle.BorderWidthBottom = 1;
		cap.AddThemeStyleboxOverride("panel", capStyle);

		Label keyLabel = MakeLabel(key, _fontBodyBold, 16, accent);
		keyLabel.HorizontalAlignment = HorizontalAlignment.Center;
		keyLabel.VerticalAlignment = VerticalAlignment.Center;
		cap.AddChild(keyLabel);
		row.AddChild(cap);

		VBoxContainer texts = new VBoxContainer
		{
			MouseFilter = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		texts.AddThemeConstantOverride("separation", 0);
		row.AddChild(texts);

		Label titleLabel = MakeLabel(title, _fontBodyBold, 16, Text);
		texts.AddChild(titleLabel);

		Label descriptionLabel = MakeLabel(description, _fontBody, 13, Muted);
		descriptionLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		texts.AddChild(descriptionLabel);
	}

	private void AddCreditRow(VBoxContainer body, string role, string value)
	{
		HBoxContainer row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 12);
		body.AddChild(row);

		Label roleLabel = MakeLabel(role, _fontBodyBold, 13, GoldSoft);
		roleLabel.CustomMinimumSize = new Vector2(210.0f, 0.0f);
		row.AddChild(roleLabel);

		Label valueLabel = MakeLabel(value, _fontBody, 14, Text);
		valueLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		valueLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(valueLabel);
	}

	private void OpenOverlay(Control overlay)
	{
		if (overlay == null)
			return;

		CloseOverlays();
		_overlayOpen = true;
		_overlayLayer.Visible = true;
		overlay.Visible = true;
		SetMenuEnabled(false);

		Button close = overlay.GetNodeOrNull<Button>("Panel/Margin/Body/CloseButton");

		if (close != null)
			close.GrabFocus();
	}

	private void CloseOverlays()
	{
		if (_settingsOverlay != null && _settingsOverlay.Visible)
			GameSettings.Save();

		_overlayOpen = false;
		_overlayLayer.Visible = false;

		if (_howToOverlay != null)
			_howToOverlay.Visible = false;

		if (_creditsOverlay != null)
			_creditsOverlay.Visible = false;

		if (_settingsOverlay != null)
			_settingsOverlay.Visible = false;

		if (_startModeOverlay != null)
			_startModeOverlay.Visible = false;

		if (!_transitioning)
			SetMenuEnabled(true);

		if (_lastFocused != null && GodotObject.IsInstanceValid(_lastFocused))
			_lastFocused.GrabFocus();
		else
			_firstButton?.GrabFocus();
	}

	private void BuildFade()
	{
		_fade = new ColorRect
		{
			Name = "Fade",
			Color = new Color(0.0f, 0.0f, 0.0f, 0.0f),
			MouseFilter = MouseFilterEnum.Ignore,
			AnchorLeft = 0.0f,
			AnchorRight = 1.0f,
			AnchorTop = 0.0f,
			AnchorBottom = 1.0f,
		};

		AddChild(_fade);
	}

	private void AddMusic()
	{
		BackgroundMusic music = new BackgroundMusic
		{
			Name = "MenuMusic",
			StreamPath = "res://assets/audio/music/dbz_soundtrack.mp3",
			TargetVolumeDb = -13.0f,
			FadeInSeconds = 3.0f,
			Loop = true,
		};

		AddChild(music);
	}

	private void OnStartPressed()
	{
		if (_transitioning)
			return;

		if (_lastModeLabel != null)
			_lastModeLabel.Text = $"ÚLTIMO MODO: {InputModeInfo.Label(GameSettings.SelectedInputMode)}";

		OpenOverlay(_startModeOverlay);

		Button previous = _startModeOverlay?.FindChild(
			$"Start{InputModeInfo.ToId(GameSettings.SelectedInputMode)}",
			true,
			false
		) as Button;

		previous?.GrabFocus();
	}

	private void BeginBattle(InputMode mode)
	{
		if (_transitioning)
			return;

		// Exit attract mode if active
		if (_attractMode)
			ExitAttractMode();

		GameSettings.SelectedInputMode = mode;
		GameSettings.Save();

		_transitioning = true;
		CloseOverlays();
		_fade.MouseFilter = MouseFilterEnum.Stop;

		Tween tween = CreateTween();
		tween.SetParallel(true);
		tween.TweenProperty(_fade, "color:a", 1.0f, 0.65f)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.In);
		tween.TweenProperty(_orb, "modulate:a", 0.25f, 0.65f);

		tween.Chain().TweenCallback(Callable.From(LoadGameScene));
	}

	private void SetMenuEnabled(bool enabled)
	{
		foreach (Button button in _menuButtons)
		{
			if (GodotObject.IsInstanceValid(button))
				button.Disabled = !enabled;
		}
	}

	private void LoadGameScene()
	{
		// Para o serviço de pose do menu antes de trocar de cena
		// (a cena do jogo tem o seu próprio PoseServiceManager)
		if (_poseServiceManager != null && GodotObject.IsInstanceValid(_poseServiceManager))
		{
			_poseServiceManager.StopPoseService();
			_poseServiceManager.QueueFree();
			_poseServiceManager = null;
		}

		string scene = GameSettings.SelectedInputMode == InputMode.Keyboard
			? KeyboardGameScene
			: CameraGameScene;

		Error error = GetTree().ChangeSceneToFile(scene);

		if (error == Error.Ok)
			return;

		GD.PrintErr($"MainMenu: falha ao abrir '{scene}': {error}");
		_transitioning = false;
		_fade.MouseFilter = MouseFilterEnum.Ignore;

		Tween tween = CreateTween();
		tween.TweenProperty(_fade, "color:a", 0.0f, 0.35f);
		SetMenuEnabled(true);
	}

	private PanelContainer BuildChip(Color border)
	{
		PanelContainer chip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };

		StyleBoxFlat style = new StyleBoxFlat
		{
			BgColor = new Color(0.018f, 0.036f, 0.066f, 0.9f),
			BorderColor = border,
			ContentMarginLeft = 9.0f,
			ContentMarginRight = 9.0f,
			ContentMarginTop = 4.0f,
			ContentMarginBottom = 4.0f,
			CornerRadiusTopLeft = 2,
			CornerRadiusTopRight = 2,
			CornerRadiusBottomLeft = 2,
			CornerRadiusBottomRight = 2,
		};

		style.BorderWidthLeft = 1;
		style.BorderWidthTop = 1;
		style.BorderWidthRight = 1;
		style.BorderWidthBottom = 1;
		chip.AddThemeStyleboxOverride("panel", style);
		return chip;
	}

	private Label MakeLabel(
		string text,
		Font font,
		int size,
		Color color,
		bool outline = false
	)
	{
		Label label = new Label
		{
			Text = text,
			MouseFilter = MouseFilterEnum.Ignore,
		};

		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);

		if (outline)
		{
			label.AddThemeColorOverride("font_outline_color", new Color(0.0f, 0.0f, 0.0f, 0.9f));
			label.AddThemeConstantOverride("outline_size", Mathf.Max(3, size / 8));
		}

		return label;
	}

	// Chamado pela sobreposição para fechar e devolver o foco ao menu.
	public void CloseOverlayFromButton()
	{
		CloseOverlays();
	}
}
