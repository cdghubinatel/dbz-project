using System;

/// <summary>
/// Geometria do confronto: o ponto de encontro começa no centro e desliza na
/// direção do vencedor, com tremor que decai. Puro para poder ser testado.
/// </summary>
public static class ClashMeeting
{
	public const float BiasStrength = 0.35f;

	/// <summary>Deslocamento assinado do ponto final, em unidades de mundo.</summary>
	public static float Bias(float chargeA, float chargeB, bool winnerIsA)
	{
		float winnerCharge = winnerIsA ? chargeA : chargeB;
		float loserCharge = winnerIsA ? chargeB : chargeA;
		float advantage = Math.Clamp(winnerCharge - loserCharge, 0.0f, 1.0f);
		float bias = BiasStrength * advantage;

		return winnerIsA ? bias : -bias;
	}

	/// <summary>
	/// Fração do caminho A→B onde os feixes se encontram. Começa em 0,5 e chega
	/// ao centro deslocado com desaceleração (ease-out).
	/// </summary>
	public static float Fraction(float offset, float progress)
	{
		float t = Math.Clamp(progress, 0.0f, 1.0f);
		float eased = 1.0f - MathF.Pow(1.0f - t, 3.0f);

		return 0.5f + offset * eased;
	}

	/// <summary>
	/// Tremor normalizado em [-1, 1], mais forte no início e zerado no fim.
	/// </summary>
	public static float Shake(float progress)
	{
		float t = Math.Clamp(progress, 0.0f, 1.0f);
		float envelope = MathF.Pow(1.0f - t, 3.0f);

		return envelope * MathF.Sin(t * MathF.PI * 36.0f);
	}
}
