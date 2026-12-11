using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class DuelRulesTests
{
    [Test]
    public void Damage_scales_with_charge_and_requires_minimum()
    {
        Assert.That(DuelRules.Damage(1.0f), Is.EqualTo(50));
        Assert.That(DuelRules.Damage(0.5f), Is.EqualTo(30));
        Assert.That(DuelRules.Damage(0.25f), Is.EqualTo(20));
        Assert.That(DuelRules.Damage(0.2f), Is.EqualTo(0));
        Assert.That(DuelRules.Damage(2.0f), Is.EqualTo(50));
    }

    [Test]
    public void Damage_rounds_half_away_from_zero()
    {
        Assert.That(DuelRules.Damage(0.2625f), Is.EqualTo(21));
    }

    [Test]
    public void Clash_uses_a_base_plus_charge_difference()
    {
        Assert.That(DuelRules.ClashDamage(0.9f, 0.4f), Is.EqualTo(25));
        Assert.That(DuelRules.ClashDamage(0.5f, 0.5f), Is.EqualTo(0));
        Assert.That(DuelRules.ClashDamage(0.3f, 0.9f), Is.EqualTo(28));
    }

    [Test]
    public void Close_clash_still_hurts_the_loser()
    {
        Assert.That(DuelRules.ClashDamage(0.98f, 0.91f), Is.EqualTo(12));
        Assert.That(DuelRules.ClashDamage(0.98f, 0.94f), Is.EqualTo(11));
    }

    [Test]
    public void Round_outcome_comes_from_hp()
    {
        Assert.That(DuelRules.RoundOutcome(0, 30), Is.EqualTo(DuelRoundOutcome.B));
        Assert.That(DuelRules.RoundOutcome(30, 0), Is.EqualTo(DuelRoundOutcome.A));
        Assert.That(DuelRules.RoundOutcome(0, 0), Is.EqualTo(DuelRoundOutcome.Draw));
        Assert.That(DuelRules.RoundOutcome(40, 40), Is.EqualTo(DuelRoundOutcome.Draw));
        Assert.That(DuelRules.RoundOutcome(40, 50), Is.EqualTo(DuelRoundOutcome.B));
    }

    [Test]
    public void Match_ends_at_two_wins()
    {
        Assert.That(DuelRules.MatchIsOver(2, 1), Is.True);
        Assert.That(DuelRules.MatchIsOver(1, 1), Is.False);
        Assert.That(DuelRules.MatchIsOver(2, 0), Is.True);
        Assert.That(DuelRules.MatchIsOver(2, 2), Is.False);
    }

    [Test]
    public void Sudden_death_only_on_two_two()
    {
        Assert.That(DuelRules.NeedsSuddenDeath(2, 2), Is.True);
        Assert.That(DuelRules.NeedsSuddenDeath(2, 1), Is.False);
        Assert.That(DuelRules.NeedsSuddenDeath(1, 2), Is.False);
    }
}
