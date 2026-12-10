using System;

/// <summary>
/// Espera antes da próxima requisição de preview. Um 404 significa "serviço no
/// ar, mas ainda sem frame": nesse caso continuamos consultando rápido em vez
/// de aumentar o backoff. Só falhas reais de conexão recuam.
/// </summary>
public sealed class PreviewRetry
{
	public const float MissingFrameDelay = 0.2f;
	public const float MaxDelay = 2.0f;

	private int _failures;

	public float Delay { get; private set; }

	public void ObserveSuccess()
	{
		_failures = 0;
		Delay = 0.0f;
	}

	public void ObserveMissingFrame()
	{
		_failures = 0;
		Delay = MissingFrameDelay;
	}

	public void ObserveFailure()
	{
		_failures++;
		Delay = (float)Math.Min(MaxDelay, 0.4 * _failures);
	}
}
