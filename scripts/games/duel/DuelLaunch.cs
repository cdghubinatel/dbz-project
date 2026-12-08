using System;

public enum DuelLaunchMode
{
	Casual,
	Attract,
	Tournament,
}

/// <summary>
/// Contexto da partida atual. O director copia no <c>_Ready</c> e chama
/// <see cref="Clear"/> para nada vazar entre partidas.
/// </summary>
public static class DuelLaunch
{
	public static DuelLaunchMode Mode { get; private set; } = DuelLaunchMode.Casual;
	public static string PlayerALabel { get; private set; } = "";
	public static string PlayerBLabel { get; private set; } = "";
	public static string ReturnScene { get; private set; } = "";

	public static void StartCasual()
	{
		Mode = DuelLaunchMode.Casual;
		PlayerALabel = "";
		PlayerBLabel = "";
		ReturnScene = "";
	}

	public static void StartAttract()
	{
		Mode = DuelLaunchMode.Attract;
		PlayerALabel = "";
		PlayerBLabel = "";
		ReturnScene = "";
	}

	public static void StartTournament(string playerA, string playerB, string returnScene)
	{
		if (string.IsNullOrWhiteSpace(playerA) || string.IsNullOrWhiteSpace(playerB))
			throw new ArgumentException("Torneio exige os dois jogadores.");

		Mode = DuelLaunchMode.Tournament;
		PlayerALabel = playerA;
		PlayerBLabel = playerB;
		ReturnScene = returnScene ?? "";
	}

	public static void Clear() => StartCasual();
}
