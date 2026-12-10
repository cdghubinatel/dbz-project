namespace GenkiDama.Tests;

[TestFixture]
public class DuelStatsTests
{
    [Test]
    public void Codec_round_trips_values()
    {
        var data = new DuelStatsData
        {
            TournamentsCompleted = 2,
            TournamentMatches = 9,
            BestCharge = 0.96f,
        };

        DuelStatsData parsed = DuelStatsCodec.Deserialize(DuelStatsCodec.Serialize(data));

        Assert.That(parsed.TournamentsCompleted, Is.EqualTo(2));
        Assert.That(parsed.TournamentMatches, Is.EqualTo(9));
        Assert.That(parsed.BestCharge, Is.EqualTo(0.96f).Within(0.001f));
    }

    [Test]
    public void Codec_defaults_missing_fields_to_zero()
    {
        DuelStatsData parsed = DuelStatsCodec.Deserialize("{}");

        Assert.That(parsed.TournamentsCompleted, Is.EqualTo(0));
        Assert.That(parsed.TournamentMatches, Is.EqualTo(0));
        Assert.That(parsed.BestCharge, Is.EqualTo(0.0f));
    }

    [Test]
    public void Codec_ignores_unknown_fields()
    {
        // Arquivos antigos/novos podem trazer campos que este build não conhece;
        // eles não podem impedir o ranking de carregar.
        DuelStatsData parsed = DuelStatsCodec.Deserialize(
            "{\"tournaments_completed\":3,\"tournament_matches\":7,"
                + "\"best_charge\":0.8,\"future_field\":{\"x\":1}}"
        );

        Assert.That(parsed.TournamentsCompleted, Is.EqualTo(3));
        Assert.That(parsed.TournamentMatches, Is.EqualTo(7));
        Assert.That(parsed.BestCharge, Is.EqualTo(0.8f).Within(0.001f));
    }

    [Test]
    public void Tournament_match_counts_and_raises_best_charge()
    {
        DuelStatsData data = DuelStats.ApplyMatch(default, 0.7f);
        data = DuelStats.ApplyMatch(data, 0.5f);

        Assert.That(data.TournamentMatches, Is.EqualTo(2));
        Assert.That(data.BestCharge, Is.EqualTo(0.7f).Within(0.001f));
    }

    [Test]
    public void Completed_tournament_increments_only_the_completed_count()
    {
        DuelStatsData data = DuelStats.ApplyCompleted(DuelStats.ApplyMatch(default, 0.9f));

        Assert.That(data.TournamentsCompleted, Is.EqualTo(1));
        Assert.That(data.TournamentMatches, Is.EqualTo(1));
    }
}
