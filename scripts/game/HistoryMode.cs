using Godot;
using System;
using System.Collections.Generic;
using System.Text;
using System.Globalization;

/// <summary>
/// Modo História - Sistema de capítulos progressivos com dificuldade adaptativa.
/// Cada capítulo tem parâmetros únicos e records são persistidos por capítulo.
/// </summary>
public static class HistoryMode
{
    // Caminhos de persistência
    private const string HistoryPath = "user://history.json";
    private const string SettingsPath = "user://settings.cfg";

    // Capítulos da história (progressivamente mais difíceis)
    public struct ChapterInfo
    {
        public string Name;
        public BattlePhase[] Phases; // Fases que compõem este capítulo
        public float MinEnergyRequired; // Energia mínima para começar
        public float EnergyPerWave; // Taxa de ganho de energia
        public float TimeLimitSeconds; // Limite de tempo
        public int MinPeopleRequired; // Pessoas mínimas
        public float DifficultyMultiplier; // Multiplicador de dificuldade
    }

    // Capítulo atual
    private static int _currentChapterIndex = 0;
    private static float _chapterStartEnergy = 0.0f;
    private static DateTime _chapterStartTime = DateTime.MinValue;

    // Records por capítulo (Melhor pico, melhor duração, etc.)
    public struct ChapterRecords
    {
        public int PeakAllies;
        public float DurationSeconds;
        public float FinalEnergy;
        public DateTime Timestamp;
        public bool GateUnlocked;
    }

    private static readonly Dictionary<int, ChapterRecords> _chapterRecords = new();

    // Lista de capítulos da história
    public static readonly ChapterInfo[] Chapters =
    {
        new ChapterInfo
        {
            Name = "CAPÍTULO 1: Chegada de Buu",
            Phases = new[] { BattlePhase.Arrival, BattlePhase.Jump },
            MinEnergyRequired = 0.1f,
            EnergyPerWave = 0.05f,
            TimeLimitSeconds = 180.0f,
            MinPeopleRequired = 4,
            DifficultyMultiplier = 1.0f
        },
        new ChapterInfo
        {
            Name = "CAPÍTULO 2: Apelo de Goku",
            Phases = new[] { BattlePhase.Speech, BattlePhase.Charging },
            MinEnergyRequired = 0.3f,
            EnergyPerWave = 0.08f,
            TimeLimitSeconds = 240.0f,
            MinPeopleRequired = 5,
            DifficultyMultiplier = 1.3f
        },
        new ChapterInfo
        {
            Name = "CAPÍTULO 3: Confrontação",
            Phases = new[] { BattlePhase.Confrontation },
            MinEnergyRequired = 0.5f,
            EnergyPerWave = 0.10f,
            TimeLimitSeconds = 300.0f,
            MinPeopleRequired = 6,
            DifficultyMultiplier = 1.6f
        },
        new ChapterInfo
        {
            Name = "CAPÍTULO 4: Genki Dama Carregada",
            Phases = new[] { BattlePhase.Attack },
            MinEnergyRequired = 0.7f,
            EnergyPerWave = 0.12f,
            TimeLimitSeconds = 120.0f,
            MinPeopleRequired = 7,
            DifficultyMultiplier = 2.0f
        },
        new ChapterInfo
        {
            Name = "CAPÍTULO 5: Impacto Final",
            Phases = new[] { BattlePhase.Impact },
            MinEnergyRequired = 0.9f,
            EnergyPerWave = 0.15f,
            TimeLimitSeconds = 90.0f,
            MinPeopleRequired = 8,
            DifficultyMultiplier = 2.5f
        }
    };

    /// <summary>
    /// Obtém o capítulo atual
    /// </summary>
    public static int CurrentChapterIndex => _currentChapterIndex;

    /// <summary>
    /// Obtém info do capítulo atual
    /// </summary>
    public static ChapterInfo CurrentChapter => Chapters[_currentChapterIndex];

    /// <summary>
    /// Obtém records do capítulo atual
    /// </summary>
    public static ChapterRecords CurrentChapterRecords
    {
        get
        {
            if (!_chapterRecords.ContainsKey(_currentChapterIndex))
                _chapterRecords[_currentChapterIndex] = new ChapterRecords();
            return _chapterRecords[_currentChapterIndex];
        }
    }

    /// <summary>
    /// Define o capítulo atual
    /// </summary>
    public static void SetCurrentChapter(int chapterIndex)
    {
        if (chapterIndex < 0 || chapterIndex >= Chapters.Length)
        {
            GD.PrintErr($"HistoryMode: capítulo inválido {chapterIndex}");
            return;
        }

        _currentChapterIndex = chapterIndex;
        _chapterStartEnergy = 0.0f;
        _chapterStartTime = DateTime.UtcNow;

        GD.Print($"HistoryMode: iniciando {Chapters[_currentChapterIndex].Name}");
    }

