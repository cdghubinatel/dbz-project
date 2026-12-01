using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GenkiDama.Tests;

[TestFixture]
public class GameCatalogTests
{
    private static GameCatalogEntry Entry(string id, bool enabled = true, string scene = "res://a.tscn") =>
        new(id, id.ToUpperInvariant(), "desc", scene, enabled, "res://config/pose/test.json");

    [Test]
    public void All_has_unique_ids()
    {
        var ids = GameCatalog.All.Select(entry => entry.Id).ToArray();
        Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Length));
    }

    [Test]
    public void ResolveLast_falls_back_when_id_is_unknown_or_disabled()
    {
        var entries = new[] { Entry("a"), Entry("b", enabled: false) };

        Assert.That(GameCatalog.ResolveLast("b", entries).Id, Is.EqualTo("a"));
        Assert.That(GameCatalog.ResolveLast("zzz", entries).Id, Is.EqualTo("a"));
        Assert.That(GameCatalog.ResolveLast(null, entries).Id, Is.EqualTo("a"));
        Assert.That(GameCatalog.ResolveLast("a", entries).Id, Is.EqualTo("a"));
    }

    [Test]
    public void Validate_reports_duplicates_missing_scenes_and_empty_enabled()
    {
        var entries = new[] { Entry("a", scene: "res://missing.tscn"), Entry("a"), Entry("empty", scene: "") };

        var problems = GameCatalog.Validate(entries, _ => false);

        Assert.That(problems.Any(problem => problem.Contains("duplicado")), Is.True);
        Assert.That(problems.Any(problem => problem.Contains("não existe")), Is.True);
        Assert.That(problems.Count(problem => problem.Contains("não existe")), Is.GreaterThanOrEqualTo(2));
    }

    [Test]
    public void Validate_reports_when_no_game_is_enabled()
    {
        var problems = GameCatalog.Validate(new[] { Entry("a", enabled: false) }, _ => true);
        Assert.That(problems.Any(problem => problem.Contains("habilitado")), Is.True);
    }

    [Test]
    public void BuildPoseArgs_includes_config_only_when_file_exists()
    {
        var entry = Entry("a");

        string withConfig = GameCatalog.BuildPoseArgs(entry, _ => true);
        string withoutConfig = GameCatalog.BuildPoseArgs(entry, _ => false);

        Assert.That(withConfig, Does.Contain("--detector pose"));
        Assert.That(withConfig, Does.Contain("--config"));
        Assert.That(withoutConfig, Does.Not.Contain("--config"));
    }
}
