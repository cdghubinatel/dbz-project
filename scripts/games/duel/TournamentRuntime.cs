/// <summary>
/// Torneio em andamento, sobrevivendo ao ida-e-volta entre bracket e duelo.
/// Separado do <see cref="DuelLaunch"/> de propósito.
/// </summary>
public static class TournamentRuntime
{
	public static TournamentState Active { get; private set; }
	public static string PendingWinner { get; private set; }
	public static bool CompletionRecorded { get; private set; }

	public static void Start(TournamentState state)
	{
		Active = state;
		PendingWinner = null;
		CompletionRecorded = false;
	}

	public static void SetPendingWinner(string player)
	{
		PendingWinner = player;
	}

	public static string TakePendingWinner()
	{
		string winner = PendingWinner;
		PendingWinner = null;
		return winner;
	}

	public static void MarkCompletionRecorded()
	{
		CompletionRecorded = true;
	}

	public static void Clear()
	{
		Active = null;
		PendingWinner = null;
		CompletionRecorded = false;
	}
}
