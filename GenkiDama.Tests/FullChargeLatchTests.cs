namespace GenkiDama.Tests;

[TestFixture]
public class FullChargeLatchTests
{
    [Test]
    public void Activates_at_the_full_charge_threshold()
    {
        FullChargeLatch latch = new();

        Assert.That(latch.Update(0.97f), Is.False);
        Assert.That(latch.Update(0.98f), Is.True);
    }

    [Test]
    public void Stays_active_between_release_and_activate()
    {
        // A carga oscila no limiar; sem histerese o pulso liga e desliga a cada
        // frame. Entre 93% e 98% o estado anterior é mantido.
        FullChargeLatch latch = new();
        latch.Update(0.99f);

        Assert.That(latch.Update(0.96f), Is.True);
        Assert.That(latch.Update(0.94f), Is.True);
    }

    [Test]
    public void Releases_only_below_the_release_threshold()
    {
        FullChargeLatch latch = new();
        latch.Update(0.99f);

        Assert.That(latch.Update(0.93f), Is.True);
        Assert.That(latch.Update(0.92f), Is.False);
        Assert.That(latch.Update(0.95f), Is.False);
    }
}
