using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class NetworkPortsTests
{
    [Test]
    public void Candidates_IncluiAPortaBaseEAsSeguintes()
    {
        int[] ports = NetworkPorts.Candidates(8080);

        Assert.That(ports, Has.Length.EqualTo(NetworkPorts.DefaultAttempts));
        Assert.That(ports[0], Is.EqualTo(8080));
        Assert.That(ports[^1], Is.EqualTo(8090));
    }

    [Test]
    public void Candidates_RespeitaNumeroDeTentativas()
    {
        Assert.That(NetworkPorts.Candidates(5006, 3), Is.EqualTo(new[] { 5006, 5007, 5008 }));
        Assert.That(NetworkPorts.Candidates(5006, 0), Is.EqualTo(new[] { 5006 }));
    }

    [Test]
    public void LastCandidate_FechaAFaixaPadrao()
    {
        Assert.That(NetworkPorts.LastCandidate(8080), Is.EqualTo(8090));
        Assert.That(NetworkPorts.LastCandidate(5006), Is.EqualTo(5016));
        Assert.That(NetworkPorts.LastCandidate(9000, 2), Is.EqualTo(9001));
    }
}
