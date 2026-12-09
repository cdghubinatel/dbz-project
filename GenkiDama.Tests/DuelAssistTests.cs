namespace GenkiDama.Tests;

[TestFixture]
public class DuelAssistTests
{
    private sealed class FakeInput : IDuelistInput
    {
        public bool OutOfFrame { get; init; }
        public float Charge { get; init; }

        public void Update(DuelPoseFrame frame, double now) { }

        public bool TryConsumeFire(out float charge, out bool fizzle)
        {
            charge = 0.0f;
            fizzle = false;
            return false;
        }

        public void ResetPending() { }
    }

    [Test]
    public void Full_charge_text_asks_to_fire()
    {
        IDuelistInput input = new FakeInput { Charge = 0.99f };

        Assert.That(DuelAssist.IsFullCharge(0.99f), Is.True);
        Assert.That(DuelAssist.Text("P1", input, "GOKU"), Does.Contain("CARGA MÁXIMA"));
    }

    [Test]
    public void Below_threshold_keeps_normal_charge_text()
    {
        IDuelistInput input = new FakeInput { Charge = 0.60f };

        Assert.That(DuelAssist.IsFullCharge(0.60f), Is.False);
        Assert.That(DuelAssist.Text("P1", input, "GOKU"), Does.Contain("ESTIQUE"));
    }

    [Test]
    public void Full_charge_threshold_is_inclusive()
    {
        Assert.That(DuelAssist.IsFullCharge(0.98f), Is.True);
        Assert.That(DuelAssist.IsFullCharge(0.97f), Is.False);
    }

    [Test]
    public void Result_hint_matches_the_mode()
    {
        Assert.That(DuelAssist.ResultHint(true, false), Is.Empty);
        Assert.That(DuelAssist.ResultHint(false, true), Does.Contain("CHAVE"));
        Assert.That(DuelAssist.ResultHint(false, false), Does.Contain("REVANCHE"));
    }
}
