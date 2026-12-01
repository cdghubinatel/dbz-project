using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Tenta liberar a porta do modo de rede no firewall do sistema.
///
/// A liberação só é solicitada quando o firewall está ativo e a regra ainda
/// não existe. No Linux usamos pkexec (janela gráfica de autorização) para
/// UFW/firewalld; no Windows usamos UAC via PowerShell. Em headless/testes
/// nada é solicitado: apenas a instrução manual é registrada no log.
/// </summary>
public static class NetworkFirewall
{
	private const int ShortTimeoutMs = 5000;
	private const int ElevationTimeoutMs = 120000;

	private static int _state; // 0 = idle, 1 = executando, 2 = concluído

	public static void EnsureAccessInBackground(int port, bool allowPrompt)
	{
		if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
			return;

		Task.Run(() =>
		{
			try
			{
				EnsureAccess(port, allowPrompt);
			}
			catch (Exception ex)
			{
				GD.PrintErr($"Firewall: erro inesperado: {ex.Message}");
			}
			finally
			{
				Interlocked.Exchange(ref _state, 2);
			}
		});
	}

	private static void EnsureAccess(int port, bool allowPrompt)
	{
		switch (OS.GetName())
		{
			case "Linux":
				EnsureLinux(port, allowPrompt);
				break;

			case "Windows":
				EnsureWindows(port, allowPrompt);
				break;

			default:
				GD.Print(
					$"Firewall: liberação automática indisponível em {OS.GetName()}. " +
					$"Permita conexões de entrada na porta {port}/tcp manualmente."
				);
				break;
		}
	}

	// ------------------------------------------------------------------
	// Linux
	// ------------------------------------------------------------------

	private static void EnsureLinux(int port, bool allowPrompt)
	{
		string cidr = NetworkAddress.GetPrimaryLanCidr();

		// No boot do totem o Wi-Fi pode ainda não ter recebido IP.
		// Espera um pouco (em background) antes de desistir.
		for (int attempt = 0; attempt < 10 && string.IsNullOrEmpty(cidr); attempt++)
		{
			Thread.Sleep(1500);
			cidr = NetworkAddress.GetPrimaryLanCidr();
		}

		if (string.IsNullOrEmpty(cidr))
		{
			GD.PrintErr(
				$"Firewall: não foi possível detectar a sub-rede local. " +
				$"Libere manualmente a porta {port}/tcp para a sua rede Wi-Fi."
			);
			return;
		}

		if (IsUfwEnabled())
		{
			if (UfwAllowsInboundByDefault())
			{
				GD.Print("Firewall: UFW está ativo, mas a política de entrada padrão já é ACCEPT.");
				return;
			}

			if (HasUfwRule(port, cidr))
			{
				GD.Print($"Firewall: UFW já permite a porta {port}/tcp para {cidr}.");
				return;
			}

			if (!allowPrompt)
			{
				LogUfwManual(port, cidr, "execução sem interface gráfica");
				return;
			}

			GD.Print($"Firewall: UFW está bloqueando a porta {port}/tcp; solicitando autorização...");

			ProcessResult result = RunProcess(
				"pkexec",
				new[]
				{
					"ufw", "allow", "from", cidr, "to", "any",
					"port", port.ToString(), "proto", "tcp",
					"comment", "GenkiDama-LAN",
				},
				ElevationTimeoutMs
			);

			if (result.ExitCode == 0)
				GD.Print($"Firewall: UFW liberou a porta {port}/tcp para {cidr}.");
			else
				LogUfwManual(port, cidr, Describe(result));
			return;
		}

		if (IsServiceActive("firewalld"))
		{
			EnsureFirewalld(port, cidr, allowPrompt);
			return;
		}

		GD.Print("Firewall: nenhum UFW/firewalld ativo detectado; nada a liberar.");
	}

	private static bool IsUfwEnabled()
	{
		try
		{
			const string configPath = "/etc/ufw/ufw.conf";

			if (!File.Exists(configPath))
				return false;

			foreach (string line in File.ReadLines(configPath))
			{
				if (line.Trim().Equals("ENABLED=yes", StringComparison.OrdinalIgnoreCase))
					return true;
			}
		}
		catch
		{
		}

		return false;
	}

