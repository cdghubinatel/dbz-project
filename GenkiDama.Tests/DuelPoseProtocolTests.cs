using NUnit.Framework;
using System.Text.Json;

namespace GenkiDama.Tests;

[TestFixture]
public class DuelPoseProtocolTests
{
    private const string V2Frame = """
        {"v":2,"seq":10,"status":"ok","detected":2,"raised":0,"fps":12.0,
         "people":[
           {"id":7,"slot":"left","gesture":"charging","charge":0.42,"fire_seq":1,"fire_charge":0.77,"hands_together":true,"arms_extended":false,"conf":0.9,"box":[0.1,0.2,0.3,0.4]},
           {"id":8,"slot":"right","gesture":"firing","charge":2.0,"fire_seq":3,"conf":0.8,"box":[0.6,0.2,0.9,0.8]}
         ]}
        """;

    [Test]
    public void Parse_reads_duel_fields()
    {
        DuelPoseFrame frame = DuelPoseProtocol.Parse(V2Frame);

        Assert.That(frame.Version, Is.EqualTo(2));
        Assert.That(frame.Sequence, Is.EqualTo(10));
        Assert.That(frame.People, Has.Count.EqualTo(2));

        DuelPerson first = frame.People[0];
        Assert.That(first.Id, Is.EqualTo(7));
        Assert.That(first.Slot, Is.EqualTo("left"));
        Assert.That(first.Gesture, Is.EqualTo("charging"));
        Assert.That(first.Charge, Is.EqualTo(0.42f).Within(0.001f));
        Assert.That(first.FireCharge, Is.EqualTo(0.77f).Within(0.001f));
        Assert.That(first.HandsTogether, Is.True);
        Assert.That(first.ArmsExtended, Is.False);
        Assert.That(first.FireSeq, Is.EqualTo(1));
        Assert.That(first.Confidence, Is.EqualTo(0.9f).Within(0.001f));
        Assert.That(first.Box, Has.Length.EqualTo(4));
    }

    [Test]
    public void Parse_clamps_charge_and_defaults_missing_fields()
    {
        const string frame = """
            {"v":2,"detected":1,"people":[{"id":1,"charge":2.0}]}
            """;

        DuelPoseFrame parsed = DuelPoseProtocol.Parse(frame);
        DuelPerson person = parsed.People[0];

        Assert.That(person.Charge, Is.EqualTo(1.0f));
        Assert.That(person.Slot, Is.Empty);
        Assert.That(person.Gesture, Is.EqualTo("idle"));
        Assert.That(person.FireSeq, Is.EqualTo(0));
        Assert.That(person.FireCharge, Is.LessThan(0f));
    }

    [Test]
    public void Parse_defaults_missing_gesture_flags_to_false()
    {
        const string frame = """{"v":2,"detected":1,"people":[{"id":1}]}""";
        DuelPerson person = DuelPoseProtocol.Parse(frame).People[0];

        Assert.That(person.HandsTogether, Is.False);
        Assert.That(person.ArmsExtended, Is.False);
    }

    [Test]
    public void Parse_clamps_fire_charge()
    {
        const string frame = """
            {"v":2,"detected":1,"people":[{"id":1,"fire_charge":2.0}]}
            """;

        DuelPerson parsed = DuelPoseProtocol.Parse(frame).People[0];

        Assert.That(parsed.FireCharge, Is.EqualTo(1.0f));
    }

    [Test]
    public void Parse_accepts_v1_frame_without_people()
    {
        DuelPoseFrame frame = DuelPoseProtocol.Parse("""{"v":1,"detected":3,"raised":2}""");

        Assert.That(frame.People, Is.Empty);
        Assert.That(frame.Detected, Is.EqualTo(3));
    }

    [Test]
    public void IsSupported_accepts_one_and_two()
    {
        Assert.That(DuelPoseProtocol.IsSupported(1), Is.True);
        Assert.That(DuelPoseProtocol.IsSupported(2), Is.True);
        Assert.That(DuelPoseProtocol.IsSupported(3), Is.False);
    }

    [Test]
    public void Parse_rejects_invalid_json()
    {
        Assert.Throws<JsonException>(() => DuelPoseProtocol.Parse("not json"));
    }
}
