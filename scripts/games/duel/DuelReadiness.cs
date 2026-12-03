using System;

/// <summary>
/// Decide quando o duelo pode começar: só depois que a câmera entrega um frame
/// saudável com os jogadores necessários. Evita a CPU atacar antes do serviço
/// de pose subir ou antes de alguém entrar no enquadramento.
/// </summary>
public static class DuelReadiness
{
	public static bool CanStart(
		DuelPoseFrame frame,
		bool twoPlayers,
		bool autoplay,
		bool keyboard = false
	)
	{
		if (autoplay || keyboard)
			return true;

		if (frame == null || !string.Equals(frame.Status, "ok", StringComparison.OrdinalIgnoreCase))
			return false;

		int needed = twoPlayers ? 2 : 1;
		int tracked = 0;

		foreach (DuelPerson person in frame.People)
		{
			if (!string.IsNullOrEmpty(person.Slot))
				tracked++;
		}

		return tracked >= needed;
	}
}
