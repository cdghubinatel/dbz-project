using NUnit.Framework;
using GenkiDama;

namespace GenkiDama.Tests;

[TestFixture]
public class EnergyGateTests
{
    [Test]
    public void Participation_CalculaRazao()
    {
        Assert.That(EnergyGate.Participation(3, 4), Is.EqualTo(0.75f));
    }

    [Test]
    public void Participation_SemPessoas_EZero()
    {
        Assert.That(EnergyGate.Participation(0, 0), Is.EqualTo(0.0f));
        Assert.That(EnergyGate.Participation(5, 0), Is.EqualTo(0.0f));
    }

    [Test]
    public void Participation_ClampaEntreZeroEUm()
    {
        Assert.That(EnergyGate.Participation(5, 4), Is.EqualTo(1.0f));
        Assert.That(EnergyGate.Participation(-1, 4), Is.EqualTo(0.0f));
    }

    [Test]
    public void Gate_LiberaComPessoasEParticipacaoSuficientes()
    {
        Assert.That(EnergyGate.IsUnlocked(4, 3, 4, 0.70f), Is.True);
        Assert.That(EnergyGate.IsUnlocked(10, 7, 4, 0.70f), Is.True);
    }

    [Test]
    public void Gate_NaoLiberaSemPessoasSuficientes()
    {
        Assert.That(EnergyGate.IsUnlocked(3, 3, 4, 0.70f), Is.False);
    }

    [Test]
    public void Gate_NaoLiberaComParticipacaoBaixa()
    {
        Assert.That(EnergyGate.IsUnlocked(4, 2, 4, 0.70f), Is.False);
    }

    [Test]
    public void RequiredRaised_ArredondaParaCima()
    {
        Assert.That(EnergyGate.RequiredRaised(30, 0.70f), Is.EqualTo(21));
        Assert.That(EnergyGate.RequiredRaised(3, 0.70f), Is.EqualTo(3));
        Assert.That(EnergyGate.RequiredRaised(0, 0.70f), Is.EqualTo(0));
    }

    [Test]
    public void Missing_CalculaPessoasEFaltantes()
    {
        Assert.That(EnergyGate.MissingPeople(2, 4), Is.EqualTo(2));
        Assert.That(EnergyGate.MissingPeople(6, 4), Is.EqualTo(0));
        Assert.That(EnergyGate.MissingRaised(3, 5), Is.EqualTo(2));
        Assert.That(EnergyGate.MissingRaised(6, 5), Is.EqualTo(0));
    }

    [Test]
    public void Cap_DependeDoGate()
    {
        Assert.That(EnergyGate.Cap(true, 0.85f), Is.EqualTo(1.0f));
        Assert.That(EnergyGate.Cap(false, 0.85f), Is.EqualTo(0.85f));
    }

    [Test]
    public void EffectivePeople_RespeitaTetoEMinimoDeUm()
    {
        Assert.That(EnergyGate.EffectivePeople(10, 8), Is.EqualTo(8));
        Assert.That(EnergyGate.EffectivePeople(3, 8), Is.EqualTo(3));
        Assert.That(EnergyGate.EffectivePeople(3, 0), Is.EqualTo(1));
        Assert.That(EnergyGate.EffectivePeople(0, 8), Is.EqualTo(0));
    }

    [Test]
    public void Accumulate_SomaERespeitaCap()
    {
        float energy = EnergyGate.Accumulate(0.0f, 2, 0.08f, 1.0f, 0.85f);
        Assert.That(energy, Is.EqualTo(0.16f).Within(0.0001f));

        energy = EnergyGate.Accumulate(0.80f, 8, 0.08f, 1.0f, 0.85f);
        Assert.That(energy, Is.EqualTo(0.85f).Within(0.0001f));
    }
}
