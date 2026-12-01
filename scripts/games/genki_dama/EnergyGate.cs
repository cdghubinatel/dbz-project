using System;

/// <summary>
/// Regras puras do gate de participação e do acúmulo de energia.
/// Não depende do Godot para poder ser testado fora do runtime do jogo.
/// </summary>
public static class EnergyGate
{
	public static float Participation(int raised, int detected)
	{
		if (detected <= 0)
			return 0.0f;

		return Math.Clamp((float)raised / detected, 0.0f, 1.0f);
	}

	public static int RequiredRaised(int detected, float minParticipation)
	{
		return (int)Math.Ceiling(minParticipation * detected);
	}

	public static int MissingPeople(int detected, int minPeople)
	{
		return Math.Max(0, minPeople - detected);
	}

	public static int MissingRaised(int raised, int requiredRaised)
	{
		return Math.Max(0, requiredRaised - raised);
	}

	public static bool HeadcountOk(int detected, int minPeople)
	{
		return detected >= minPeople;
	}

	public static bool ParticipationOk(int raised, int detected, float minParticipation)
	{
		return Participation(raised, detected) >= minParticipation;
	}

	public static bool IsUnlocked(int detected, int raised, int minPeople, float minParticipation)
	{
		return HeadcountOk(detected, minPeople)
			&& ParticipationOk(raised, detected, minParticipation);
	}

	public static float Cap(bool unlocked, float lockedCap)
	{
		return unlocked ? 1.0f : lockedCap;
	}

	public static int EffectivePeople(int raised, int maxEffectivePeople)
	{
		return Math.Min(raised, Math.Max(1, maxEffectivePeople));
	}

	public static float Accumulate(
		float target,
		int effectivePeople,
		float ratePerPerson,
		float delta,
		float cap
	)
	{
		float next = target + effectivePeople * ratePerPerson * delta;
		return Math.Min(next, cap);
	}
}
