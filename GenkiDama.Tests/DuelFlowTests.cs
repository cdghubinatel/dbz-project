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
        flow.Tick(101.4 + DuelFlow.ClashSeconds + 0.01);

        Assert.That(flow.HpB, Is.EqualTo(75));
        Assert.That(flow.HpA, Is.EqualTo(100));
    }

    [Test]
    public void Clash_defers_damage_until_it_resolves()
    {
        DuelFlow flow = InFight();

        flow.RegisterFire(new FireEvent(A, 0.8f, 101.0, false));
        flow.RegisterFire(new FireEvent(B, 0.4f, 101.1, false));
        flow.Tick(101.3);

        Assert.That(flow.ClashPending, Is.True);
        Assert.That(flow.HpB, Is.EqualTo(100));
        Assert.That(flow.TryTakeClash(out ClashEvent clash), Is.True);
        Assert.That(clash.WinnerId, Is.EqualTo(A));

        flow.Tick(101.3 + DuelFlow.ClashSeconds + 0.01);

        Assert.That(flow.ClashPending, Is.False);
        Assert.That(flow.HpB, Is.LessThan(100));
    }

    [Test]
    public void Equal_charge_clash_deals_no_damage()
    {
        DuelFlow flow = InFight();

        flow.RegisterFire(new FireEvent(A, 0.6f, 101.0, false));
        flow.RegisterFire(new FireEvent(B, 0.6f, 101.05, false));
        flow.Tick(101.3);
        flow.Tick(101.3 + DuelFlow.ClashSeconds + 0.01);

        Assert.That(flow.HpA, Is.EqualTo(100));
        Assert.That(flow.HpB, Is.EqualTo(100));
    }

    [Test]
    public void Fire_during_pending_clash_is_ignored()
    {
        DuelFlow flow = InFight();

        flow.RegisterFire(new FireEvent(A, 0.8f, 101.0, false));
        flow.RegisterFire(new FireEvent(B, 0.4f, 101.1, false));
        flow.Tick(101.3);

        flow.RegisterFire(new FireEvent(A, 1.0f, 101.4, false));
        Assert.That(flow.ClashPending, Is.True);

        flow.Tick(101.3 + DuelFlow.ClashSeconds + 0.01);
        Assert.That(flow.HpB, Is.EqualTo(78)); // 0.8 x 0.4 => 10 + 30 * 0.4 = 22
    }

    [Test]
    public void Clash_knockout_ends_round_at_resolution()
    {
        DuelFlow flow = InFight();
        flow.ApplyDamage(B, 90); // B fica com 10

        flow.RegisterFire(new FireEvent(A, 0.8f, 101.0, false));
        flow.RegisterFire(new FireEvent(B, 0.4f, 101.1, false));

        flow.Tick(101.3);
        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.Fight));
        Assert.That(flow.HpB, Is.EqualTo(10));

        flow.Tick(101.3 + DuelFlow.ClashSeconds + 0.01);
        Assert.That(flow.HpB, Is.EqualTo(0));
        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.RoundResult));
        Assert.That(flow.LastRoundReason, Is.EqualTo(DuelRoundReason.Knockout));
    }

    [Test]
    public void Pending_clash_is_cleared_on_new_round()
    {
        DuelFlow flow = InFight();
        flow.RegisterFire(new FireEvent(A, 0.8f, 101.0, false));
        flow.RegisterFire(new FireEvent(B, 0.4f, 101.1, false));
        flow.Tick(101.3);
        Assert.That(flow.ClashPending, Is.True);

        flow.StartRound(200.0);

        Assert.That(flow.ClashPending, Is.False);
        Assert.That(flow.TryTakeClash(out _), Is.False);
    }

    [Test]
    public void Timeout_waits_for_pending_clash()
    {
        DuelFlow flow = InFight();
        double t = 100.0 + DuelRules.RoundSeconds - 0.1;

        flow.RegisterFire(new FireEvent(A, 0.8f, t, false));
        flow.RegisterFire(new FireEvent(B, 0.4f, t + 0.05, false));

        flow.Tick(t + 0.3);
        Assert.That(flow.Phase, Is.EqualTo(DuelPhase.Fight));
        Assert.That(flow.ClashPending, Is.True);

        flow.Tick(t + 0.3 + DuelFlow.ClashSeconds + 0.01);
        Assert.That(flow.Phase, Is.Not.EqualTo(DuelPhase.Fight));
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
