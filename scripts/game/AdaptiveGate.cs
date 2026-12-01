using System;

/// <summary>
/// Regras puras da dificuldade adaptativa do gate de participação.
/// Sem dependência do Godot, para poder ser testada fora do runtime do jogo.
/// </summary>
public static class AdaptiveGate
{
	/// <summary>
	/// O gate deve ser relaxado agora? Só quando o adaptativo está ligado,
	/// o gate ainda não foi liberado, há uma fonte usável, o público está
	/// abaixo do mínimo e o tempo de espera foi atingido.
	/// </summary>
	public static bool ShouldRelax(
		bool enabled,
		bool gateUnlocked,
		bool sourceUsable,
		bool headcountOk,
		float lowTimerSeconds,
		float thresholdSeconds
	)
	{
		return enabled
			&& !gateUnlocked
			&& sourceUsable
			&& !headcountOk
			&& lowTimerSeconds >= thresholdSeconds;
	}

	/// <summary>Primeiro relaxamento: reduz um do mínimo original, respeitando o piso.</summary>
	public static int RelaxedMinPeople(int originalMinPeople, int floorMinPeople)
	{
		return Math.Max(floorMinPeople, originalMinPeople - 1);
	}

	/// <summary>
	/// Relaxamento progressivo: reduz conforme a taxa por segundo, sem subir
	/// o mínimo nem furar o piso.
	/// </summary>
	public static int ReducedMinPeople(
		int currentMinPeople,
		int floorMinPeople,
		float reductionRatePerSecond,
		float deltaSeconds
	)
	{
		if (deltaSeconds <= 0.0f || reductionRatePerSecond <= 0.0f)
			return currentMinPeople;

		float reduced = currentMinPeople - reductionRatePerSecond * deltaSeconds;
		int next = (int)Math.Ceiling(reduced);

		return Math.Max(floorMinPeople, Math.Min(currentMinPeople, next));
	}
}
