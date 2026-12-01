using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Registro de uma partida concluída. Mantido fora de <see cref="GameSettings"/>
/// para que a (de)serialização possa ser testada sem o runtime do Godot.
/// </summary>
public struct HighScoreEntry
{
	public int PeakAllies;
	public float DurationSeconds;
	public string Mode;
	public long Timestamp;
	public float FinalEnergy;
	public bool GateUnlocked;
}

/// <summary>
/// (De)serialização dos high scores em JSON, no formato persistido em
/// <c>user://highscores.json</c>.
/// </summary>
public static class HighScoreCodec
{
	private sealed class HighScoreDto
	{
		[JsonPropertyName("peak")] public int Peak { get; set; }
		[JsonPropertyName("duration")] public float Duration { get; set; }
		[JsonPropertyName("mode")] public string Mode { get; set; } = "";
		[JsonPropertyName("ts")] public long Timestamp { get; set; }
		[JsonPropertyName("energy")] public float Energy { get; set; }
		[JsonPropertyName("gate")] public bool Gate { get; set; }
	}

	public static string Serialize(IReadOnlyList<HighScoreEntry> entries)
	{
		var dtos = new List<HighScoreDto>(entries.Count);
		foreach (HighScoreEntry entry in entries)
		{
			dtos.Add(new HighScoreDto
			{
				Peak = entry.PeakAllies,
				Duration = entry.DurationSeconds,
				Mode = entry.Mode ?? "",
				Timestamp = entry.Timestamp,
				Energy = entry.FinalEnergy,
				Gate = entry.GateUnlocked
			});
		}

		return JsonSerializer.Serialize(dtos);
	}

	public static List<HighScoreEntry> Deserialize(string json)
	{
		var result = new List<HighScoreEntry>();
		if (string.IsNullOrWhiteSpace(json))
			return result;

		List<HighScoreDto> dtos = JsonSerializer.Deserialize<List<HighScoreDto>>(json);
		if (dtos == null)
			return result;

		foreach (HighScoreDto dto in dtos)
		{
			result.Add(new HighScoreEntry
			{
				PeakAllies = dto.Peak,
				DurationSeconds = dto.Duration,
				Mode = dto.Mode ?? "",
				Timestamp = dto.Timestamp,
				FinalEnergy = dto.Energy,
				GateUnlocked = dto.Gate
			});
		}

		return result;
	}

	/// <summary>Maior pico primeiro; em empate, a partida mais rápida.</summary>
	public static void Sort(List<HighScoreEntry> entries)
	{
		entries.Sort((a, b) =>
		{
			int cmp = b.PeakAllies.CompareTo(a.PeakAllies);
			if (cmp != 0) return cmp;
			return a.DurationSeconds.CompareTo(b.DurationSeconds);
		});
	}
}
