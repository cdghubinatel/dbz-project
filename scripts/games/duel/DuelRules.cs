using System;

/// <summary>Resultado de um round ou partida do duelo.</summary>
public enum DuelRoundOutcome
{
	None,
	A,
	B,
	Draw,
}

/// <summary>
/// Regras puras do Duelo Kamehameha: dano, confronto, fim de round e formato
/// melhor de 3 com morte súbita. Sem nós nem estado de cena.
/// </summary>
public static class DuelRules
{
	public const int MaxHp = 100;
	public const float MinCharge = 0.25f;
	public const float FireCooldownSeconds = 0.6f;
	public const float FizzleCooldownSeconds = 1.0f;
	public const float ClashWindowSeconds = 0.2f;
	public const float RoundSeconds = 45.0f;
	public const int WinsToTakeMatch = 2;

	public static int Damage(float charge)
	{
		float clamped = Math.Clamp(charge, 0.0f, 1.0f);

		if (clamped < MinCharge)
			return 0;

		return (int)MathF.Round(10.0f + 40.0f * clamped, MidpointRounding.AwayFromZero);
	}

	public static int ClashDamage(float chargeA, float chargeB)
	{
		float difference = MathF.Abs(
			Math.Clamp(chargeA, 0.0f, 1.0f) - Math.Clamp(chargeB, 0.0f, 1.0f)
		);

		// Empate é stalemate; qualquer vantagem já machuca o perdedor, para o
		// confronto não virar um no-op de 1-3 de dano.
		if (difference <= 0.0f)
			return 0;

		return (int)MathF.Round(10.0f + 30.0f * difference, MidpointRounding.AwayFromZero);
	}

	public static DuelRoundOutcome RoundOutcome(int hpA, int hpB)
	{
		if (hpA <= 0 && hpB <= 0)
			return DuelRoundOutcome.Draw;

		if (hpA != hpB)
			return hpA < hpB ? DuelRoundOutcome.B : DuelRoundOutcome.A;

		return DuelRoundOutcome.Draw;
	}

	public static bool MatchIsOver(int winsA, int winsB) =>
		(winsA >= WinsToTakeMatch || winsB >= WinsToTakeMatch) && winsA != winsB;

	public static bool NeedsSuddenDeath(int winsA, int winsB) =>
		winsA == WinsToTakeMatch && winsB == WinsToTakeMatch;
}
