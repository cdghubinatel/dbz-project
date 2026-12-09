namespace GenkiDama.Tests;

[TestFixture]
public class TournamentStateTests
{
    [Test]
    public void Four_player_bracket_advances_to_a_champion()
    {
        TournamentState state = TournamentState.Create(4);
        Assert.That(state.Matches, Has.Count.EqualTo(3));

        Assert.That(state.CurrentMatch.PlayerA, Is.EqualTo("JOGADOR 1"));
        Assert.That(state.CurrentMatch.PlayerB, Is.EqualTo("JOGADOR 2"));
        state.Advance("JOGADOR 1");

        Assert.That(state.CurrentMatch.PlayerA, Is.EqualTo("JOGADOR 3"));
        state.Advance("JOGADOR 3");

        Assert.That(state.CurrentMatch.PlayerA, Is.EqualTo("JOGADOR 1"));
        Assert.That(state.CurrentMatch.PlayerB, Is.EqualTo("JOGADOR 3"));
        state.Advance("JOGADOR 1");

        Assert.That(state.IsComplete, Is.True);
        Assert.That(state.Champion, Is.EqualTo("JOGADOR 1"));
    }

    [Test]
    public void Eight_player_bracket_has_seven_matches()
    {
        TournamentState state = TournamentState.Create(8);
        Assert.That(state.Matches, Has.Count.EqualTo(7));
    }

    [Test]
    public void Eight_player_bracket_advances_to_a_champion()
    {
        TournamentState state = TournamentState.Create(8);

        state.Advance("JOGADOR 1");
        state.Advance("JOGADOR 3");
        state.Advance("JOGADOR 5");
        state.Advance("JOGADOR 7");
        state.Advance("JOGADOR 1");
        state.Advance("JOGADOR 5");
        state.Advance("JOGADOR 1");

        Assert.That(state.IsComplete, Is.True);
        Assert.That(state.Champion, Is.EqualTo("JOGADOR 1"));
    }

    [Test]
    public void Invalid_winner_is_rejected()
    {
        TournamentState state = TournamentState.Create(4);
        Assert.Throws<ArgumentException>(() => state.Advance("JOGADOR 4"));
    }
}
