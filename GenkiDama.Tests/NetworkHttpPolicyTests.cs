using System.IO;
using System.Text;
using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class NetworkHttpPolicyTests
{
    [Test]
    public void IsValidClientId_AceitaIdsDoNavegador()
    {
        Assert.That(NetworkHttpPolicy.IsValidClientId("abc123"), Is.True);
        Assert.That(NetworkHttpPolicy.IsValidClientId("abc_123-xyz"), Is.True);
        Assert.That(NetworkHttpPolicy.IsValidClientId(new string('a', 64)), Is.True);
    }

    [Test]
    public void IsValidClientId_RecusaTamanhoOuCaracteresInvalidos()
    {
        Assert.That(NetworkHttpPolicy.IsValidClientId(null), Is.False);
        Assert.That(NetworkHttpPolicy.IsValidClientId(""), Is.False);
        Assert.That(NetworkHttpPolicy.IsValidClientId("abc"), Is.False);
        Assert.That(NetworkHttpPolicy.IsValidClientId(new string('a', 65)), Is.False);
        Assert.That(NetworkHttpPolicy.IsValidClientId("abc 123"), Is.False);
        Assert.That(NetworkHttpPolicy.IsValidClientId("abc/123"), Is.False);
    }

    [Test]
    public void IsLoopback_ReconheceEnderecosLocais()
    {
        Assert.That(NetworkHttpPolicy.IsLoopback("127.0.0.1"), Is.True);
        Assert.That(NetworkHttpPolicy.IsLoopback("::1"), Is.True);
        Assert.That(NetworkHttpPolicy.IsLoopback("192.168.1.10"), Is.False);
        Assert.That(NetworkHttpPolicy.IsLoopback("unknown"), Is.False);
    }

    [Test]
    public void IsHostAllowed_AceitaHostLocalComOuSemPorta()
    {
        Assert.That(NetworkHttpPolicy.IsHostAllowed("localhost"), Is.True);
        Assert.That(NetworkHttpPolicy.IsHostAllowed("localhost:8080"), Is.True);
        Assert.That(NetworkHttpPolicy.IsHostAllowed("127.0.0.1:8080"), Is.True);
        Assert.That(NetworkHttpPolicy.IsHostAllowed("[::1]:8080"), Is.True);
    }

    [Test]
    public void IsHostAllowed_RecusaHostExternoOuVazio()
    {
        Assert.That(NetworkHttpPolicy.IsHostAllowed("8.8.8.8:8080"), Is.False);
        Assert.That(NetworkHttpPolicy.IsHostAllowed("example.com"), Is.False);
        Assert.That(NetworkHttpPolicy.IsHostAllowed(""), Is.False);
        Assert.That(NetworkHttpPolicy.IsHostAllowed("   "), Is.False);
    }

    [Test]
    public void IsOriginAllowed_AceitaAusenteOuMesmaPortaLocal()
    {
        Assert.That(NetworkHttpPolicy.IsOriginAllowed(null, 8080), Is.True);
        Assert.That(NetworkHttpPolicy.IsOriginAllowed("", 8080), Is.True);
        Assert.That(NetworkHttpPolicy.IsOriginAllowed("http://localhost:8080", 8080), Is.True);
        Assert.That(NetworkHttpPolicy.IsOriginAllowed("http://127.0.0.1:8080", 8080), Is.True);
    }

    [Test]
    public void IsOriginAllowed_RecusaPortaDiferenteOuHostExterno()
    {
        Assert.That(NetworkHttpPolicy.IsOriginAllowed("http://localhost:9999", 8080), Is.False);
        Assert.That(NetworkHttpPolicy.IsOriginAllowed("http://8.8.8.8:8080", 8080), Is.False);
        Assert.That(NetworkHttpPolicy.IsOriginAllowed("nao-e-url", 8080), Is.False);
    }

    [Test]
    public void IsJsonContentType_AceitaJsonComCharset()
    {
        Assert.That(NetworkHttpPolicy.IsJsonContentType("application/json"), Is.True);
        Assert.That(NetworkHttpPolicy.IsJsonContentType("application/json; charset=utf-8"), Is.True);
        Assert.That(NetworkHttpPolicy.IsJsonContentType("text/plain"), Is.False);
        Assert.That(NetworkHttpPolicy.IsJsonContentType(""), Is.False);
    }

    [Test]
    public void IsRaisedValueValid_AceitaSomenteZeroOuUm()
    {
        Assert.That(NetworkHttpPolicy.IsRaisedValueValid(0), Is.True);
        Assert.That(NetworkHttpPolicy.IsRaisedValueValid(1), Is.True);
        Assert.That(NetworkHttpPolicy.IsRaisedValueValid(2), Is.False);
        Assert.That(NetworkHttpPolicy.IsRaisedValueValid(-1), Is.False);
    }

    [Test]
    public void ReadBodyLimited_LeCorpoDentroDoLimite()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("{\"ok\":true}"));

        Assert.That(NetworkHttpPolicy.ReadBodyLimited(input, 1024), Is.EqualTo("{\"ok\":true}"));
    }

    [Test]
    public void ReadBodyLimited_RejeitaCorpoAcimaDoLimite()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(new string('a', 64)));

        Assert.Throws<InvalidDataException>(
            () => NetworkHttpPolicy.ReadBodyLimited(input, 32)
        );
    }
}
