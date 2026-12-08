namespace GenkiDama.Tests;

[TestFixture]
public class IdleTimerTests
{
    [Test]
    public void Tick_returns_true_once_when_timeout_is_reached()
    {
        IdleTimer timer = new(20.0);

        Assert.That(timer.Tick(19.0), Is.False);
        Assert.That(timer.Tick(1.0), Is.True);
        Assert.That(timer.Tick(1.0), Is.False);
        Assert.That(timer.Expired, Is.True);
    }

    [Test]
    public void Reset_restarts_the_countdown()
    {
        IdleTimer timer = new(5.0);
        timer.Tick(5.0);
        timer.Reset();

        Assert.That(timer.Expired, Is.False);
        Assert.That(timer.Elapsed, Is.EqualTo(0.0).Within(0.001));
    }
}
