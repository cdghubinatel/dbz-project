using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class AdaptiveGateTests
{
    [Test]
    public void ShouldRelax_SoRelaxaComTodosOsRequisitos()
    {
        Assert.That(
            AdaptiveGate.ShouldRelax(true, false, true, false, 15.0f, 15.0f),
            Is.True
        );
    }

    [Test]
    public void ShouldRelax_NaoRelaxaAntesDoTempo()
    {
        Assert.That(
            AdaptiveGate.ShouldRelax(true, false, true, false, 14.9f, 15.0f),
            Is.False
        );
    }

    [Test]
    public void ShouldRelax_NaoRelaxaComGateLiberadoOuFonteInvalida()
    {
        Assert.That(
            AdaptiveGate.ShouldRelax(true, true, true, false, 30.0f, 15.0f),
            Is.False
        );
        Assert.That(
            AdaptiveGate.ShouldRelax(true, false, false, false, 30.0f, 15.0f),
            Is.False
        );
    }

    [Test]
    public void ShouldRelax_NaoRelaxaComPublicoSuficienteOuAdaptativoDesligado()
    {
        Assert.That(
            AdaptiveGate.ShouldRelax(true, false, true, true, 30.0f, 15.0f),
            Is.False
        );
        Assert.That(
            AdaptiveGate.ShouldRelax(false, false, true, false, 30.0f, 15.0f),
            Is.False
        );
    }

    [Test]
    public void RelaxedMinPeople_ReduzUmRespeitandoOPiso()
    {
        Assert.That(AdaptiveGate.RelaxedMinPeople(4, 2), Is.EqualTo(3));
        Assert.That(AdaptiveGate.RelaxedMinPeople(2, 2), Is.EqualTo(2));
        Assert.That(AdaptiveGate.RelaxedMinPeople(1, 2), Is.EqualTo(2));
    }

    [Test]
    public void ReducedMinPeople_ReduzConformeOTempo()
    {
        Assert.That(AdaptiveGate.ReducedMinPeople(4, 2, 1.0f, 0.5f), Is.EqualTo(4));
        Assert.That(AdaptiveGate.ReducedMinPeople(4, 2, 1.0f, 1.0f), Is.EqualTo(3));
        Assert.That(AdaptiveGate.ReducedMinPeople(4, 2, 1.0f, 1.1f), Is.EqualTo(3));
    }

    [Test]
    public void ReducedMinPeople_NaoDesceDoPisoENaoSobe()
    {
        Assert.That(AdaptiveGate.ReducedMinPeople(3, 2, 1.0f, 10.0f), Is.EqualTo(2));
        Assert.That(AdaptiveGate.ReducedMinPeople(2, 2, 1.0f, 10.0f), Is.EqualTo(2));
        Assert.That(AdaptiveGate.ReducedMinPeople(4, 2, -1.0f, 1.0f), Is.EqualTo(4));
        Assert.That(AdaptiveGate.ReducedMinPeople(4, 2, 1.0f, 0.0f), Is.EqualTo(4));
    }
}
