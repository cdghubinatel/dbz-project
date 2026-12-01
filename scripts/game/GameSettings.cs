using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Configurações persistentes de jogabilidade e usabilidade.
/// São carregadas uma vez e compartilhadas entre o menu e a batalha.
/// </summary>
public static class GameSettings
{
	private const string SettingsPath = "user://settings.cfg";
	private const string HighScoresPath = "user://highscores.json";

	public static bool ParticipationGateEnabled = true;
	public static int MinPeople = 4;
	public static float MinParticipation = 0.70f;
	public static float LockedCap = 0.85f;
	public static int MaxEffectivePeople = 8;
	public static float RatePerPerson = 0.08f;

	public static InputMode SelectedInputMode = InputMode.Camera;

	public static bool ShowSensorPanel = true;
	public static bool ShowSubtitles = true;
	public static bool ReduceMotion = false;
	public static bool ReduceFlashing = false;
	public static bool CalmMode = false;

	public static float MasterVolume = 1.0f;
	public static float MusicVolume = 0.80f;
	public static float VoiceVolume = 1.0f;

	private static bool _loaded;

	// High Scores
	public static List<HighScoreEntry> HighScores = new();
	private const int MaxHighScores = 10;

	public struct HighScoreEntry
	{
		public int PeakAllies;
		public float DurationSeconds;
		public string Mode;
		public long Timestamp; // Unix timestamp
		public float FinalEnergy;
		public bool GateUnlocked;
	}

	public static void EnsureLoaded()
	{
		if (_loaded)
			return;

		_loaded = true;
		Load();
		LoadHighScores();
	}

	public static void Load()
	{
		var config = new ConfigFile();
		Error error = config.Load(SettingsPath);

		if (error != Error.Ok)
			return;

		ParticipationGateEnabled = config
			.GetValue("gameplay", "gate_enabled", ParticipationGateEnabled)
			.AsBool();

		MinPeople = config
			.GetValue("gameplay", "min_people", MinPeople)
			.AsInt32();

		MinParticipation = config
			.GetValue("gameplay", "min_participation", MinParticipation)
			.AsSingle();

		LockedCap = config
			.GetValue("gameplay", "locked_cap", LockedCap)
			.AsSingle();

		MaxEffectivePeople = config
			.GetValue("gameplay", "max_effective_people", MaxEffectivePeople)
			.AsInt32();

		RatePerPerson = config
			.GetValue("gameplay", "rate_per_person", RatePerPerson)
			.AsSingle();

		string inputMode = config
			.GetValue("input", "mode", InputModeInfo.ToId(SelectedInputMode))
			.AsString();

		SelectedInputMode = InputModeInfo.FromId(inputMode);

		ShowSensorPanel = config
			.GetValue("usability", "show_sensor_panel", ShowSensorPanel)
			.AsBool();

		ShowSubtitles = config
			.GetValue("usability", "show_subtitles", ShowSubtitles)
			.AsBool();

		ReduceMotion = config
			.GetValue("usability", "reduce_motion", ReduceMotion)
			.AsBool();

		ReduceFlashing = config
			.GetValue("usability", "reduce_flashing", ReduceFlashing)
			.AsBool();

		CalmMode = config
			.GetValue("usability", "calm_mode", CalmMode)
			.AsBool();

		MasterVolume = config
			.GetValue("usability", "master_volume", MasterVolume)
			.AsSingle();

		MusicVolume = config
			.GetValue("usability", "music_volume", MusicVolume)
			.AsSingle();

		VoiceVolume = config
			.GetValue("usability", "voice_volume", VoiceVolume)
			.AsSingle();

		ClampValues();
	}

	private static void LoadHighScores()
	{
		HighScores.Clear();

		if (!FileAccess.FileExists(HighScoresPath))
			return;

		try
		{
			string json = FileAccess.GetFileAsString(HighScoresPath);
			if (string.IsNullOrEmpty(json))
				return;

			List<HighScoreDto> entries = JsonSerializer.Deserialize<List<HighScoreDto>>(json);
			if (entries == null)
				return;

			foreach (HighScoreDto entry in entries)
			{
				HighScores.Add(new HighScoreEntry
				{
					PeakAllies = entry.Peak,
					DurationSeconds = entry.Duration,
					Mode = entry.Mode ?? "",
					Timestamp = entry.Timestamp,
					FinalEnergy = entry.Energy,
					GateUnlocked = entry.Gate
				});
			}

			SortHighScores();
		}
		catch (System.Exception ex)
		{
			GD.PrintErr($"GameSettings: erro ao carregar high scores: {ex.Message}");
			HighScores.Clear();
		}
	}

	private sealed class HighScoreDto
	{
		[JsonPropertyName("peak")] public int Peak { get; set; }
		[JsonPropertyName("duration")] public float Duration { get; set; }
		[JsonPropertyName("mode")] public string Mode { get; set; } = "";
		[JsonPropertyName("ts")] public long Timestamp { get; set; }
		[JsonPropertyName("energy")] public float Energy { get; set; }
		[JsonPropertyName("gate")] public bool Gate { get; set; }
	}

	private static void SortHighScores()
	{
		HighScores.Sort((a, b) =>
		{
			int cmp = b.PeakAllies.CompareTo(a.PeakAllies);
			if (cmp != 0) return cmp;
			return a.DurationSeconds.CompareTo(b.DurationSeconds);
		});
	}

