using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

/// <summary>
/// Descoberta dos endereços IPv4 reais da LAN.
///
/// Evita pegar endereços de loopback, Docker, bridges e interfaces virtuais
/// (veth/br-/virbr), que não são alcançáveis por celulares conectados ao Wi-Fi.
/// </summary>
public static class NetworkAddress
{
	private static readonly string[] IgnoredInterfacePrefixes =
	{
		"docker",
		"br-",
		"veth",
		"virbr",
		"vmnet",
		"tun",
		"tap",
		"lo",
	};

	public static IReadOnlyList<IPAddress> GetLanIPv4Addresses()
	{
		var result = new List<IPAddress>();

		try
		{
			foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
			{
				if (!IsCandidate(network))
					continue;

				IPInterfaceProperties properties;

				try
				{
					properties = network.GetIPProperties();
				}
				catch
				{
					continue;
				}

				foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
				{
					if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
						continue;

					if (IsUnusable(unicast.Address))
						continue;

					if (!result.Contains(unicast.Address))
						result.Add(unicast.Address);
				}
			}
		}
		catch
		{
			// Sem rede disponível: o chamador cai para 127.0.0.1.
		}

		return result;
	}

	public static IPAddress GetPrimaryLanIPv4()
	{
		IPAddress fallback = null;

		try
		{
			foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
			{
				if (!IsCandidate(network))
					continue;

				IPInterfaceProperties properties;

				try
				{
					properties = network.GetIPProperties();
				}
				catch
				{
					continue;
				}

				IPAddress address = null;

				foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
				{
					if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
						continue;

					if (IsUnusable(unicast.Address))
						continue;

					address = unicast.Address;
					break;
				}

				if (address == null)
					continue;

				fallback ??= address;

				bool hasGateway = properties.GatewayAddresses.Any(
					gateway => gateway.Address != null &&
							   !gateway.Address.Equals(IPAddress.Any) &&
							   gateway.Address.AddressFamily == AddressFamily.InterNetwork
				);

				if (hasGateway)
					return address;
			}
		}
		catch
		{
		}

		return fallback;
	}

	public static string GetPrimaryLanCidr()
	{
		IPAddress address = GetPrimaryLanIPv4();

		if (address == null)
			return null;

		try
		{
			foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
			{
				if (!IsCandidate(network))
					continue;

				IPInterfaceProperties properties;

				try
				{
					properties = network.GetIPProperties();
				}
				catch
				{
					continue;
				}

				foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
				{
					if (!unicast.Address.Equals(address))
						continue;

					IPAddress mask = unicast.IPv4Mask;

					if (mask == null || mask.Equals(IPAddress.Any))
						mask = IPAddress.Parse("255.255.255.0");

					byte[] ipBytes = address.GetAddressBytes();
					byte[] maskBytes = mask.GetAddressBytes();
					byte[] networkBytes = new byte[4];

					for (int i = 0; i < networkBytes.Length; i++)
						networkBytes[i] = (byte)(ipBytes[i] & maskBytes[i]);

					return $"{new IPAddress(networkBytes)}/{MaskToPrefix(mask)}";
				}
			}
		}
		catch
		{
		}

		return $"{address}/24";
	}

	public static bool IsLocalAddress(string host)
	{
		if (string.IsNullOrWhiteSpace(host))
			return false;

		if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
			return true;

		string normalized = host.Trim().Trim('[', ']');

		if (!IPAddress.TryParse(normalized, out IPAddress address))
			return false;

		if (IPAddress.IsLoopback(address))
			return true;

		try
		{
			foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
			{
				if (network.OperationalStatus != OperationalStatus.Up)
					continue;

				IPInterfaceProperties properties;

				try
				{
					properties = network.GetIPProperties();
				}
				catch
				{
					continue;
				}

				foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
				{
					if (unicast.Address.Equals(address))
						return true;
				}
			}
		}
		catch
		{
		}

		return false;
	}

	private static bool IsCandidate(NetworkInterface network)
	{
		if (network.OperationalStatus != OperationalStatus.Up)
			return false;

		if (network.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
			network.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
		{
			return false;
		}

		string name = (network.Name ?? string.Empty).ToLowerInvariant();

		return !IgnoredInterfacePrefixes.Any(
			prefix => name.StartsWith(prefix, StringComparison.Ordinal)
		);
	}

	private static bool IsUnusable(IPAddress address)
	{
		if (IPAddress.IsLoopback(address))
			return true;

		byte[] bytes = address.GetAddressBytes();

		// 0.0.0.0/8 e 169.254.0.0/16 (link-local).
		if (bytes[0] == 0)
			return true;

		if (bytes[0] == 169 && bytes[1] == 254)
			return true;

		// 224.0.0.0/4 (multicast) e 255.255.255.255.
		return bytes[0] >= 224;
	}

	private static int MaskToPrefix(IPAddress mask)
	{
		int prefix = 0;

		foreach (byte value in mask.GetAddressBytes())
		{
			for (int bit = 7; bit >= 0; bit--)
			{
				if ((value & (1 << bit)) == 0)
					return prefix;

				prefix++;
			}
		}

		return prefix;
	}
}
