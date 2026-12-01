using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class DuelFlowTests
{
    private const string A = "goku";
    private const string B = "buu";

    private static DuelFlow InFight(double now = 100.0)
    {
        var flow = new DuelFlow(A, B);
        flow.StartRound(now - DuelFlow.CountdownSeconds);
        flow.Tick(now);
        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.Fight));
        return flow;
    }

    [Test]
    public void Isolated_fire_deals_damage_after_window()
    {
        DuelFlow flow = InFight();

        flow.RegisterFire(new FireEvent(A, 0.5f, 101.0, false));
        flow.Tick(101.3);

        Assert.That(flow.HpB, Is.EqualTo(70));
        Assert.That(flow.HpA, Is.EqualTo(100));
    }

    [Test]
    public void Clash_hits_only_the_weaker_charge()
    {
        DuelFlow flow = InFight();

        flow.RegisterFire(new FireEvent(A, 0.9f, 101.0, false));
        flow.RegisterFire(new FireEvent(B, 0.4f, 101.1, false));
        flow.Tick(101.4);

        Assert.That(flow.HpB, Is.EqualTo(80));
        Assert.That(flow.HpA, Is.EqualTo(100));
    }

    [Test]
    public void Fizzle_deals_no_damage()
    {
        DuelFlow flow = InFight();

        flow.RegisterFire(new FireEvent(A, 0.1f, 101.0, true));
        flow.Tick(101.4);

        Assert.That(flow.HpB, Is.EqualTo(100));
    }

    [Test]
    public void Cooldown_ignores_second_fire()
    {
        DuelFlow flow = InFight();

        flow.RegisterFire(new FireEvent(A, 0.5f, 101.0, false));
        flow.RegisterFire(new FireEvent(A, 1.0f, 101.2, false));
        flow.Tick(102.0);

        Assert.That(flow.HpB, Is.EqualTo(70));
    }

    [Test]
    public void Knockout_ends_round()
    {
        DuelFlow flow = InFight();
        flow.ApplyDamage(B, 75);

        flow.RegisterFire(new FireEvent(A, 1.0f, 101.0, false));
        flow.Tick(101.4);

        Assert.That(flow.HpB, Is.EqualTo(0));
        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.RoundResult));
        Assert.That(flow.WinsA, Is.EqualTo(1));
    }

    [Test]
    public void Timeout_decides_by_hp_and_tie_counts_for_both()
    {
        DuelFlow tied = InFight();
        tied.Tick(100.0 + DuelRules.RoundSeconds);
        Assert.That(tied.WinsA, Is.EqualTo(1));
        Assert.That(tied.WinsB, Is.EqualTo(1));

        DuelFlow ahead = InFight();
        ahead.ApplyDamage(B, 20);
        ahead.Tick(100.0 + DuelRules.RoundSeconds);
        Assert.That(ahead.WinsA, Is.EqualTo(1));
        Assert.That(ahead.WinsB, Is.EqualTo(0));
    }

    [Test]
    public void Round_reason_distinguishes_knockout_and_timeout()
    {
        DuelFlow knockout = InFight();
        knockout.ApplyDamage(B, 100);
        knockout.Tick(101.0);
        Assert.That(knockout.LastRoundReason, Is.EqualTo(DuelRoundReason.Knockout));

        DuelFlow timeout = InFight();
        timeout.Tick(100.0 + DuelRules.RoundSeconds);
        Assert.That(timeout.LastRoundReason, Is.EqualTo(DuelRoundReason.Timeout));
    }

    [Test]
    public void Two_wins_end_the_match()
    {
        DuelFlow flow = InFight();
        flow.ApplyDamage(B, 100);
        flow.Tick(101.0);

        flow.Advance(110.0);
        flow.Tick(113.0);
        flow.ApplyDamage(B, 100);
        flow.Tick(114.0);

        Assert.That(flow.WinsA, Is.EqualTo(2));
        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.MatchResult));
    }

    [Test]
    public void Two_two_goes_to_sudden_death_and_first_damage_wins()
    {
        DuelFlow flow = InFight();
        flow.ApplyDamage(B, 100);          // A 1-0
        flow.Tick(101.0);
        flow.Advance(110.0);
        flow.Tick(113.0);
        flow.ApplyDamage(A, 100);          // 1-1
        flow.Tick(114.0);
        flow.Advance(120.0);
        flow.Tick(123.0);
        flow.Tick(123.0 + DuelRules.RoundSeconds); // empate de tempo: 2-2
        Assert.That(flow.WinsA, Is.EqualTo(2));
        Assert.That(flow.WinsB, Is.EqualTo(2));

        flow.Advance(170.0);
        flow.Tick(173.0);
        Assert.That(flow.IsSuddenDeath, Is.True);
        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.Fight));

        flow.ApplyDamage(B, 5);

        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.MatchResult));
    }

    [Test]
    public void Fizzle_blocks_fire_for_one_second()
    {
        DuelFlow flow = InFight();

        flow.RegisterFire(new FireEvent(A, 0.1f, 101.0, true));
        flow.RegisterFire(new FireEvent(A, 0.5f, 101.5, false));
        flow.Tick(102.0);

        Assert.That(flow.HpB, Is.EqualTo(100));

        flow.RegisterFire(new FireEvent(A, 0.5f, 102.2, false));
        flow.Tick(102.5);

        Assert.That(flow.HpB, Is.EqualTo(70));
    }

    [Test]
    public void Sudden_death_does_not_end_on_timeout()
    {
        DuelFlow flow = InFight();
        flow.ApplyDamage(B, 100);      // 1-0
        flow.Tick(101.0);
        flow.Advance(110.0);
        flow.Tick(113.0);
        flow.ApplyDamage(A, 100);      // 1-1
        flow.Tick(114.0);
        flow.Advance(120.0);
        flow.Tick(123.0);
        flow.Tick(123.0 + DuelRules.RoundSeconds); // 2-2
        flow.Advance(170.0);
        flow.Tick(173.0);

        flow.Tick(173.0 + DuelRules.RoundSeconds + 1.0);

        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.Fight));
        Assert.That(flow.WinsA, Is.EqualTo(2));
        Assert.That(flow.WinsB, Is.EqualTo(2));
    }
}
