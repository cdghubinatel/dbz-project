using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Uma pessoa do protocolo v2: além da caixa e do estado de mão levantada,
/// carrega slot, gesto de duelo, carga e contador de disparo.
/// </summary>
public sealed class DuelPerson
{
	[JsonPropertyName("id")]
	public int Id { get; set; }

	[JsonPropertyName("slot")]
	public string Slot { get; set; } = "";

	[JsonPropertyName("gesture")]
	public string Gesture { get; set; } = "idle";

	[JsonPropertyName("charge")]
	public float Charge { get; set; }

	[JsonPropertyName("fire_seq")]
	public int FireSeq { get; set; }

	/// <summary>
	/// Carga usada no último disparo. Fica disponível mesmo depois que o
	/// serviço zera <c>charge</c>; ausente em pacotes antigos (-1).
	/// </summary>
	[JsonPropertyName("fire_charge")]
	public float FireCharge { get; set; } = -1.0f;

	[JsonPropertyName("hands_together")]
	public bool HandsTogether { get; set; }

	[JsonPropertyName("arms_extended")]
	public bool ArmsExtended { get; set; }

	[JsonPropertyName("conf")]
	public float Confidence { get; set; }

	[JsonPropertyName("box")]
	public float[] Box { get; set; } = Array.Empty<float>();
}

/// <summary>Frame do protocolo de pose, v1 ou v2.</summary>
public sealed class DuelPoseFrame
{
	[JsonPropertyName("v")]
	public int Version { get; set; }

	[JsonPropertyName("seq")]
	public long Sequence { get; set; }

	[JsonPropertyName("status")]
	public string Status { get; set; } = "ok";

	[JsonPropertyName("detected")]
	public int Detected { get; set; }

	[JsonPropertyName("raised")]
	public int Raised { get; set; }

	[JsonPropertyName("fps")]
	public float Fps { get; set; }

	[JsonPropertyName("session")]
	public string Session { get; set; } = "";

	[JsonPropertyName("people")]
	public List<DuelPerson> People { get; set; } = new();
}

/// <summary>
/// Parser puro do protocolo de pose. O Godot consome apenas este estado
/// estabilizado; nenhum keypoint entra no jogo.
/// </summary>
public static class DuelPoseProtocol
{
	public const int CurrentVersion = 2;

	private static readonly JsonSerializerOptions Options = new()
	{
		PropertyNameCaseInsensitive = true,
	};

	public static bool IsSupported(int version) => version is 1 or 2;

	public static DuelPoseFrame Parse(string json)
	{
		DuelPoseFrame frame =
			JsonSerializer.Deserialize<DuelPoseFrame>(json, Options)
			?? throw new JsonException("Frame de pose vazio.");

		frame.Status ??= "ok";
		frame.People ??= new List<DuelPerson>();

		foreach (DuelPerson person in frame.People)
		{
			person.Slot ??= "";
			person.Gesture ??= "idle";
			person.Charge = Math.Clamp(person.Charge, 0.0f, 1.0f);
			person.FireCharge = person.FireCharge < 0.0f
				? -1.0f
				: Math.Clamp(person.FireCharge, 0.0f, 1.0f);
			person.Box ??= Array.Empty<float>();
		}

		return frame;
	}
}
