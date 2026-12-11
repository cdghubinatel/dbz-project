using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// Entrada do seletor de jogos. Cada jogo tem uma cena de entrada e um
/// arquivo de configuração do serviço de pose.
/// </summary>
public sealed record GameCatalogEntry(
    string Id,
    string Title,
    string Description,
    string ScenePath,
    bool Enabled,
    string PoseConfigPath
);

/// <summary>
/// Catálogo de jogos do projeto DBZ. A parte de resolução e validação é pura
/// para poder ser testada sem o Godot; os overloads sem parâmetros usam o
/// sistema de arquivos do Godot e são a interface da UI.
/// </summary>
public static class GameCatalog
{
    public const string GenkiDamaId = "genki-dama";

    private static readonly JsonSerializerOptions PoseConfigJsonOptions = new()
    {
        WriteIndented = true,
    };

    public static IReadOnlyList<GameCatalogEntry> All { get; } = new[]
    {
        new GameCatalogEntry(
            GenkiDamaId,
            "GENKI DAMA",
            "Reúna o ki da Terra e detenha o Kid Buu",
            "res://scenes/games/genki-dama/MainMenu.tscn",
            true,
            "res://config/pose/genki_dama.json"
        ),
        new GameCatalogEntry(
            "duel",
            "DUELO KAMEHAMEHA",
            "Carregue e dispare contra Kid Buu — 1x1",
            "res://scenes/games/duel/DuelMenu.tscn",
            true,
            "res://config/pose/duel.json"
        ),
    };

    public static GameCatalogEntry Find(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        return All.FirstOrDefault(entry => entry.Id == id);
    }

    public static GameCatalogEntry ResolveLast(string lastGameId) =>
        ResolveLast(lastGameId, All);

    public static GameCatalogEntry ResolveLast(string lastGameId, IEnumerable<GameCatalogEntry> entries)
    {
        var all = entries?.ToList() ?? new List<GameCatalogEntry>();
        var enabled = all.Where(entry => entry.Enabled).ToList();

        if (!string.IsNullOrWhiteSpace(lastGameId))
        {
            var match = enabled.FirstOrDefault(entry => entry.Id == lastGameId);
            if (match != null)
                return match;
        }

        return enabled.FirstOrDefault();
    }

    public static IReadOnlyList<string> Validate() =>
        Validate(All, path => ResourceLoader.Exists(path));

    public static IReadOnlyList<string> Validate(
        IEnumerable<GameCatalogEntry> entries,
        Func<string, bool> sceneExists
    )
    {
        var all = entries?.ToList() ?? new List<GameCatalogEntry>();
        var problems = new List<string>();

        foreach (var group in all.GroupBy(entry => entry.Id).Where(group => group.Count() > 1))
            problems.Add($"Id de jogo duplicado: {group.Key}");

        foreach (var entry in all)
        {
            if (string.IsNullOrWhiteSpace(entry.Id))
                problems.Add("Entrada de catálogo sem id.");

            if (string.IsNullOrWhiteSpace(entry.ScenePath) || sceneExists == null || !sceneExists(entry.ScenePath))
                problems.Add($"Cena do jogo '{entry.Id}' não existe: {entry.ScenePath}");
        }

        if (!all.Any(entry => entry.Enabled))
            problems.Add("Nenhum jogo habilitado no catálogo.");

        return problems;
    }

    public static string BuildPoseArgs(GameCatalogEntry entry)
    {
        if (entry == null)
            return "--detector pose --camera-index 0 --pose-mode lightweight";

        string configPath = EnsurePoseConfig(entry);

        return BuildPoseArgs(
            entry with { PoseConfigPath = configPath },
            System.IO.File.Exists
        );
    }

