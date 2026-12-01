using NUnit.Framework;
using GenkiDama;

namespace GenkiDama.Tests;

[TestFixture]
public class GameSettingsTests
{
    [Test]
    public void ModoPadrao_ECamera()
    {
        // GameSettings é estática, acessar campo direto
        var modo = GameSettings.SelectedInputMode;

        // Assert - Modo padrão deve ser camera
        Assert.That(modo, Is.EqualTo(InputMode.Camera));
    }

    [Test]
    public void PodeDefinirModoNetwork()
    {
        // Act - Definir modo network
        GameSettings.SelectedInputMode = InputMode.Network;

        // Assert
        Assert.That(GameSettings.SelectedInputMode, Is.EqualTo(InputMode.Network));
    }

    [Test]
    public void PodeDefinirModoKeyboard()
    {
        // Act
        GameSettings.SelectedInputMode = InputMode.Keyboard;

        // Assert
        Assert.That(GameSettings.SelectedInputMode, Is.EqualTo(InputMode.Keyboard));
    }

    [Test]
    public void CamposPersistentes_Existem()
    {
        // Verificar campos de gameplay
        Assert.That(GameSettings.MinPeople, Is.GreaterThan(0));
        Assert.That(GameSettings.MinParticipation, Is.GreaterThan(0));
        Assert.That(GameSettings.RatePerPerson, Is.GreaterThan(0));
    }
}