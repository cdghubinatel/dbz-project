using System;
using System.Text.Json;

/// <summary>
/// Leitura das mensagens JSON aceitas pela entrada TCP do servidor de rede.
/// Isolado do Godot para poder ser testado fora do runtime do jogo.
/// </summary>
public static class NetworkMessage
{
	/// <summary>Teto de pessoas levantadas reportadas por um único cliente.</summary>
	public const int MaxRaisedPerClient = 100;

	/// <summary>
	/// Tenta ler <c>{"raised": N}</c>. Retorna <c>false</c> se o corpo não for
	/// um objeto JSON válido; <c>true</c> caso contrário, com o valor limitado
	/// entre 0 e <see cref="MaxRaisedPerClient"/> (ausente vira 0).
	/// </summary>
	public static bool TryParseRaise(string json, out int raised)
	{
		raised = 0;

		if (string.IsNullOrWhiteSpace(json))
			return false;

		try
		{
			using JsonDocument doc = JsonDocument.Parse(json);

			if (doc.RootElement.ValueKind != JsonValueKind.Object)
				return false;

			int value = 0;
			if (doc.RootElement.TryGetProperty("raised", out JsonElement element) &&
				element.ValueKind == JsonValueKind.Number &&
				element.TryGetInt32(out int parsed))
			{
				value = parsed;
			}

			raised = Math.Clamp(value, 0, MaxRaisedPerClient);
			return true;
		}
		catch (JsonException)
		{
			return false;
		}
	}
}
