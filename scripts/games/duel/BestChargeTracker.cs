using System;

/// <summary>
/// Maior carga de um disparo válido. Fizzle e carga apenas segurada não contam.
/// </summary>
public sealed class BestChargeTracker
{
	public float Best { get; private set; }

	public void ObserveShot(float charge, bool fizzle)
	{
		if (fizzle)
			return;

		Best = Math.Max(Best, Math.Clamp(charge, 0.0f, 1.0f));
	}
}
