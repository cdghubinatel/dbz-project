using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class CpuDuelistTests
{
    private const double Step = 1.0 / 60.0;

    private static double SimulateUntilFire(CpuDuelistInput cpu, ref double now, double limit)
    {
        var frame = new DuelPoseFrame();

        while (now < limit)
        {
            now += Step;
            cpu.Update(frame, now);

            if (cpu.TryConsumeFire(out float charge, out _))
            {
                Assert.That(charge, Is.GreaterThanOrEqualTo(DuelRules.MinCharge));
                return now;
            }
        }

        return double.PositiveInfinity;
    }

    [Test]
    public void Cpu_gives_the_player_time_to_charge()
    {
        var cpu = new CpuDuelistInput(29);
        cpu.ResetForRound();

        double now = 0.0;
        double firstShot = SimulateUntilFire(cpu, ref now, 10.0);

        Assert.That(firstShot, Is.GreaterThanOrEqualTo(2.0));
        Assert.That(firstShot, Is.LessThanOrEqualTo(2.6));
    }

    [Test]
    public void Cpu_does_not_fire_before_its_charge_is_usable()
    {
        var cpu = new CpuDuelistInput(29);
        cpu.ResetForRound();

        var frame = new DuelPoseFrame();
        double now = 0.0;
        cpu.Update(frame, now);

        for (int frameIndex = 1; frameIndex <= 90; frameIndex++) // 1,5 s
        {
            now = frameIndex * Step;
            cpu.Update(frame, now);
            Assert.That(cpu.TryConsumeFire(out _, out _), Is.False);
        }
    }

    [Test]
    public void Cpu_keeps_a_playable_interval_between_shots()
    {
        var cpu = new CpuDuelistInput(29);
        cpu.ResetForRound();

        double now = 0.0;
        double firstShot = SimulateUntilFire(cpu, ref now, 10.0);
        double secondShot = SimulateUntilFire(cpu, ref now, 10.0);

        Assert.That(secondShot - firstShot, Is.GreaterThanOrEqualTo(1.7));
        Assert.That(secondShot - firstShot, Is.LessThanOrEqualTo(3.4));
    }
}
