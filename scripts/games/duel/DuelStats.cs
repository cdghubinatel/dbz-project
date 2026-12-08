using Godot;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

public struct DuelStatsData
{
	public int TournamentsCompleted;
	public int TournamentMatches;
	public float BestCharge;
}

/// <summary>Serialização pura do ranking, sem tocar no disco.</summary>
public static class DuelStatsCodec
{
	private sealed class Dto
	{
		[JsonPropertyName("tournaments_completed")]
		public int TournamentsCompleted { get; set; }

		[JsonPropertyName("tournament_matches")]
		public int TournamentMatches { get; set; }

		[JsonPropertyName("best_charge")]
		public float BestCharge { get; set; }
	}

	private static readonly JsonSerializerOptions Options = new()
	{
		WriteIndented = true,
	};

	public static string Serialize(DuelStatsData data)
	{
		return JsonSerializer.Serialize(
			new Dto
			{
				TournamentsCompleted = Math.Max(0, data.TournamentsCompleted),
				TournamentMatches = Math.Max(0, data.TournamentMatches),
				BestCharge = Math.Clamp(data.BestCharge, 0.0f, 1.0f),
			},
			Options
		);
	}

	public static DuelStatsData Deserialize(string json)
	{
		Dto dto = JsonSerializer.Deserialize<Dto>(json, Options) ?? new Dto();

		return new DuelStatsData
		{
			TournamentsCompleted = Math.Max(0, dto.TournamentsCompleted),
			TournamentMatches = Math.Max(0, dto.TournamentMatches),
			BestCharge = Math.Clamp(dto.BestCharge, 0.0f, 1.0f),
		};
	}
}

/// <summary>
/// Ranking do duelo, focado em torneios. Casual e atração não contam.
/// Persistido em <c>user://duel_stats.json</c>.
/// </summary>
public static class DuelStats
{
	private const string StatsPath = "user://duel_stats.json";

	private static bool _loaded;

	public static DuelStatsData Data { get; private set; }

	public static void EnsureLoaded()
	{
		if (_loaded)
			return;

		_loaded = true;

		try
		{
			if (FileAccess.FileExists(StatsPath))
				Data = DuelStatsCodec.Deserialize(FileAccess.GetFileAsString(StatsPath));
		}
		catch (Exception exception)
		{
			GD.PrintErr($"DuelStats: falha ao carregar: {exception.Message}");
			Data = default;
		}
	}

	public static DuelStatsData ApplyMatch(DuelStatsData data, float bestCharge)
	{
		data.TournamentMatches = Math.Max(0, data.TournamentMatches) + 1;
		data.BestCharge = Math.Max(
			Math.Clamp(data.BestCharge, 0.0f, 1.0f),
			Math.Clamp(bestCharge, 0.0f, 1.0f)
		);
		return data;
	}

	public static DuelStatsData ApplyCompleted(DuelStatsData data)
	{
		data.TournamentsCompleted = Math.Max(0, data.TournamentsCompleted) + 1;
		return data;
	}

	public static void RecordTournamentMatch(float bestCharge)
	{
		EnsureLoaded();
		Data = ApplyMatch(Data, bestCharge);
		Save();
	}

	public static void RecordTournamentCompleted()
	{
		EnsureLoaded();
		Data = ApplyCompleted(Data);
		Save();
	}

	public static void Save()
	{
		try
		{
			using FileAccess file = FileAccess.Open(
				StatsPath,
				FileAccess.ModeFlags.Write
			);

			if (file == null)
			{
				GD.PrintErr($"DuelStats: falha ao abrir {StatsPath}.");
				return;
			}

			file.StoreString(DuelStatsCodec.Serialize(Data));
		}
		catch (Exception exception)
		{
			GD.PrintErr($"DuelStats: falha ao salvar: {exception.Message}");
		}
	}
}
