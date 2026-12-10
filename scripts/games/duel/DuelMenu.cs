using Godot;

/// <summary>Menu do duelo: escolhe Humano × CPU ou 2 jogadores.</summary>
public partial class DuelMenu : Control
{
	private const string DuelScene = "res://scenes/games/duel/Duel.tscn";
	private const string ShellScene = "res://scenes/shell/GameSelect.tscn";

	private static readonly Color Gold = new Color("ffb020");
	private static readonly Color Cyan = new Color("54d9ff");
	private static readonly Color Text = new Color("eaf6ff");
	private static readonly Color Muted = new Color("93aac1");

	private readonly IdleTimer _idle = new(20.0);
	private Font _fontTitle;
	private Font _fontBody;
	private Font _fontBodyBold;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();
		DuelStats.EnsureLoaded();
		SetProcess(true);

		_fontTitle = GD.Load<FontFile>("res://assets/fonts/Bangers-Regular.ttf");
		_fontBody = GD.Load<FontFile>("res://assets/fonts/Rajdhani-SemiBold.ttf");
		_fontBodyBold = GD.Load<FontFile>("res://assets/fonts/Rajdhani-Bold.ttf");

		BuildInterface();
	}

	public override void _Process(double delta)
	{
		if (_idle.Tick(delta))
		{
			DuelLaunch.StartAttract();
			GetTree().ChangeSceneToFile(DuelScene);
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

		if (@event.IsActionPressed("ui_cancel"))
			GetTree().ChangeSceneToFile(ShellScene);
	}

	private void BuildInterface()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		ColorRect background = new()
		{
			Color = new Color(0.012f, 0.025f, 0.055f, 1.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(background);
		background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		MenuBackdrop backdrop = new() { Name = "Atmosphere" };
		AddChild(backdrop);
		backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		VBoxContainer column = new()
		{
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 0.5f,
			AnchorBottom = 0.5f,
			OffsetLeft = -380.0f,
			OffsetRight = 380.0f,
			OffsetTop = -320.0f,
			OffsetBottom = 320.0f,
		};

		column.AddThemeConstantOverride("separation", 14);
		AddChild(column);

		column.AddChild(MakeLabel("DBZ PROJECT  //  DUELO KAMEHAMEHA", _fontBodyBold, 15, Cyan));
		column.AddChild(MakeLabel("ESCOLHA O DESAFIO", _fontTitle, 64, Gold, true));
		column.AddChild(BuildButton("HUMANO × CPU", "Você carrega e dispara; Kid Buu responde", Gold, "cpu"));
		column.AddChild(BuildButton("2 JOGADORES", "Um de cada lado do enquadramento", Cyan, "2p"));
		column.AddChild(
			BuildButton("TREINO DE GESTO", "Aprenda a carregar e disparar", Cyan, "training")
		);
		column.AddChild(
			BuildButton("TORNEIO LOCAL", "Chave de 4 ou 8 jogadores", Gold, "tournament")
		);

		Button back = BuildButton("VOLTAR", "Escolher outro jogo", Muted, null);
		column.AddChild(back);

		DuelStatsData stats = DuelStats.Data;
		column.AddChild(
			MakeLabel(
				$"TORNEIOS {stats.TournamentsCompleted}  //  LUTAS {stats.TournamentMatches}"
					+ $"  //  MELHOR CARGA {stats.BestCharge * 100.0f:0}%",
				_fontBodyBold,
				14,
				Muted
			)
		);
	}

	private Button BuildButton(string title, string subtitle, Color accent, string mode)
	{
		Button button = new()
		{
			Text = $"{title}\n{subtitle}",
			CustomMinimumSize = new Vector2(0.0f, 84.0f),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		button.AddThemeFontOverride("font", _fontBodyBold);
		button.AddThemeFontSizeOverride("font_size", 24);
		button.AddThemeColorOverride("font_color", Text);
		button.AddThemeColorOverride("font_hover_color", accent);

		StyleBoxFlat normal = new()
		{
			BgColor = new Color(0.018f, 0.034f, 0.062f, 0.86f),
			BorderColor = new Color(accent.R, accent.G, accent.B, 0.4f),
			ContentMarginLeft = 24.0f,
			ContentMarginRight = 20.0f,
			CornerRadiusTopRight = 4,
			CornerRadiusBottomRight = 4,
		};

		normal.BorderWidthLeft = 4;
		normal.BorderWidthTop = 1;
		normal.BorderWidthRight = 1;
		normal.BorderWidthBottom = 1;

		button.AddThemeStyleboxOverride("normal", normal);
		button.AddThemeStyleboxOverride("hover", normal);
		button.AddThemeStyleboxOverride("pressed", normal);
		button.AddThemeStyleboxOverride("focus", normal);

		button.Pressed += () =>
		{
			if (mode == null)
			{
				GetTree().ChangeSceneToFile(ShellScene);
				return;
			}

			if (mode == "training")
			{
				GetTree().ChangeSceneToFile("res://scenes/games/duel/GestureTraining.tscn");
				return;
			}

			if (mode == "tournament")
			{
				GetTree().ChangeSceneToFile("res://scenes/games/duel/TournamentBracket.tscn");
				return;
			}

			GameSettings.DuelMode = mode;
			GameSettings.Save();
			GetTree().ChangeSceneToFile(DuelScene);
		};

		return button;
	}

	private Label MakeLabel(string text, Font font, int size, Color color, bool outline = false)
	{
		Label label = new() { Text = text, MouseFilter = MouseFilterEnum.Ignore };

		if (font != null)
			label.AddThemeFontOverride("font", font);

		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);

		if (outline)
		{
			label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
			label.AddThemeConstantOverride("outline_size", 8);
		}

		return label;
	}
}
