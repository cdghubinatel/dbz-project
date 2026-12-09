using Godot;

/// <summary>
/// Textos e cores da assistência do duelo. Puro para poder ser testado sem HUD.
/// </summary>
public static class DuelAssist
{
	public const float FullCharge = 0.98f;

	public static bool IsFullCharge(float charge) => charge >= FullCharge;

	public static string ResultHint(bool attract, bool tournament)
	{
		if (attract)
			return "";

		if (tournament)
			return "VOLTANDO À CHAVE...";

		return "ENTER PARA REVANCHE  //  VOLTANDO AO MENU...";
	}

	public static string Text(string player, IDuelistInput input, string character)
	{
		if (input is CpuDuelistInput)
			return $"{player}  •  {character}  //  CPU";

		if (input.OutOfFrame)
			return $"{player}  //  ENTRE NO ENQUADRAMENTO";

		if (IsFullCharge(input.Charge))
			return $"{player}  //  CARGA MÁXIMA — DISPARE!";

		if (input.Charge >= DuelRules.MinCharge)
			return $"{player}  //  ESTIQUE OS BRAÇOS PARA DISPARAR!";

		if (input.Charge > 0.03f)
			return $"{player}  //  CARREGANDO {input.Charge * 100.0f:0}%";

		return $"{player}  //  MÃOS JUNTAS NO QUADRIL";
	}

	public static Color Color(IDuelistInput input)
	{
		if (input is CpuDuelistInput)
			return new Color(0.55f, 0.62f, 0.72f);

		if (input.OutOfFrame)
			return new Color(1.0f, 0.45f, 0.45f);

		if (IsFullCharge(input.Charge))
			return new Color(1.0f, 0.92f, 0.45f);

		return input.Charge >= DuelRules.MinCharge
			? new Color(1.0f, 0.78f, 0.30f)
			: new Color(0.45f, 0.85f, 1.0f);
	}
}