	private static bool UfwAllowsInboundByDefault()
	{
		try
		{
			const string configPath = "/etc/default/ufw";

			if (!File.Exists(configPath))
				return false;

			foreach (string line in File.ReadLines(configPath))
			{
				if (line.Trim().Equals("DEFAULT_INPUT_POLICY=\"ACCEPT\"", StringComparison.OrdinalIgnoreCase))
					return true;
			}
		}
		catch
		{
		}

		return false;
	}

	private static bool HasUfwRule(int port, string cidr)
	{
		string[] ruleFiles =
		{
			"/etc/ufw/user.rules",
			"/etc/ufw/user6.rules",
		};

		foreach (string path in ruleFiles)
		{
			try
			{
				if (!File.Exists(path))
					continue;

				foreach (string line in File.ReadLines(path))
				{
					if (!line.Contains($"--dport {port}", StringComparison.Ordinal))
						continue;

					if (!line.Contains("-j ACCEPT", StringComparison.Ordinal))
						continue;

					// Regra para a sub-rede atual ou para qualquer origem.
					if (line.Contains($"-s {cidr}", StringComparison.Ordinal))
						return true;

					if (!line.Contains(" -s ", StringComparison.Ordinal) ||
						line.Contains("-s 0.0.0.0/0", StringComparison.Ordinal))
					{
						return true;
					}
				}
			}
			catch
			{
			}
		}

		return false;
	}

	private static void EnsureFirewalld(int port, string cidr, bool allowPrompt)
	{
		string richRule =
			$"rule family=ipv4 source address={cidr} port port={port} protocol=tcp accept";

		ProcessResult queryPort = RunProcess(
			"firewall-cmd",
			new[] { $"--query-port={port}/tcp" },
			ShortTimeoutMs
		);

		ProcessResult queryRich = RunProcess(
			"firewall-cmd",
			new[] { $"--query-rich-rule={richRule}" },
			ShortTimeoutMs
		);

		if (queryPort.ExitCode == 0 || queryRich.ExitCode == 0)
		{
			GD.Print($"Firewall: firewalld já permite a porta {port}/tcp para {cidr}.");
			return;
		}

		if (!allowPrompt)
		{
			LogFirewalldManual(port, cidr, "execução sem interface gráfica");
			return;
		}

		GD.Print($"Firewall: firewalld está bloqueando a porta {port}/tcp; solicitando autorização...");

		ProcessResult add = RunProcess(
			"pkexec",
			new[] { "firewall-cmd", "--permanent", $"--add-rich-rule={richRule}" },
			ElevationTimeoutMs
		);

		if (add.ExitCode != 0)
		{
			LogFirewalldManual(port, cidr, Describe(add));
			return;
		}

		ProcessResult reload = RunProcess(
			"pkexec",
			new[] { "firewall-cmd", "--reload" },
			ElevationTimeoutMs
		);

		if (reload.ExitCode == 0)
			GD.Print($"Firewall: firewalld liberou a porta {port}/tcp para {cidr}.");
		else
			LogFirewalldManual(port, cidr, Describe(reload));
	}

	private static void LogUfwManual(int port, string cidr, string reason)
	{
		GD.PrintErr(
			$"Firewall: não foi possível liberar automaticamente a porta {port}/tcp ({reason}). " +
			$"Execute manualmente: sudo ufw allow from {cidr} to any port {port} proto tcp"
		);
	}

	private static void LogFirewalldManual(int port, string cidr, string reason)
	{
		GD.PrintErr(
			$"Firewall: não foi possível liberar automaticamente a porta {port}/tcp ({reason}). " +
			$"Execute manualmente: sudo firewall-cmd --permanent --add-rich-rule=" +
			$"'rule family=ipv4 source address={cidr} port port={port} protocol=tcp accept' " +
			"&& sudo firewall-cmd --reload"
		);
	}

	// ------------------------------------------------------------------
	// Windows
	// ------------------------------------------------------------------

