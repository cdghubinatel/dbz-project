/// <summary>
/// Fases da sequência da batalha. Tipar evita divergência entre o diretor,
/// a HUD e qualquer lógica que dependa do momento da experiência.
/// </summary>
public enum BattlePhase
{
	Idle,
	Arrival,
	Jump,
	Speech,
	Charging,
	Confrontation,
	Attack,
	Impact,
	Finished,
}
