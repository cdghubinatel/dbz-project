using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Geometria resumida do gesto para o diagnóstico do treino. Campos opcionais:
/// pacotes antigos não trazem <c>diag</c> e o jogo continua funcionando.
/// </summary>
public sealed class GestureDiagnostics
{
	[JsonPropertyName("torso")]
	public float Torso { get; set; } = -1.0f;

	[JsonPropertyName("torso_source")]
	public string TorsoSource { get; set; } = "";

	[JsonPropertyName("visible")]
	public int Visible { get; set; }

	[JsonPropertyName("wrist_conf")]
	public float[] WristConfidence { get; set; } = Array.Empty<float>();

	[JsonPropertyName("hip_conf")]
	public float[] HipConfidence { get; set; } = Array.Empty<float>();

	[JsonPropertyName("elbow")]
	public float[] ElbowDegrees { get; set; } = Array.Empty<float>();
}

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

	[JsonPropertyName("diag")]
	public GestureDiagnostics Diagnostics { get; set; }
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

	[JsonPropertyName("telemetry")]
	public bool Telemetry { get; set; }

	[JsonPropertyName("recording")]
	public string Recording { get; set; } = "";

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
		frame.Recording ??= "";

		foreach (DuelPerson person in frame.People)
		{
			person.Slot ??= "";
			person.Gesture ??= "idle";
			person.Charge = Math.Clamp(person.Charge, 0.0f, 1.0f);
			person.FireCharge = person.FireCharge < 0.0f
				? -1.0f
				: Math.Clamp(person.FireCharge, 0.0f, 1.0f);
			person.Box ??= Array.Empty<float>();

			if (person.Diagnostics is not null)
			{
				GestureDiagnostics diag = person.Diagnostics;
				diag.TorsoSource ??= "";
				diag.Torso = diag.Torso < 0.0f
					? -1.0f
					: Math.Clamp(diag.Torso, 0.0f, 1.0f);
				diag.Visible = Math.Clamp(diag.Visible, 0, 17);
				diag.WristConfidence = NormalizeScores(diag.WristConfidence);
				diag.HipConfidence = NormalizeScores(diag.HipConfidence);
				diag.ElbowDegrees ??= Array.Empty<float>();
			}
		}

		return frame;
	}

	private static float[] NormalizeScores(float[] values)
	{
		if (values is null)
			return Array.Empty<float>();

		return values
			.Select(value => value < 0.0f ? -1.0f : Math.Clamp(value, 0.0f, 1.0f))
			.ToArray();
	}
}