	public static void AddHighScore(int peakAllies, float durationSeconds, string mode, float finalEnergy, bool gateUnlocked)
	{
		var entry = new HighScoreEntry
		{
			PeakAllies = peakAllies,
			DurationSeconds = durationSeconds,
			Mode = mode,
			Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
			FinalEnergy = finalEnergy,
			GateUnlocked = gateUnlocked
		};

		HighScores.Add(entry);

		SortHighScores();

		if (HighScores.Count > MaxHighScores)
			HighScores.RemoveRange(MaxHighScores, HighScores.Count - MaxHighScores);

		SaveHighScores();
	}

	private static void SaveHighScores()
	{
		try
		{
			var entries = new List<HighScoreDto>(HighScores.Count);
			foreach (HighScoreEntry hs in HighScores)
			{
				entries.Add(new HighScoreDto
				{
					Peak = hs.PeakAllies,
					Duration = hs.DurationSeconds,
					Mode = hs.Mode,
					Timestamp = hs.Timestamp,
					Energy = hs.FinalEnergy,
					Gate = hs.GateUnlocked
				});
			}

			string json = JsonSerializer.Serialize(entries);

			using var file = FileAccess.Open(HighScoresPath, FileAccess.ModeFlags.Write);
			if (file != null)
			{
				file.StoreString(json);
			}
			else
			{
				GD.PrintErr($"GameSettings: falha ao abrir arquivo para salvar high scores: {HighScoresPath}");
			}
		}
		catch (Exception ex)
		{
			GD.PrintErr($"GameSettings: erro ao salvar high scores: {ex.Message}");
		}
	}

	public static void ResetToDefaults()
	{
		ParticipationGateEnabled = true;
		MinPeople = 4;
		MinParticipation = 0.70f;
		LockedCap = 0.85f;
		MaxEffectivePeople = 8;
		RatePerPerson = 0.08f;

		SelectedInputMode = InputMode.Camera;

		ShowSensorPanel = true;
		ShowSubtitles = true;
		ReduceMotion = false;
		ReduceFlashing = false;

		CalmMode = false;

		MasterVolume = 1.0f;
		MusicVolume = 0.80f;
		VoiceVolume = 1.0f;

		Save();
	}

	public static void Save()
	{
		ClampValues();

		var config = new ConfigFile();
		config.SetValue("gameplay", "gate_enabled", ParticipationGateEnabled);
		config.SetValue("gameplay", "min_people", MinPeople);
		config.SetValue("gameplay", "min_participation", MinParticipation);
		config.SetValue("gameplay", "locked_cap", LockedCap);
		config.SetValue("gameplay", "max_effective_people", MaxEffectivePeople);
		config.SetValue("gameplay", "rate_per_person", RatePerPerson);

		config.SetValue("input", "mode", InputModeInfo.ToId(SelectedInputMode));

		config.SetValue("usability", "show_sensor_panel", ShowSensorPanel);
		config.SetValue("usability", "show_subtitles", ShowSubtitles);
		config.SetValue("usability", "reduce_motion", ReduceMotion);
		config.SetValue("usability", "reduce_flashing", ReduceFlashing);
		config.SetValue("usability", "calm_mode", CalmMode);
		config.SetValue("usability", "master_volume", MasterVolume);
		config.SetValue("usability", "music_volume", MusicVolume);
		config.SetValue("usability", "voice_volume", VoiceVolume);

		Error error = config.Save(SettingsPath);

		if (error != Error.Ok)
			GD.PrintErr($"GameSettings: falha ao salvar '{SettingsPath}': {error}");
	}

	public static void ApplyTo(EnergyManager energy)
	{
		if (energy == null)
			return;

		energy.ParticipationGateEnabled = ParticipationGateEnabled;
		energy.MinPeople = MinPeople;
		energy.MinParticipation = MinParticipation;
		energy.LockedCap = LockedCap;
		energy.MaxEffectivePeople = MaxEffectivePeople;
		energy.RatePerPerson = RatePerPerson;
	}

	public static void ApplyAudio()
	{
		AudioBuses.Ensure();
		AudioBuses.SetMusicVolumeLinear(MusicVolume);
		SetBusVolumeLinear(AudioBuses.Voice, VoiceVolume);
		SetBusVolumeLinear("Master", MasterVolume);
	}

	private static void SetBusVolumeLinear(string bus, float linear)
	{
		int index = AudioServer.GetBusIndex(bus);

		if (index < 0)
			return;

		AudioServer.SetBusVolumeDb(index, LinearToDb(linear));
	}

	private static float LinearToDb(float linear)
	{
		return linear <= 0.0001f ? -80.0f : Mathf.LinearToDb(linear);
	}

	private static void ClampValues()
	{
		MinPeople = Mathf.Clamp(MinPeople, 1, 30);
		MinParticipation = Mathf.Clamp(MinParticipation, 0.0f, 1.0f);
		LockedCap = Mathf.Clamp(LockedCap, 0.0f, 1.0f);
		MaxEffectivePeople = Mathf.Clamp(MaxEffectivePeople, 1, 30);
		RatePerPerson = Mathf.Clamp(RatePerPerson, 0.001f, 0.50f);
		MasterVolume = Mathf.Clamp(MasterVolume, 0.0f, 1.0f);
		MusicVolume = Mathf.Clamp(MusicVolume, 0.0f, 1.0f);
		VoiceVolume = Mathf.Clamp(VoiceVolume, 0.0f, 1.0f);
	}
}
