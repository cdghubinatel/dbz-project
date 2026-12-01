using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;
using GenkiDama;

namespace GenkiDama.Tests;

[TestFixture]
public class HighScoreCodecTests
{
    private static HighScoreEntry Entry(
        int peak,
        float duration,
        string mode = "CÂMERA",
        long ts = 123,
        float energy = 1.0f,
        bool gate = true
    ) => new()
    {
        PeakAllies = peak,
        DurationSeconds = duration,
        Mode = mode,
        Timestamp = ts,
        FinalEnergy = energy,
        GateUnlocked = gate,
    };

    [Test]
    public void RoundTrip_PreservaCampos()
    {
        var entries = new List<HighScoreEntry>
        {
            Entry(37, 71.0f, "CÂMERA + TECLADO", 1793902026, 1.0f, true),
            Entry(12, 45.5f, "REDE LOCAL", 1793902030, 0.75f, false),
        };

        string json = HighScoreCodec.Serialize(entries);
        List<HighScoreEntry> parsed = HighScoreCodec.Deserialize(json);

        Assert.That(parsed, Has.Count.EqualTo(2));
        Assert.That(parsed[0].PeakAllies, Is.EqualTo(37));
        Assert.That(parsed[0].DurationSeconds, Is.EqualTo(71.0f));
        Assert.That(parsed[0].Mode, Is.EqualTo("CÂMERA + TECLADO"));
        Assert.That(parsed[0].Timestamp, Is.EqualTo(1793902026));
        Assert.That(parsed[0].FinalEnergy, Is.EqualTo(1.0f));
        Assert.That(parsed[0].GateUnlocked, Is.True);
        Assert.That(parsed[1].GateUnlocked, Is.False);
    }

    [Test]
    public void Deserialize_AceitaFormatoLegado()
    {
        const string json =
            "[{\"peak\":24,\"duration\":66.08,\"mode\":\"REDE LOCAL\",\"ts\":1793933742,\"energy\":1.00,\"gate\":true}]";

        List<HighScoreEntry> parsed = HighScoreCodec.Deserialize(json);

        Assert.That(parsed, Has.Count.EqualTo(1));
        Assert.That(parsed[0].PeakAllies, Is.EqualTo(24));
        Assert.That(parsed[0].Mode, Is.EqualTo("REDE LOCAL"));
        Assert.That(parsed[0].GateUnlocked, Is.True);
    }

    [Test]
    public void Deserialize_VazioOuNulo_RetornaListaVazia()
    {
        Assert.That(HighScoreCodec.Deserialize(""), Is.Empty);
        Assert.That(HighScoreCodec.Deserialize("   "), Is.Empty);
        Assert.That(HighScoreCodec.Deserialize("[]"), Is.Empty);
    }

    [Test]
    public void Deserialize_JsonInvalido_Lanca()
    {
        Assert.Throws<JsonException>(() => HighScoreCodec.Deserialize("{nao-e-json}"));
    }

    [Test]
    public void Serialize_ListaVazia_ProduzArrayVazio()
    {
        Assert.That(HighScoreCodec.Serialize(new List<HighScoreEntry>()), Is.EqualTo("[]"));
    }

    [Test]
    public void Sort_MaiorPicoPrimeiroEDuracaoMenorNoEmpate()
    {
        var entries = new List<HighScoreEntry>
        {
            Entry(10, 90.0f),
            Entry(30, 80.0f),
            Entry(10, 40.0f),
        };

        HighScoreCodec.Sort(entries);

        Assert.That(entries[0].PeakAllies, Is.EqualTo(30));
        Assert.That(entries[1].DurationSeconds, Is.EqualTo(40.0f));
        Assert.That(entries[2].DurationSeconds, Is.EqualTo(90.0f));
    }
}