    /// <summary>
    /// Chama quando uma fase muda - lida com progressão de capítulo
    /// </summary>
    public static void OnPhaseChanged(BattlePhase phase)
    {
        // Lógica simples: ao terminar um ciclo de fases, avançar capítulo
        // Isso é um exemplo - pode ser refinado conforme necessidade
        if (phase == BattlePhase.Impact || phase == BattlePhase.Finished)
        {
            // Pequena delay antes de avançar
            GD.Print($"HistoryMode: fase {phase} finalizada, verando avanço de capítulo...");
        }
    }

    /// <summary>
    /// Conclui o capítulo atual e grava records se aplicável
    /// </summary>
    /// <param name="peakAllies">Número máximo de aliados simultâneos</param>
    /// <param name="durationSeconds">Duração em segundos</param>
    /// <param name="finalEnergy">Energia final alcançada</param>
    /// <param name="gateUnlocked">Se o gate foi liberado</param>
    public static void CompleteCurrentChapter(int peakAllies, float durationSeconds, float finalEnergy, bool gateUnlocked)
    {
        var records = CurrentChapterRecords;

        // Atualizar record de pico de aliados
        if (peakAllies > records.PeakAllies)
            records.PeakAllies = peakAllies;

        // Atualizar duração se for maior
        if (durationSeconds > records.DurationSeconds)
            records.DurationSeconds = durationSeconds;

        // Atualizar energia final se maior
        if (finalEnergy > records.FinalEnergy)
            records.FinalEnergy = finalEnergy;

        records.Timestamp = DateTime.UtcNow;
        records.GateUnlocked = gateUnlocked;

        _chapterRecords[_currentChapterIndex] = records;

        // Salvar todos os records
        SaveChapterRecords();

        GD.Print($"HistoryMode: capítulo concluído! Picos: {peakAllies} aliados, {durationSeconds:F1}s, energia: {finalEnergy:F2}");
    }

    /// <summary>
    /// Reinicia o capítulo corrente
    /// </summary>
    public static void ResetCurrentChapter()
    {
        _chapterStartEnergy = 0.0f;
        _chapterStartTime = DateTime.MinValue;
    }

    /// <summary>
    /// Conclui história completa
    /// </summary>
    public static bool IsStoryComplete()
    {
        return _currentChapterIndex >= Chapters.Length - 1 &&
               CurrentChapterRecords.PeakAllies >= 8;
    }

    /// <summary>
    /// Obtifica se pode avançar para próximo capítulo
    /// </summary>
    public static bool CanAdvanceChapter()
    {
        if (_currentChapterIndex >= Chapters.Length - 1)
            return false;

        var records = CurrentChapterRecords;
        var nextChapter = Chapters[_currentChapterIndex + 1];

        // Pode avançar se: já tem good record no capítulo atual E energia suficiente
        return records.PeakAllies >= 4 || records.FinalEnergy >= nextChapter.MinEnergyRequired;
    }

    /// <summary>
    /// Avança para próximo capítulo se possível
    /// </summary>
    /// <returns>true se avançou</returns>
    public static bool TryAdvanceChapter()
    {
        if (!CanAdvanceChapter())
            return false;

        SetCurrentChapter(_currentChapterIndex + 1);
        return true;
    }

    /// <summary>
    /// Obtém progresso percentual atual no capítulo
    /// </summary>
    public static float GetChapterProgress()
    {
        if (_currentChapterIndex < 0 || _currentChapterIndex >= Chapters.Length)
            return 0.0f;

        var chapter = Chapters[_currentChapterIndex];
        var elapsed = (float)(DateTime.UtcNow - _chapterStartTime).TotalSeconds;
        var energy = 0.0f; // TODO: pegar do EnergyManager

        // Progresso baseado em energia e tempo
        float energyProgress = Mathf.Clamp((energy - chapter.MinEnergyRequired) / (1.0f - chapter.MinEnergyRequired), 0.0f, 1.0f);
        float timeProgress = Mathf.Clamp(elapsed / chapter.TimeLimitSeconds, 0.0f, 1.0f);

        return Mathf.Clamp((energyProgress + timeProgress) / 2.0f, 0.0f, 1.0f);
    }

    /// <summary>
    /// Obtém o nome do capítulo atual para display
    /// </summary>
    public static string GetCurrentChapterDisplayName()
    {
        return Chapters.Length > 0 ? Chapters[_currentChapterIndex].Name : "História";
    }

    /// <summary>
    /// Obtém total de capítulos
    /// </summary>
    public static int GetTotalChapters() => Chapters.Length;

    /// <summary>
    /// Obtém capítulos concluídos
    /// </summary>
    public static int GetCompletedChapters()
    {
        int completed = 0;
        for (int i = 0; i < _chapterRecords.Count; i++)
        {
            if (_chapterRecords[i].PeakAllies > 0)
                completed++;
        }
        return completed;
    }