    /// <summary>
    /// Copia o padrão do jogo de <c>res://</c> para <c>user://</c> na primeira
    /// execução e devolve um caminho real de disco. O serviço Python roda fora
    /// do Godot e não consegue ler arquivos dentro do PCK exportado, por isso a
    /// cópia é lida pelo <c>FileAccess</c> do Godot e gravada em <c>user://</c>.
    /// Nas execuções seguintes, campos novos do padrão são mesclados sem
    /// sobrescrever a calibração já existente.
    /// </summary>
    public static string EnsurePoseConfig(GameCatalogEntry entry)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.PoseConfigPath))
            return string.Empty;

        const string targetDirectory = "user://pose";
        string targetResource = $"{targetDirectory}/{entry.Id}.json";
        string targetAbsolute = ProjectSettings.GlobalizePath(targetResource);

        try
        {
            DirAccess.MakeDirRecursiveAbsolute(targetDirectory);

            if (!Godot.FileAccess.FileExists(entry.PoseConfigPath))
                return System.IO.File.Exists(targetAbsolute) ? targetAbsolute : string.Empty;

            string defaults = Godot.FileAccess.GetFileAsString(entry.PoseConfigPath);

            if (string.IsNullOrWhiteSpace(defaults))
                return System.IO.File.Exists(targetAbsolute) ? targetAbsolute : string.Empty;

            string current = Godot.FileAccess.FileExists(targetResource)
                ? Godot.FileAccess.GetFileAsString(targetResource)
                : string.Empty;

            string merged = MergePoseConfig(current, defaults);

            using var file = Godot.FileAccess.Open(
                targetResource,
                Godot.FileAccess.ModeFlags.Write
            );

            file?.StoreString(merged);
        }
        catch (Exception error)
        {
            GD.PushWarning($"GameCatalog: falha ao preparar configuração de pose: {error.Message}");
        }

        // Só devolve um caminho que o processo Python consegue abrir. Se a
        // cópia falhou, omite --config e o serviço usa o padrão global.
        return System.IO.File.Exists(targetAbsolute) ? targetAbsolute : string.Empty;
    }

    /// <summary>
    /// Acrescenta ao JSON atual as chaves que só existem no padrão, mantendo
    /// todos os valores já salvos (em especial a ROI calibrada). JSON atual
    /// inválido é descartado em favor do padrão.
    /// </summary>
    private static readonly string[] PosePerformanceKeys =
    {
        "fps",
        "width",
        "height",
        "pose_device",
        "duel_gesture_on_frames",
        "duel_gesture_off_frames",
    };

    public static string MergePoseConfig(string existingJson, string defaultsJson)
    {
        JsonObject defaults = TryParseObject(defaultsJson);

        if (defaults == null)
            return existingJson ?? string.Empty;

        JsonObject existing = TryParseObject(existingJson);

        if (existing == null)
            return defaults.ToJsonString(PoseConfigJsonOptions);

        int existingVersion = TryInt(existing["config_version"]);
        int defaultsVersion = TryInt(defaults["config_version"]);

        if (defaultsVersion > existingVersion)
        {
            // Atualiza só as chaves de desempenho; ROI e câmera calibradas ficam.
            foreach (string key in PosePerformanceKeys)
            {
                if (defaults.ContainsKey(key))
                    existing[key] = defaults[key]?.DeepClone();
            }

            existing["config_version"] = defaultsVersion;
        }

        foreach (var pair in defaults)
        {
            if (!existing.ContainsKey(pair.Key))
                existing[pair.Key] = pair.Value?.DeepClone();
        }

        return existing.ToJsonString(PoseConfigJsonOptions);
    }

    private static int TryInt(JsonNode node)
    {
        try
        {
            return node?.GetValue<int>() ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private static JsonObject TryParseObject(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string BuildPoseArgs(GameCatalogEntry entry, Func<string, bool> configExists)
    {
        string args = "--detector pose --camera-index 0 --pose-mode lightweight";

        if (
            entry != null
            && !string.IsNullOrWhiteSpace(entry.PoseConfigPath)
            && configExists != null
            && configExists(entry.PoseConfigPath)
        )
        {
            args += $" --config \"{entry.PoseConfigPath}\"";
        }

        return args;
    }
}
