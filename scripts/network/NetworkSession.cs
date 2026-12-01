using System;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Token efêmero da sessão de rede.
///
/// O QR Code exibido no jogo carrega esse token. Doações vindas de outras
/// máquinas da LAN só são aceitas com ele; requisições de loopback continuam
/// liberadas para testes no próprio PC. O token muda a cada início do jogo,
/// então o QR Code antigo deixa de funcionar após reiniciar.
/// </summary>
public static class NetworkSession
{
	private static readonly string SessionToken =
		Guid.NewGuid().ToString("N").Substring(0, 16);

	public static string Token => SessionToken;

	public static string BuildUrl(string host, int port)
	{
		return $"http://{host}:{port}/?t={SessionToken}";
	}

	public static bool IsTokenValid(string candidate)
	{
		if (string.IsNullOrEmpty(candidate))
			return false;

		byte[] expected = Encoding.UTF8.GetBytes(SessionToken);
		byte[] actual = Encoding.UTF8.GetBytes(candidate);

		return CryptographicOperations.FixedTimeEquals(expected, actual);
	}
}
