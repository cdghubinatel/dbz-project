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

[TestFixture]
public class GameCatalogConfigTests
{
    [Test]
    public void Validate_reports_empty_id()
    {
        var entries = new[] { new GameCatalogEntry("", "Sem id", "desc", "res://a.tscn", true, "") };

        var problems = GameCatalog.Validate(entries, _ => true);

        Assert.That(problems.Any(problem => problem.Contains("sem id")), Is.True);
    }

    [Test]
    public void MergePoseConfig_keeps_existing_values_and_adds_new_defaults()
    {
        const string existing = "{\"roi\":[0.1,0.2,0.3,0.4],\"camera_index\":1}";
        const string defaults = "{\"roi\":[0,0,1,1],\"camera_index\":0,\"duel_slots\":\"single\"}";

        string merged = GameCatalog.MergePoseConfig(existing, defaults);

        Assert.That(merged, Does.Contain("0.3"));
        Assert.That(merged, Does.Contain("\"camera_index\": 1").Or.Contain("\"camera_index\":1"));
        Assert.That(merged, Does.Contain("duel_slots"));
    }

    [Test]
    public void MergePoseConfig_updates_performance_keys_on_new_version()
    {
        const string existing = "{\"roi\":[0.1,0.2,0.3,0.4],\"fps\":6,\"config_version\":1}";
        const string defaults = "{\"roi\":[0,0,1,1],\"fps\":24,\"pose_device\":\"cuda\",\"config_version\":2}";

        string merged = GameCatalog.MergePoseConfig(existing, defaults);

        Assert.That(merged, Does.Contain("24"));
        Assert.That(merged, Does.Contain("cuda"));
        Assert.That(merged, Does.Contain("0.3"));
    }

    [Test]
    public void MergePoseConfig_falls_back_to_defaults_when_existing_is_invalid()
    {
        string merged = GameCatalog.MergePoseConfig("not json", "{\"duel_slots\":\"single\"}");

        Assert.That(merged, Does.Contain("duel_slots"));
    }
}
