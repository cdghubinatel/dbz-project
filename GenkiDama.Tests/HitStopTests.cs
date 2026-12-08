namespace GenkiDama.Tests;

[TestFixture]
public class HitStopTests
{
    [Test]
    public void Hit_stop_expires_after_duration()
    {
        HitStop stop = new();
        stop.Trigger(10.0);

        Assert.That(stop.Active, Is.True);
        Assert.That(stop.Expired(10.0 + HitStop.Duration + 0.001), Is.True);
        Assert.That(stop.Active, Is.False);
    }

    [Test]
    public void Hit_stop_does_not_expire_early()
    {
        HitStop stop = new();
        stop.Trigger(10.0);

        Assert.That(stop.Expired(10.0 + HitStop.Duration - 0.001), Is.False);
        Assert.That(stop.Active, Is.True);
    }
}
