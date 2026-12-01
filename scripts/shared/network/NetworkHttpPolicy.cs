using System;
using System.IO;
using System.Net;

/// <summary>
/// Regras puras de validação das requisições HTTP do modo rede.
/// Sem Godot, para poderem ser testadas fora do runtime do jogo.
/// </summary>
public static class NetworkHttpPolicy
{
	public static bool IsValidClientId(string value)
	{
		if (string.IsNullOrWhiteSpace(value) || value.Length < 6 || value.Length > 64)
			return false;

		foreach (char c in value)
		{
			if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
				return false;
		}

		return true;
	}

	public static bool IsLoopback(string address)
	{
		return IPAddress.TryParse(address, out IPAddress parsed) &&
			   IPAddress.IsLoopback(parsed);
	}

	/// <summary>
	/// Aceita apenas hosts locais. Remove a porta e os colchetes de IPv6
	/// antes de delegar para <see cref="NetworkAddress.IsLocalAddress"/>.
	/// </summary>
	public static bool IsHostAllowed(string host)
	{
		if (string.IsNullOrWhiteSpace(host))
			return false;

		string hostOnly = host;

		if (hostOnly.StartsWith("[", StringComparison.Ordinal))
		{
			int end = hostOnly.IndexOf(']');
			if (end > 0)
				hostOnly = hostOnly.Substring(1, end - 1);
		}
		else
		{
			int colon = hostOnly.IndexOf(':');
			if (colon >= 0)
				hostOnly = hostOnly.Substring(0, colon);
		}

		return NetworkAddress.IsLocalAddress(hostOnly);
	}

	/// <summary>
	/// Origem ausente é aceita (clientes não-browser). Quando presente, precisa
	/// apontar para um host local e para a mesma porta da requisição.
	/// </summary>
	public static bool IsOriginAllowed(string origin, int expectedPort)
	{
		if (string.IsNullOrEmpty(origin))
			return true;

		if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri uri))
			return false;

		return uri.Port == expectedPort && NetworkAddress.IsLocalAddress(uri.Host);
	}

	public static bool IsJsonContentType(string contentType)
	{
		return !string.IsNullOrEmpty(contentType) &&
			   contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>Somente 0 (não doando) ou 1 (dando energia) são aceitos.</summary>
	public static bool IsRaisedValueValid(int raised)
	{
		return raised == 0 || raised == 1;
	}

	/// <summary>
	/// Lê o corpo até o limite. Lança <see cref="InvalidDataException"/>
	/// quando o corpo ultrapassa o limite permitido.
	/// </summary>
	public static string ReadBodyLimited(Stream input, int maxBytes)
	{
		byte[] buffer = new byte[1024];
		using var output = new MemoryStream();
		int total = 0;
		int read;

		while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
		{
			total += read;
			if (total > maxBytes)
				throw new InvalidDataException("corpo da requisição muito grande");

			output.Write(buffer, 0, read);
		}

		return System.Text.Encoding.UTF8.GetString(output.ToArray());
	}
}