    /// <summary>
    /// Salva records de capítulos no disco
    /// </summary>
    private static void SaveChapterRecords()
    {
        try
        {
            var sb = new StringBuilder();
            sb.Append('{');

            // Cada capítulo como chave
            int idx = 0;
            foreach (var (key, records) in _chapterRecords)
            {
                if (idx > 0) sb.Append(',');
                idx++;

                sb.Append($"\"{key}\":{{");
                sb.Append($"\"peak\":{records.PeakAllies},");
                sb.Append($"\"duration\":{records.DurationSeconds.ToString("0.00", CultureInfo.InvariantCulture)},");
                sb.Append($"\"energy\":{records.FinalEnergy.ToString("0.00", CultureInfo.InvariantCulture)},");
                sb.Append($"\"ts\":{new DateTimeOffset(records.Timestamp).ToUnixTimeSeconds()},");
                sb.Append($"\"gate\":{records.GateUnlocked.ToString().ToLowerInvariant()}");
                sb.Append('}');
            }

            sb.Append('}');

            using var file = FileAccess.Open(HistoryPath, FileAccess.ModeFlags.Write);
            if (file != null)
            {
                file.StoreString(sb.ToString());
            }
            else
            {
                GD.PrintErr($"HistoryMode: falha ao abrir {HistoryPath} para gravar");
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"HistoryMode: erro ao salvar records: {ex.Message}");
        }
    }

    /// <summary>
    /// Carrega records de capítulos do disco
    /// </summary>
    public static void Load()
    {
        try
        {
            if (!FileAccess.FileExists(HistoryPath))
                return;

            string json = FileAccess.GetFileAsString(HistoryPath);
            if (string.IsNullOrEmpty(json))
                return;

            // Parse simples: {"0":{"peak":5,"duration":120.50,"energy":0.80,"ts":1234567890,"gate":true},"1":{...}}
            var trimmed = json.Trim();
            if (!trimmed.StartsWith("{"))
                return;

            // Remover chaves externas
            string content = trimmed.Substring(1, trimmed.Length - 2);
            if (string.IsNullOrEmpty(content))
                return;

            // Separar entradas por },
            // Formato: "0":{"peak":5,...},"1":{"peak":3,...}
            var chaptersContent = content.Split(new[] { "}," }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string chapterEntry in chaptersContent)
            {
                string clean = chapterEntry.Trim().TrimEnd('}');
                if (string.IsNullOrEmpty(clean))
                    continue;

                // Extrair número do capítulo
                int chapterIdx = -1;
                foreach (char c in clean)
                {
                    if (char.IsDigit(c))
                    {
                        chapterIdx = chapterIdx * 10 + (c - '0');
                    }
                }

                if (chapterIdx < 0 || chapterIdx >= Chapters.Length)
                    continue;

                // Parse do entry
                var records = ParseChapterEntry(clean + "}");
                if (records.HasValue)
                {
                    _chapterRecords[chapterIdx] = records.Value;
                }
            }

            GD.Print($"HistoryMode: carregados {_chapterRecords.Count} de {Chapters.Length} capítulos de records");
        }
        catch (Exception ex)
        {
            GD.PrintErr($"HistoryMode: erro ao carregar records: {ex.Message}");
        }
    }

    private static ChapterRecords? ParseChapterEntry(string json)
    {
        try
        {
            int peak = ExtractInt(json, "peak");
            float duration = ExtractFloat(json, "duration");
            float energy = ExtractFloat(json, "energy");
            long ts = ExtractLong(json, "ts");
            bool gate = ExtractBool(json, "gate");

            return new ChapterRecords
            {
                PeakAllies = peak,
                DurationSeconds = duration,
                FinalEnergy = energy,
                Timestamp = DateTimeOffset.FromUnixTimeSeconds(ts).DateTime,
                GateUnlocked = gate
            };
        }
        catch
        {
            return null;
        }
    }

    private static int ExtractInt(string json, string key)
    {
        string pattern = $"\"{key}\":";
        int idx = json.IndexOf(pattern);
        if (idx < 0) return 0;
        idx += pattern.Length;
        int end = json.IndexOfAny(new[] { ',', '}' }, idx);
        if (end < 0) end = json.Length;
        return int.TryParse(json.Substring(idx, end - idx).Trim(), out int v) ? v : 0;
    }

    private static float ExtractFloat(string json, string key)
    {
        string pattern = $"\"{key}\":";
        int idx = json.IndexOf(pattern);
        if (idx < 0) return 0f;
        idx += pattern.Length;
        int end = json.IndexOfAny(new[] { ',', '}' }, idx);
        if (end < 0) end = json.Length;
        return float.TryParse(json.Substring(idx, end - idx).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f;
    }

    private static long ExtractLong(string json, string key)
    {
        string pattern = $"\"{key}\":";
        int idx = json.IndexOf(pattern);
        if (idx < 0) return 0;
        idx += pattern.Length;
        int end = json.IndexOfAny(new[] { ',', '}' }, idx);
        if (end < 0) end = json.Length;
        return long.TryParse(json.Substring(idx, end - idx).Trim(), out long v) ? v : 0;
    }

    private static bool ExtractBool(string json, string key)
    {
        string pattern = $"\"{key}\":";
        int idx = json.IndexOf(pattern);
        if (idx < 0) return false;
        idx += pattern.Length;
        int end = json.IndexOfAny(new[] { ',', '}' }, idx);
        if (end < 0) end = json.Length;
        string val = json.Substring(idx, end - idx).Trim().ToLowerInvariant();
        return val == "true";
    }
}