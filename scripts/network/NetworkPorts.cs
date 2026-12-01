using System;

/// <summary>
/// Candidatos de porta para o servidor de rede.
///
/// O servidor tenta a porta configurada e, se estiver ocupada, as seguintes.
/// Isolado do Godot para poder ser testado fora do runtime do jogo.
/// </summary>
public static class NetworkPorts
{
	/// <summary>Quantas portas tentar a partir da configurada (inclusive).</summary>
	public const int DefaultAttempts = 11;

	public static int[] Candidates(int basePort, int attempts = DefaultAttempts)
	{
		if (attempts < 1)
			attempts = 1;

		var ports = new int[attempts];
		for (int i = 0; i < attempts; i++)
			ports[i] = basePort + i;

		return ports;
	}

	/// <summary>Última porta da faixa de fallback.</summary>
	public static int LastCandidate(int basePort, int attempts = DefaultAttempts)
	{
		int[] ports = Candidates(basePort, attempts);
		return ports[^1];
	}
}
