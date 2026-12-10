using NUnit.Framework;
using System;

namespace GenkiDama.Tests;

[TestFixture]
public class LandmarkRecordingTests
{
    [Test]
    public void Builds_path_under_user_pose()
    {
        string path = LandmarkRecording.BuildPath("/tmp/user/", new DateTime(2026, 12, 10, 14, 30, 0));
        Assert.That(path, Is.EqualTo("/tmp/user/pose/landmarks-20261210-143000.jsonl"));
    }

    [Test]
    public void Quotes_the_service_argument()
    {
        Assert.That(
            LandmarkRecording.BuildArgument("/tmp/DBZ Project/pose/landmarks.jsonl"),
            Is.EqualTo("--record-landmarks \"/tmp/DBZ Project/pose/landmarks.jsonl\"")
        );
    }
}
