using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class NetworkMessageTests
{
    [Test]
    public void TryParseRaise_LeValorValido()
    {
        Assert.That(NetworkMessage.TryParseRaise("{\"raised\": 12}", out int raised), Is.True);
        Assert.That(raised, Is.EqualTo(12));
    }

    [Test]
    public void TryParseRaise_LimitaAoMaximoPorCliente()
    {
        Assert.That(NetworkMessage.TryParseRaise("{\"raised\": 999}", out int raised), Is.True);
        Assert.That(raised, Is.EqualTo(NetworkMessage.MaxRaisedPerClient));
    }

    [Test]
    public void TryParseRaise_ValoresNegativosViramZero()
    {
        Assert.That(NetworkMessage.TryParseRaise("{\"raised\": -5}", out int raised), Is.True);
        Assert.That(raised, Is.EqualTo(0));
    }

    [Test]
    public void TryParseRaise_SemCampo_RetornaZero()
    {
        Assert.That(NetworkMessage.TryParseRaise("{}", out int raised), Is.True);
        Assert.That(raised, Is.EqualTo(0));
    }

    [Test]
    public void TryParseRaise_RejeitaVazioEObjetosInvalidos()
    {
        Assert.That(NetworkMessage.TryParseRaise("", out _), Is.False);
        Assert.That(NetworkMessage.TryParseRaise("   ", out _), Is.False);
        Assert.That(NetworkMessage.TryParseRaise("[1,2]", out _), Is.False);
        Assert.That(NetworkMessage.TryParseRaise("{nao-e-json}", out _), Is.False);
    }
}
