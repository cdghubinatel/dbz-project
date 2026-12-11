using System;
using System.Collections.Generic;

/// <summary>Jogo visível no seletor, já com os dados do dossiê.</summary>
public sealed record GameSelectGame(GameCatalogEntry Entry, GameSelectPreviewData Preview);

/// <summary>
/// Filtro puro do catálogo do seletor: descarta entradas inválidas, repetidas,
/// desabilitadas ou sem cena e anexa o dossiê de cada jogo visível.
/// </summary>
public static class GameSelectModel
{
	public static IReadOnlyList<GameSelectGame> Build(
		IEnumerable<GameCatalogEntry> entries,
		Func<string, bool> sceneExists
	)
	{
		var games = new List<GameSelectGame>();

		if (entries == null)
			return games;

		var seen = new HashSet<string>(StringComparer.Ordinal);

		foreach (GameCatalogEntry entry in entries)
		{
			if (entry == null || string.IsNullOrWhiteSpace(entry.Id))
				continue;

			if (!seen.Add(entry.Id) || !entry.Enabled)
				continue;

			if (string.IsNullOrWhiteSpace(entry.ScenePath) || sceneExists == null || !sceneExists(entry.ScenePath))
				continue;

			games.Add(new GameSelectGame(entry, GameSelectPreview.For(entry)));
		}

		return games;
	}
}
