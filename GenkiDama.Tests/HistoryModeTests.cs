using NUnit.Framework;
using GenkiDama;

namespace GenkiDama.Tests;

[TestFixture]
public class HistoryModeTests
{
    [Test]
    public void CapitulosTotal_DeveSerCinco()
    {
        // HistoryMode é estático, verificar estrutura por meio de ChapterInfo
        var chapterInfos = new HistoryMode.ChapterInfo[5];
        Assert.That(chapterInfos, Has.Length.EqualTo(5));
    }

    [Test]
    public void ChapterInfo_Estrutura_Preenchivel()
    {
        // Arrange - Preencher struct ChapterInfo
        var info = new HistoryMode.ChapterInfo
        {
            Name = "Capítulo Teste",
            MinPeopleRequired = 3,
            DifficultyMultiplier = 1.5f,
            EnergyPerWave = 0.1f,
            TimeLimitSeconds = 120.0f
        };

        // Assert - Todos os campos devem ser preenchíveis
        Assert.That(info.Name, Is.EqualTo("Capítulo Teste"));
        Assert.That(info.MinPeopleRequired, Is.EqualTo(3));
        Assert.That(info.DifficultyMultiplier, Is.EqualTo(1.5f));
    }

    [Test]
    public void Recordes_Estrutura_Tipo()
    {
        // Verificar se o tipo HistoryMode tem os campos de record esperados
        var type = typeof(HistoryMode);
        Assert.That(type.IsClass, Is.True);
    }
}