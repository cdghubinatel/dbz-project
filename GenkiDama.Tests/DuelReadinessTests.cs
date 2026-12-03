using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class DuelReadinessTests
{
    private static DuelPerson Person(string slot) => new() { Id = 1, Slot = slot };

    private static DuelPoseFrame Frame(string status, params string[] slots)
    {
        var frame = new DuelPoseFrame { Status = status };

        foreach (string slot in slots)
            frame.People.Add(Person(slot));

        return frame;
    }

    [Test]
    public void Autoplay_starts_without_camera()
    {
        Assert.That(DuelReadiness.CanStart(null, false, true), Is.True);
    }

    [Test]
    public void Waits_without_a_healthy_frame()
    {
        Assert.That(DuelReadiness.CanStart(null, false, false), Is.False);
        Assert.That(DuelReadiness.CanStart(Frame("stale", "center"), false, false), Is.False);
        Assert.That(DuelReadiness.CanStart(Frame("offline", "center"), false, false), Is.False);
    }

    [Test]
    public void Single_player_needs_one_tracked_person()
    {
        Assert.That(DuelReadiness.CanStart(Frame("ok"), false, false), Is.False);
        Assert.That(DuelReadiness.CanStart(Frame("ok", "center"), false, false), Is.True);
    }

    [Test]
    public void Two_players_need_both_slots()
    {
        Assert.That(DuelReadiness.CanStart(Frame("ok", "left"), true, false), Is.False);
        Assert.That(DuelReadiness.CanStart(Frame("ok", "left", "right"), true, false), Is.True);
    }
}