	private static void EnsureWindows(int port, bool allowPrompt)
	{
		string ruleName = $"Genki Dama ({port})";

		ProcessResult check = RunProcess(
			"netsh.exe",
			new[] { "advfirewall", "firewall", "show", "rule", $"name={ruleName}" },
			ShortTimeoutMs
		);

		if (check.ExitCode == 0)
		{
			GD.Print($"Firewall: regra do Windows já existe para a porta {port}/tcp.");
			return;
		}

		if (!allowPrompt)
		{
			GD.PrintErr(
				$"Firewall: regra ausente para a porta {port}/tcp. " +
				"Execute o jogo com interface gráfica para autorizar via UAC."
			);
			return;
		}

		const string profile = "private,domain";
		string script =
			"$a=@('advfirewall','firewall','add','rule'," +
			$"'name={ruleName}','dir=in','action=allow','protocol=TCP'," +
			$"'localport={port}','profile={profile}','remoteip=localsubnet'); " +
			"$p=Start-Process -FilePath 'netsh.exe' -Verb RunAs -Wait -PassThru " +
			"-WindowStyle Hidden -ArgumentList $a; exit $p.ExitCode";

		GD.Print($"Firewall: criando regra no Windows para a porta {port}/tcp; confirme no UAC...");

		ProcessResult result = RunProcess(
			"powershell.exe",
			new[] { "-NoProfile", "-NonInteractive", "-Command", script },
			ElevationTimeoutMs
		);

		if (result.ExitCode == 0)
			GD.Print($"Firewall: regra do Windows criada para a porta {port}/tcp (perfil privado/domínio).");
		else
			GD.PrintErr(
				$"Firewall: não foi possível criar a regra no Windows ({Describe(result)}). " +
				$"Libere a porta {port}/tcp para a rede local manualmente."
			);
	}

	// ------------------------------------------------------------------
	// Processos
	// ------------------------------------------------------------------

	private static bool IsServiceActive(string service)
	{
		ProcessResult result = RunProcess(
			"systemctl",
			new[] { "is-active", "--quiet", service },
			ShortTimeoutMs
		);

		return result.ExitCode == 0;
	}

	private static ProcessResult RunProcess(
		string fileName,
		IEnumerable<string> arguments,
		int timeoutMs
	)
	{
		try
		{
			var startInfo = new ProcessStartInfo
			{
				FileName = fileName,
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true,
			};

			foreach (string argument in arguments)
				startInfo.ArgumentList.Add(argument);

			using var process = new Process { StartInfo = startInfo };

			if (!process.Start())
				return new ProcessResult(-1, string.Empty, "o processo não iniciou");

			Task<string> stdout = process.StandardOutput.ReadToEndAsync();
			Task<string> stderr = process.StandardError.ReadToEndAsync();

			if (!process.WaitForExit(timeoutMs))
			{
				try { process.Kill(true); } catch { }

				return new ProcessResult(
					-1,
					SafeResult(stdout),
					"tempo esgotado aguardando autorização"
				);
			}

			return new ProcessResult(
				process.ExitCode,
				SafeResult(stdout),
				SafeResult(stderr)
			);
		}
		catch (Exception ex)
		{
			return new ProcessResult(-1, string.Empty, ex.Message);
		}
	}

	private static string SafeResult(Task<string> task)
	{
		try
		{
			return task.Wait(1000) ? task.Result.Trim() : string.Empty;
		}
		catch
		{
			return string.Empty;
		}
	}

	private static string Describe(ProcessResult result)
	{
		if (!string.IsNullOrWhiteSpace(result.Error))
			return result.Error;

		if (!string.IsNullOrWhiteSpace(result.Output))
			return result.Output;

		return $"código de saída {result.ExitCode}";
	}

	private readonly struct ProcessResult
	{
		public ProcessResult(int exitCode, string output, string error)
		{
			ExitCode = exitCode;
			Output = output;
			Error = error;
		}

		public int ExitCode { get; }
		public string Output { get; }
		public string Error { get; }
	}
}
