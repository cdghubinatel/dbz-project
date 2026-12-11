using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GenkiDama.Tests;

[TestFixture]
public class GameSelectPreviewTests
{
    private static GameCatalogEntry Entry(
        string id,
        bool enabled = true,
        string scene = "res://a.tscn"
    ) => new(id, id.ToUpperInvariant(), "desc", scene, enabled, "res://config/pose/test.json");

    [Test]
    public void For_known_games_returns_dossier_data()
    {
        var genki = GameSelectPreview.For(Entry("genki-dama"));
        var duel = GameSelectPreview.For(Entry("duel"));

        Assert.That(genki.Kicker, Is.EqualTo("MISSÃO DE SOBREVIVÊNCIA"));
        Assert.That(genki.Emblem, Is.EqualTo(MenuEmblemKind.GenkiDama));
        Assert.That(genki.AccentHex, Is.EqualTo("ffb020"));
        Assert.That(genki.Chips, Is.EqualTo(new[] { "COOP", "CÂMERA/TECLADO", "7 ESFERAS" }));

        Assert.That(duel.Kicker, Is.EqualTo("DUELO 1 × 1"));
        Assert.That(duel.Emblem, Is.EqualTo(MenuEmblemKind.Kamehameha));
        Assert.That(duel.AccentHex, Is.EqualTo("ff7a1a"));
        Assert.That(duel.Chips, Is.EqualTo(new[] { "GESTO", "CPU OU 2P", "TORNEIO" }));
    }

    [Test]
    public void For_unknown_or_null_game_falls_back_without_throwing()
    {
        foreach (GameCatalogEntry? entry in new[] { Entry("novo-jogo"), null })
        {
            var preview = GameSelectPreview.For(entry!);

            Assert.That(preview.Kicker, Is.EqualTo("JOGO"));
            Assert.That(preview.Emblem, Is.EqualTo(MenuEmblemKind.System));
            Assert.That(preview.AccentHex, Is.EqualTo("54d9ff"));
            Assert.That(preview.Chips, Is.Empty);
        }
    }

    [Test]
    public void Build_filters_invalid_entries_and_keeps_order()
    {
        var entries = new[]
        {
            Entry("a"),
            Entry("a"),                      // duplicado
            Entry("off", enabled: false),
            Entry("missing", scene: "res://missing.tscn"),
            Entry(""),                       // id vazio
            Entry("b"),
        };

        var games = GameSelectModel.Build(entries, scene => scene != "res://missing.tscn");

        Assert.That(games.Select(game => game.Entry.Id), Is.EqualTo(new[] { "a", "b" }));
        Assert.That(games[0].Preview.Kicker, Is.EqualTo("JOGO"));
    }

    [Test]
    public void Every_enabled_catalog_game_maps_to_a_defined_emblem()
    {
        foreach (GameCatalogEntry entry in GameCatalog.All.Where(entry => entry.Enabled))
        {
            GameSelectPreviewData preview = GameSelectPreview.For(entry);

            Assert.That(Enum.IsDefined(preview.Emblem), Is.True, entry.Id);
            Assert.That(preview.AccentHex, Is.Not.Empty, entry.Id);
        }
    }

    [Test]
    public void Build_with_no_visible_games_returns_empty()
    {
        var games = GameSelectModel.Build(
            new[] { Entry("off", enabled: false), Entry("missing", scene: "res://missing.tscn") },
            _ => false
        );

        Assert.That(games, Is.Empty);
    }
}
