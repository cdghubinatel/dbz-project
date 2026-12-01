using NUnit.Framework;
using GenkiDama;

namespace GenkiDama.Tests;

[TestFixture]
public class EnergyManagerTests
{
    [Test]
    public void GateLiberado_QuandoParticipacaoSuficiente()
    {
        // Arrange - Criar instância e configurar
        var manager = new EnergyManager
        {
            MinPeople = 3,
            MinParticipation = 0.7f,
            RatePerPerson = 0.08f,
            MaxEffectivePeople = 8,
            ParticipationGateEnabled = true
        };

        // Act - 27 pessoas: energy = 27 * 0.08 = 2.16, participation = 2.16/3 = 0.72 >= 0.7
        manager.SetEnergyDirect(27f);

        // Assert - Gate deve estar liberado
        Assert.That(manager.GateUnlocked, Is.True, "Com 27 pessoas participation >= 0.7, gate deve liberar");
    }

    [Test]
    public void GateNaoLiberado_ComParticipacaoBaixa()
    {
        // Arrange
        var manager = new EnergyManager
        {
            MinPeople = 3,
            MinParticipation = 0.7f,
            RatePerPerson = 0.08f,
            MaxEffectivePeople = 8,
            ParticipationGateEnabled = true
        };

        // Act - 20 pessoas: energy = 20 * 0.08 = 1.6, participation = 1.6/3 = 0.533 < 0.7
        manager.SetEnergyDirect(20f);

        // Assert - Gate NÃO deve estar liberado
        Assert.That(manager.GateUnlocked, Is.False, "Com 20 pessoas participation < 0.7, gate deve permanecer fechado");
    }

    [Test]
    public void CalculoParticipacao_Correto()
    {
        // Arrange
        var manager = new EnergyManager
        {
            MinPeople = 3,
            RatePerPerson = 0.08f
        };

        // Act - 25 pessoas * 0.08 = 2.0 energia
        manager.SetEnergyDirect(25f);

        // Assert - participation = 2.0 / 3 = 0.667
        Assert.That(manager.Participation, Is.EqualTo(0.667f).Within(0.01));
    }

    [Test]
    public void EnergiaDireta_CalculoCorreto()
    {
        // Arrange
        var manager = new EnergyManager
        {
            RatePerPerson = 0.08f
        };

        // Act
        manager.SetEnergyDirect(25f);

        // Assert - 25 * 0.08 = 2.0 energia
        Assert.That(manager.Participation, Is.EqualTo(2.0f / 3.0f).Within(0.001));
    }
}