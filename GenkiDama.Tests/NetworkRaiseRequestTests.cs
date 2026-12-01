using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class NetworkRaiseRequestTests
{
    [Test]
    public void TryParse_LeClienteERaised()
    {
        bool ok = NetworkRaiseRequest.TryParse(
            "{\"client_id\":\"abc123\",\"raised\":1}",
            out string clientId,
            out int raised
        );

        Assert.That(ok, Is.True);
        Assert.That(clientId, Is.EqualTo("abc123"));
        Assert.That(raised, Is.EqualTo(1));
    }

    [Test]
    public void TryParse_RaisedAusenteViraZero()
    {
        bool ok = NetworkRaiseRequest.TryParse(
            "{\"client_id\":\"abc123\"}",
            out string clientId,
            out int raised
        );

        Assert.That(ok, Is.True);
        Assert.That(clientId, Is.EqualTo("abc123"));
        Assert.That(raised, Is.EqualTo(0));
    }

    [Test]
    public void TryParse_RecusaRaisedForaDeZeroOuUm()
    {
        Assert.That(NetworkRaiseRequest.TryParse("{\"client_id\":\"abc123\",\"raised\":2}", out _, out _), Is.False);
        Assert.That(NetworkRaiseRequest.TryParse("{\"client_id\":\"abc123\",\"raised\":-1}", out _, out _), Is.False);
        Assert.That(NetworkRaiseRequest.TryParse("{\"client_id\":\"abc123\",\"raised\":\"1\"}", out _, out _), Is.False);
        Assert.That(NetworkRaiseRequest.TryParse("{\"client_id\":\"abc123\",\"raised\":true}", out _, out _), Is.False);
    }

    [Test]
    public void TryParse_RecusaClientIdInvalido()
    {
        Assert.That(NetworkRaiseRequest.TryParse("{\"raised\":1}", out _, out _), Is.False);
        Assert.That(NetworkRaiseRequest.TryParse("{\"client_id\":\"abc\",\"raised\":1}", out _, out _), Is.False);
        Assert.That(NetworkRaiseRequest.TryParse("{\"client_id\":123456,\"raised\":1}", out _, out _), Is.False);
    }

    [Test]
    public void TryParse_RecusaCorpoVazioArrayOuJsonInvalido()
    {
        Assert.That(NetworkRaiseRequest.TryParse("", out _, out _), Is.False);
        Assert.That(NetworkRaiseRequest.TryParse("   ", out _, out _), Is.False);
        Assert.That(NetworkRaiseRequest.TryParse("[]", out _, out _), Is.False);
        Assert.That(NetworkRaiseRequest.TryParse("{nao-e-json}", out _, out _), Is.False);
    }
}
