namespace GenkiDama.Tests;

[TestFixture]
public class GestureTrainingStateTests
{
    private static DuelPerson Person(bool hands = false, int fireSeq = 0, float charge = 0f) =>
        new()
        {
            Id = 1,
            Slot = "center",
            Gesture = "idle",
            FireSeq = fireSeq,
            Charge = charge,
            HandsTogether = hands,
        };

    [Test]
    public void Hands_together_marks_charge_seen()
    {
        GestureTrainingState state = new();
        state.Observe(Person(hands: true, charge: 0.2f), 0.0);

        Assert.That(state.ChargeSeen, Is.True);
        Assert.That(state.Ready, Is.False);
    }

    [Test]
    public void New_track_does_not_emit_phantom_fire()
    {
        GestureTrainingState state = new();
        state.Observe(Person(fireSeq: 4), 0.0);

        Assert.That(state.FireSeen, Is.False);
    }

    [Test]
    public void Fire_seq_increment_marks_fire_seen()
    {
        GestureTrainingState state = new();
        state.Observe(Person(fireSeq: 0), 0.0);
        state.Observe(Person(fireSeq: 1), 0.1);

        Assert.That(state.FireSeen, Is.True);
    }

    [Test]
    public void No_person_is_out_of_frame_and_ready_needs_both_steps()
    {
        GestureTrainingState state = new();
        state.Observe(Person(hands: true), 0.0);
        state.Observe(Person(fireSeq: 1), 0.1);

        Assert.That(state.Ready, Is.True);

        state.Observe(null, 0.2);

        Assert.That(state.InFrame, Is.False);
        Assert.That(state.Ready, Is.True);
    }
}
