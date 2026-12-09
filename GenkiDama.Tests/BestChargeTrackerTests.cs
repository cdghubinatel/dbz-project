namespace GenkiDama.Tests;

[TestFixture]
public class BestChargeTrackerTests
{
    [Test]
    public void Valid_shots_raise_the_best_charge()
    {
        BestChargeTracker tracker = new();
        tracker.ObserveShot(0.6f, false);
        tracker.ObserveShot(0.5f, false);

        Assert.That(tracker.Best, Is.EqualTo(0.6f).Within(0.001f));
    }

    [Test]
    public void Fizzle_does_not_count()
    {
        BestChargeTracker tracker = new();
        tracker.ObserveShot(0.9f, true);

        Assert.That(tracker.Best, Is.EqualTo(0.0f));
    }
}
