using System.Text.Json;

/// <summary>
/// Leitura do corpo de <c>POST /api/raise</c>. Separado do servidor HTTP
/// para poder ser testado sem sockets nem Godot.
/// </summary>
public static class NetworkRaiseRequest
{
	public static bool TryParse(string body, out string clientId, out int raised)
	{
		clientId = "";
		raised = 0;

		if (string.IsNullOrWhiteSpace(body))
			return false;

		try
		{
			using JsonDocument doc = JsonDocument.Parse(body);
			JsonElement root = doc.RootElement;

			if (root.ValueKind != JsonValueKind.Object)
				return false;

			string rawId = null;
			if (root.TryGetProperty("client_id", out JsonElement cid) &&
				cid.ValueKind == JsonValueKind.String)
			{
				rawId = cid.GetString();
			}

			if (!NetworkHttpPolicy.IsValidClientId(rawId))
				return false;

			int value = 0;
			if (root.TryGetProperty("raised", out JsonElement r))
			{
				if (r.ValueKind != JsonValueKind.Number ||
					!r.TryGetInt32(out value) ||
					!NetworkHttpPolicy.IsRaisedValueValid(value))
				{
					return false;
				}
			}

			clientId = rawId;
			raised = value;
			return true;
		}
		catch (JsonException)
		{
			return false;
		}
	}
}
