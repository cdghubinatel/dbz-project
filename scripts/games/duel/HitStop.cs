/// <summary>
/// Janela de congelamento curto no impacto, medida em tempo real para não ser
/// afetada pelo próprio <c>Engine.TimeScale</c>.
/// </summary>
public sealed class HitStop
{
	public const double Duration = 0.06;

	private double _until;
	private bool _active;

	public bool Active => _active;

	public void Trigger(double now)
	{
		_until = now + Duration;
		_active = true;
	}

	public bool Expired(double now)
	{
		if (!_active || now < _until)
			return false;

		_active = false;
		return true;
	}
}
