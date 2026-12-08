/// <summary>
/// Conta tempo sem input e dispara uma única vez ao cruzar o limite. Puro para
/// poder ser testado sem cena.
/// </summary>
public sealed class IdleTimer
{
	private bool _announced;

	public double TimeoutSeconds { get; }
	public double Elapsed { get; private set; }
	public bool Expired => Elapsed >= TimeoutSeconds;

	public IdleTimer(double timeoutSeconds)
	{
		TimeoutSeconds = System.Math.Max(0.1, timeoutSeconds);
	}

	public bool Tick(double delta)
	{
		Elapsed += System.Math.Max(0.0, delta);

		if (!Expired || _announced)
			return false;

		_announced = true;
		return true;
	}

	public void Reset()
	{
		Elapsed = 0.0;
		_announced = false;
	}
}
