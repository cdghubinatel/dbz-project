using System.Collections.Generic;

namespace GenkiDama.Tests;

[TestFixture]
public class PoseDuelistInputTests
{
    private static DuelPoseFrame Frame(
        int fireSeq,
        float charge,
        string gesture,
        float fireCharge = -1.0f,
        int id = 1,
        string slot = "center"
    )
    {
        return new DuelPoseFrame
        {
            Version = 2,
            Status = "ok",
            Sequence = 1,
            People = new List<DuelPerson>
            {
                new()
                {
                    Id = id,
                    Slot = slot,
                    Gesture = gesture,
                    Charge = charge,
                    FireSeq = fireSeq,
                    FireCharge = fireCharge,
                },
            },
        };
    }

    [Test]
    public void Fire_uses_fire_charge_when_current_charge_has_already_decayed()
    {
        PoseDuelistInput input = new("center");

        input.Update(Frame(0, 0.6f, "charging"), 0.0);
        // Frame seguinte já veio com gesture idle/charge 0, mas guarda a carga
        // usada no disparo.
        input.Update(Frame(1, 0.0f, "idle", fireCharge: 0.9f), 0.1);

        Assert.That(input.TryConsumeFire(out float charge, out bool fizzle), Is.True);
        Assert.That(fizzle, Is.False);
        Assert.That(charge, Is.EqualTo(0.9f).Within(0.001f));
    }

    [Test]
    public void Fire_falls_back_to_charge_when_fire_charge_is_absent()
    {
        PoseDuelistInput input = new("center");

        input.Update(Frame(0, 0.6f, "charging"), 0.0);
        input.Update(Frame(1, 0.7f, "firing"), 0.1);

        Assert.That(input.TryConsumeFire(out float charge, out bool fizzle), Is.True);
        Assert.That(fizzle, Is.False);
        Assert.That(charge, Is.EqualTo(0.7f).Within(0.001f));
    }

    [Test]
    public void Fizzle_uses_fire_charge()
    {
        PoseDuelistInput input = new("center");

        input.Update(Frame(0, 0.0f, "idle"), 0.0);
        input.Update(Frame(0, 0.0f, "fizzle", fireCharge: 0.1f), 0.1);

        Assert.That(input.TryConsumeFire(out float charge, out bool fizzle), Is.True);
        Assert.That(fizzle, Is.True);
        Assert.That(charge, Is.EqualTo(0.1f).Within(0.001f));
    }

    [Test]
    public void New_track_does_not_emit_a_phantom_fire()
    {
        PoseDuelistInput input = new("center");

        input.Update(Frame(4, 0.5f, "charging", id: 7), 0.0);

        Assert.That(input.TryConsumeFire(out _, out _), Is.False);
    }

    [Test]
    public void Shot_seen_during_countdown_is_kept_until_the_fight_starts()
    {
        PoseDuelistInput input = new("center");

        input.Update(Frame(0, 0.4f, "charging"), 1.0);
        input.Update(Frame(1, 0.0f, "idle", fireCharge: 0.9f), 2.0);

        // O diretor não chama ResetPending na virada para Fight: o disparo
        // feito na contagem vale no primeiro frame da luta.
        Assert.That(input.TryConsumeFire(out float charge, out bool fizzle), Is.True);
        Assert.That(charge, Is.EqualTo(0.9f).Within(0.001f));
        Assert.That(fizzle, Is.False);
    }

    [Test]
    public void Reset_at_countdown_discards_a_shot_from_the_previous_result()
    {
        PoseDuelistInput input = new("center");

        input.Update(Frame(0, 0.4f, "charging"), 1.0);
        input.Update(Frame(1, 0.0f, "idle", fireCharge: 0.9f), 2.0);

        input.ResetPending();

        Assert.That(input.TryConsumeFire(out _, out _), Is.False);
    }
}
