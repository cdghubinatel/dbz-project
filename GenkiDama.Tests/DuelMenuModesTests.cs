using NUnit.Framework;
using System.Linq;

namespace GenkiDama.Tests;

[TestFixture]
public class DuelMenuModesTests
{
    [Test]
    public void Resolve_returns_saved_playable_mode_or_cpu()
    {
        Assert.That(DuelMenuModes.Resolve("2p").Id, Is.EqualTo("2p"));
        Assert.That(DuelMenuModes.Resolve("cpu").Id, Is.EqualTo("cpu"));

        foreach (string saved in new[] { "", null!, "training", "tournament", "back", "lixo" })
            Assert.That(DuelMenuModes.Resolve(saved).Id, Is.EqualTo("cpu"));
    }

    [Test]
    public void Only_cpu_and_2p_are_playable_and_persist_mode()
    {
        var playable = DuelMenuModes.All.Where(mode => mode.Playable).Select(mode => mode.Id).ToArray();
        var persisting = DuelMenuModes.All.Where(mode => mode.PersistsMode).Select(mode => mode.Id).ToArray();

        Assert.That(playable, Is.EqualTo(new[] { "cpu", "2p" }));
        Assert.That(persisting, Is.EqualTo(new[] { "cpu", "2p" }));
        Assert.That(DuelMenuModes.Find("back")!.Playable, Is.False);
    }

    [Test]
    public void Routes_point_to_expected_scenes()
    {
        Assert.That(DuelMenuModes.Find("cpu")!.ScenePath, Is.EqualTo(DuelMenuModes.DuelScene));
        Assert.That(DuelMenuModes.Find("2p")!.ScenePath, Is.EqualTo(DuelMenuModes.DuelScene));
        Assert.That(DuelMenuModes.Find("training")!.ScenePath, Is.EqualTo(DuelMenuModes.TrainingScene));
        Assert.That(DuelMenuModes.Find("tournament")!.ScenePath, Is.EqualTo(DuelMenuModes.TournamentScene));
        Assert.That(DuelMenuModes.Find("back")!.ScenePath, Is.EqualTo(DuelMenuModes.ShellScene));

        Assert.That(DuelMenuModes.DuelScene, Is.EqualTo("res://scenes/games/duel/Duel.tscn"));
        Assert.That(DuelMenuModes.TrainingScene, Is.EqualTo("res://scenes/games/duel/GestureTraining.tscn"));
        Assert.That(DuelMenuModes.TournamentScene, Is.EqualTo("res://scenes/games/duel/TournamentBracket.tscn"));
        Assert.That(DuelMenuModes.ShellScene, Is.EqualTo("res://scenes/shell/GameSelect.tscn"));
    }

    [Test]
    public void All_has_five_unique_modes_and_find_rejects_unknown()
    {
        Assert.That(DuelMenuModes.All.Select(mode => mode.Id).Distinct().Count(), Is.EqualTo(5));
        Assert.That(DuelMenuModes.Find("lixo"), Is.Null);
    }
}
