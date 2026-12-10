/// <summary>
/// Histerese do aviso de carga máxima. Liga em 98% e só desliga abaixo de 93%,
/// para o pulso da barra não piscar quando a carga oscila no limiar.
/// </summary>
public sealed class FullChargeLatch
{
	public const float Activate = 0.98f;
	public const float Release = 0.93f;

	public bool Active { get; private set; }

	public bool Update(float charge)
	{
		if (!Active && charge >= Activate)
			Active = true;
		else if (Active && charge < Release)
			Active = false;

		return Active;
	}
}
