using System;

/// <summary>
/// Dados do dossiê exibido no seletor para um jogo do catálogo. O mapa por id
/// enriquece os jogos conhecidos; ids novos caem num fallback genérico para que
/// o catálogo possa crescer sem editar a tela.
/// </summary>
public sealed record GameSelectPreviewData(
	string Kicker,
	MenuEmblemKind Emblem,
	string AccentHex,
	string[] Chips
);

public static class GameSelectPreview
{
	private static readonly GameSelectPreviewData Fallback = new(
		"JOGO",
		MenuEmblemKind.System,
		"54d9ff",
		Array.Empty<string>()
	);

	public static GameSelectPreviewData For(GameCatalogEntry entry)
	{
		return entry?.Id switch
		{
			"genki-dama" => new GameSelectPreviewData(
				"MISSÃO DE SOBREVIVÊNCIA",
				MenuEmblemKind.GenkiDama,
				"ffb020",
				new[] { "COOP", "CÂMERA/TECLADO", "7 ESFERAS" }
			),
			"duel" => new GameSelectPreviewData(
				"DUELO 1 × 1",
				MenuEmblemKind.Kamehameha,
				"ff7a1a",
				new[] { "GESTO", "CPU OU 2P", "TORNEIO" }
			),
			_ => Fallback,
		};
	}
}
