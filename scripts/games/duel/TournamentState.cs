using System;
using System.Collections.Generic;

/// <summary>Uma partida da chave. Jogadores vazios até as partidas anteriores.</summary>
public sealed class TournamentMatch
{
	internal TournamentMatch(int round)
	{
		Round = round;
	}

	public int Round { get; }
	public string PlayerA { get; internal set; } = "";
	public string PlayerB { get; internal set; } = "";
	public string Winner { get; internal set; } = "";
	public bool IsReady => PlayerA != "" && PlayerB != "";
	public bool IsComplete => Winner != "";
}

/// <summary>
/// Chave de torneio local de 4 ou 8 jogadores. Pura: guarda partidas, avança
/// vencedores e informa a partida atual e o campeão.
/// </summary>
public sealed class TournamentState
{
	private readonly List<TournamentMatch> _matches = new();
	private readonly List<List<TournamentMatch>> _rounds = new();

	private TournamentState(int playerCount)
	{
		PlayerCount = playerCount;
	}

	public int PlayerCount { get; }
	public IReadOnlyList<TournamentMatch> Matches => _matches;
	public bool IsComplete => Champion != "";
	public string Champion => _rounds.Count == 0 ? "" : _rounds[^1][0].Winner;

	public TournamentMatch CurrentMatch
	{
		get
		{
			foreach (TournamentMatch match in _matches)
			{
				if (match.IsReady && !match.IsComplete)
					return match;
			}

			return null;
		}
	}

	public static TournamentState Create(int playerCount)
	{
		if (playerCount != 4 && playerCount != 8)
			throw new ArgumentException("Torneio aceita 4 ou 8 jogadores.", nameof(playerCount));

		TournamentState state = new(playerCount);
		state.Build();
		return state;
	}

	public void Advance(string winner)
	{
		TournamentMatch current =
			CurrentMatch ?? throw new InvalidOperationException("Nenhuma partida pronta.");

		if (winner != current.PlayerA && winner != current.PlayerB)
			throw new ArgumentException("Vencedor não participa da partida atual.", nameof(winner));

		current.Winner = winner;

		int round = current.Round;
		if (round + 1 >= _rounds.Count)
			return;

		int index = _rounds[round].IndexOf(current);
		TournamentMatch next = _rounds[round + 1][index / 2];

		if (index % 2 == 0)
			next.PlayerA = winner;
		else
			next.PlayerB = winner;
	}

	private void Build()
	{
		int rounds = PlayerCount == 4 ? 2 : 3;

		for (int round = 0; round < rounds; round++)
		{
			int count = PlayerCount >> (round + 1);
			List<TournamentMatch> matches = new();

			for (int index = 0; index < count; index++)
			{
				TournamentMatch match = new(round);

				if (round == 0)
				{
					match.PlayerA = $"JOGADOR {index * 2 + 1}";
					match.PlayerB = $"JOGADOR {index * 2 + 2}";
				}

				matches.Add(match);
				_matches.Add(match);
			}

			_rounds.Add(matches);
		}
	}
}
