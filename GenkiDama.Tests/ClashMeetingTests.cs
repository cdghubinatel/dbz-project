namespace GenkiDama.Tests;

[TestFixture]
public class ClashMeetingTests
{
    [Test]
    public void Bias_is_zero_on_a_tie()
    {
        Assert.That(ClashMeeting.Bias(0.5f, 0.5f, true), Is.EqualTo(0.0f));
    }

    [Test]
    public void Bias_points_toward_the_winner()
    {
        Assert.That(
            ClashMeeting.Bias(0.8f, 0.4f, true),
            Is.EqualTo(0.14f).Within(0.0001f)
        );
        Assert.That(
            ClashMeeting.Bias(0.4f, 0.8f, false),
            Is.EqualTo(-0.14f).Within(0.0001f)
        );
    }

    [Test]
    public void Fraction_starts_at_the_center_and_ends_at_the_biased_point()
    {
        Assert.That(ClashMeeting.Fraction(0.2f, 0f), Is.EqualTo(0.5f).Within(0.0001f));
        Assert.That(ClashMeeting.Fraction(0.2f, 1f), Is.EqualTo(0.7f).Within(0.0001f));
    }

    [Test]
    public void Fraction_is_clamped_and_monotonic()
    {
        Assert.That(ClashMeeting.Fraction(0.2f, -1f), Is.EqualTo(0.5f).Within(0.0001f));
        Assert.That(ClashMeeting.Fraction(0.2f, 2f), Is.EqualTo(0.7f).Within(0.0001f));

        float previous = ClashMeeting.Fraction(0.2f, 0f);

        for (int step = 1; step <= 20; step++)
        {
            float current = ClashMeeting.Fraction(0.2f, step / 20f);
            Assert.That(current, Is.GreaterThanOrEqualTo(previous));
            previous = current;
        }
    }

    [Test]
    public void Shake_decays_to_zero_and_stays_bounded()
    {
        Assert.That(ClashMeeting.Shake(1f), Is.EqualTo(0.0f).Within(0.0001f));
        Assert.That(Math.Abs(ClashMeeting.Shake(0.25f)), Is.LessThanOrEqualTo(1.0f));
        Assert.That(Math.Abs(ClashMeeting.Shake(0.75f)), Is.LessThanOrEqualTo(0.5f));
    }
}
