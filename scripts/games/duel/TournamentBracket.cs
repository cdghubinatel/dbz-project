using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Chave do torneio local. Cria 4/8 jogadores, mostra as partidas e lança o
/// duelo 2P; ao voltar, consome o vencedor pendente e avança.
/// </summary>
public partial class TournamentBracket : Control
{
	private const string DuelMenuScene = "res://scenes/games/duel/DuelMenu.tscn";
	private const string DuelScene = "res://scenes/games/duel/Duel.tscn";

	private static readonly Color Gold = new("ffb020");
	private static readonly Color Cyan = new("54d9ff");
	private static readonly Color Text = new("eaf6ff");
	private static readonly Color Muted = new("93aac1");

	private Font _fontTitle;
	private Font _fontBody;
	private Font _fontBold;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();
		DuelStats.EnsureLoaded();

		_fontTitle = GD.Load<FontFile>("res://assets/fonts/Bangers-Regular.ttf");
		_fontBody = GD.Load<FontFile>("res://assets/fonts/Rajdhani-SemiBold.ttf");
		_fontBold = GD.Load<FontFile>("res://assets/fonts/Rajdhani-Bold.ttf");

		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		BuildBackground();

		if (TournamentRuntime.Active != null)
		{
			string pending = TournamentRuntime.TakePendingWinner();
			if (!string.IsNullOrEmpty(pending))
				TournamentRuntime.Active.Advance(pending);

			if (
				TournamentRuntime.Active.IsComplete
				&& !TournamentRuntime.CompletionRecorded
			)
			{
				DuelStats.RecordTournamentCompleted();
				TournamentRuntime.MarkCompletionRecorded();
			}
		}

		BuildInterface();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel"))
			Leave();
	}

	private void Leave()
	{
		TournamentRuntime.Clear();
		GetTree().ChangeSceneToFile(DuelMenuScene);
	}

	private void BuildBackground()
	{
		ColorRect background = new()
		{
			Color = new Color(0.012f, 0.025f, 0.055f, 1.0f),
			MouseFilter = MouseFilterEnum.Ignore,
		};

		AddChild(background);
		background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
	}

	private void BuildInterface()
	{
		VBoxContainer column = new()
		{
			AnchorLeft = 0.5f,
			AnchorRight = 0.5f,
			AnchorTop = 0.5f,
			AnchorBottom = 0.5f,
			OffsetLeft = -430.0f,
			OffsetRight = 430.0f,
			OffsetTop = -270.0f,
			OffsetBottom = 270.0f,
		};

		column.AddThemeConstantOverride("separation", 12);
		AddChild(column);

		column.AddChild(MakeLabel("DUELO KAMEHAMEHA  //  TORNEIO", _fontBold, 15, Cyan));
		column.AddChild(MakeLabel("CHAVE DO TORNEIO", _fontTitle, 54, Gold, true));

		if (TournamentRuntime.Active == null)
		{
			BuildSizeButtons(column);
			return;
		}

		BuildBracket(column);
	}

	private void BuildSizeButtons(VBoxContainer column)
	{
		column.AddChild(
			MakeLabel(
				"Escolha quantos jogadores entram na chave",
				_fontBody,
				18,
				Text
			)
		);

		column.AddChild(MakeButton("4 JOGADORES", "Duas semifinais e uma final", Gold, () => Start(4)));
		column.AddChild(MakeButton("8 JOGADORES", "Quartas, semifinais e final", Cyan, () => Start(8)));
		column.AddChild(MakeButton("VOLTAR", "Sem criar torneio", Muted, Leave));
	}

	private void Start(int playerCount)
	{
		TournamentRuntime.Start(TournamentState.Create(playerCount));
		GetTree().ReloadCurrentScene();
	}

	private void BuildBracket(VBoxContainer column)
	{
		TournamentState state = TournamentRuntime.Active;

		HBoxContainer rounds = new() { SizeFlagsVertical = SizeFlags.ExpandFill };
		rounds.AddThemeConstantOverride("separation", 16);
		column.AddChild(rounds);

		int roundCount = state.PlayerCount == 4 ? 2 : 3;

		for (int round = 0; round < roundCount; round++)
		{
			VBoxContainer roundColumn = new()
			{
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
			};
			roundColumn.AddThemeConstantOverride("separation", 10);
			rounds.AddChild(roundColumn);

			roundColumn.AddChild(MakeLabel(RoundName(round, roundCount), _fontBold, 18, Cyan));

			foreach (TournamentMatch match in state.Matches)
			{
				if (match.Round != round)
					continue;

				roundColumn.AddChild(MakeMatchLabel(match, state.CurrentMatch == match));
			}
		}

		if (state.IsComplete)
		{
			column.AddChild(
				MakeLabel($"CAMPEÃO: {state.Champion}", _fontTitle, 40, Gold, true)
			);
			AddStats(column);
			column.AddChild(MakeButton("NOVO TORNEIO", "Zerar e montar outra chave", Gold, NewTournament));
			return;
		}

		TournamentMatch current = state.CurrentMatch;
		column.AddChild(
			MakeLabel(
				$"PRÓXIMA LUTA: {current.PlayerA}  ×  {current.PlayerB}",
				_fontBold,
				20,
				Text
			)
		);
		column.AddChild(MakeButton("COMEÇAR LUTA", "Abrir o duelo 2 jogadores", Gold, StartCurrentMatch));

		AddStats(column);
	}

	private void AddStats(VBoxContainer column)
	{
		DuelStatsData stats = DuelStats.Data;
		column.AddChild(
			MakeLabel(
				$"TORNEIOS {stats.TournamentsCompleted}  //  LUTAS {stats.TournamentMatches}"
					+ $"  //  MELHOR CARGA {stats.BestCharge * 100.0f:0}%",
				_fontBody,
				14,
				Muted
			)
		);
	}

	private void StartCurrentMatch()
	{
		TournamentMatch current = TournamentRuntime.Active?.CurrentMatch;

		if (current == null)
			return;

		DuelLaunch.StartTournament(current.PlayerA, current.PlayerB, SceneFilePath);
		GetTree().ChangeSceneToFile(DuelScene);
	}

	private void NewTournament()
	{
		TournamentRuntime.Clear();
		GetTree().ReloadCurrentScene();
	}

	private static string RoundName(int round, int roundCount)
	{
		int remaining = roundCount - round;

		return remaining switch
		{
			1 => "FINAL",
			2 => "SEMIFINAIS",
			_ => "QUARTAS",
		};
	}

	private Label MakeMatchLabel(TournamentMatch match, bool current)
	{
		string text;

		if (!match.IsReady)
			text = "AGUARDANDO";
		else if (match.IsComplete)
			text = $"{match.PlayerA}  ×  {match.PlayerB}   →  {match.Winner}";
		else
			text = $"{match.PlayerA}  ×  {match.PlayerB}";

		Color color = current
			? Gold
			: match.IsComplete
				? Muted
				: Text;

		return MakeLabel(text, _fontBold, 16, color);
	}

	private Button MakeButton(string title, string subtitle, Color accent, Action pressed)
	{
		Button button = new()
		{
			Text = $"{title}\n{subtitle}",
			CustomMinimumSize = new Vector2(0.0f, 74.0f),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		button.AddThemeFontOverride("font", _fontBold);
		button.AddThemeFontSizeOverride("font_size", 22);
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

		button.Pressed += pressed;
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
