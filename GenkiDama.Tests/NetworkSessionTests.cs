using NUnit.Framework;
using GenkiDama;

namespace GenkiDama.Tests;

[TestFixture]
public class NetworkSessionTests
{
    [Test]
    public void Token_Tem16CaracteresHexadecimais()
    {
        Assert.That(NetworkSession.Token, Has.Length.EqualTo(16));
        Assert.That(NetworkSession.Token, Does.Match("^[0-9a-f]{16}$"));
    }

    [Test]
    public void IsTokenValid_AceitaTokenDaSessao()
    {
        Assert.That(NetworkSession.IsTokenValid(NetworkSession.Token), Is.True);
    }

    [Test]
    public void IsTokenValid_RecusaTokenErradoOuVazio()
    {
        Assert.That(NetworkSession.IsTokenValid("0000000000000000"), Is.False);
        Assert.That(NetworkSession.IsTokenValid(""), Is.False);
        Assert.That(NetworkSession.IsTokenValid(null), Is.False);
    }

    [Test]
    public void BuildUrl_IncluiHostPortaEToken()
    {
        string url = NetworkSession.BuildUrl("192.168.1.10", 8080);

        Assert.That(url, Is.EqualTo($"http://192.168.1.10:8080/?t={NetworkSession.Token}"));
    }
}
