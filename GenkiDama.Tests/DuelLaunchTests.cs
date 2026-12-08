namespace GenkiDama.Tests;

[TestFixture]
public class DuelLaunchTests
{
    [SetUp]
    public void SetUp()
    {
        DuelLaunch.Clear();
        TournamentRuntime.Clear();
    }

    [Test]
    public void Clear_returns_to_casual_and_drops_labels()
    {
        DuelLaunch.StartTournament("JOGADOR 1", "JOGADOR 2", "res://bracket.tscn");
        DuelLaunch.Clear();

        Assert.That(DuelLaunch.Mode, Is.EqualTo(DuelLaunchMode.Casual));
        Assert.That(DuelLaunch.PlayerALabel, Is.Empty);
    }

    [Test]
    public void Pending_winner_is_consumed_once()
    {
        TournamentRuntime.Start(TournamentState.Create(4));
        TournamentRuntime.SetPendingWinner("JOGADOR 1");

        Assert.That(TournamentRuntime.TakePendingWinner(), Is.EqualTo("JOGADOR 1"));
        Assert.That(TournamentRuntime.TakePendingWinner(), Is.Null);
    }

    [Test]
    public void Clear_drops_tournament_and_completion_flag()
    {
        TournamentRuntime.Start(TournamentState.Create(4));
        TournamentRuntime.SetPendingWinner("JOGADOR 1");
        TournamentRuntime.MarkCompletionRecorded();
        TournamentRuntime.Clear();

        Assert.That(TournamentRuntime.Active, Is.Null);
        Assert.That(TournamentRuntime.PendingWinner, Is.Null);
        Assert.That(TournamentRuntime.CompletionRecorded, Is.False);
    }

    [Test]
    public void Completion_flag_is_sticky_until_clear()
    {
        TournamentRuntime.Start(TournamentState.Create(4));
        Assert.That(TournamentRuntime.CompletionRecorded, Is.False);

        TournamentRuntime.MarkCompletionRecorded();
        Assert.That(TournamentRuntime.CompletionRecorded, Is.True);
    }
}
