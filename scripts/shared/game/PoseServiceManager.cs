using Godot;
using System;
using System.Diagnostics;
using System.IO;

/// <summary>
/// Gerencia o ciclo de vida do serviço de pose (Python).
/// Inicia automaticamente quando o jogo entra no modo câmera e encerra ao sair.
/// </summary>
public partial class PoseServiceManager : Node
{
	[Export] public string PythonExecutable = ""; // Vazio = auto-detecta (.venv/bin/python ou python3)
	[Export] public string PoseServiceScript = "tools/run_pose_service.py";
	[Export] public string PoseServiceArgs = ""; // Argumentos extras: --detector pose --camera-index 0
	[Export] public bool AutoStart = true;
	[Export] public bool AutoStop = true;
	[Export] public float StartupDelaySeconds = 2.0f;

	private Process _poseProcess;
	private bool _started;
	private string _projectRoot;

	public override void _Ready()
	{
		_projectRoot = GetProjectRoot();
		GD.Print($"PoseServiceManager: raiz do projeto = {_projectRoot}");

		if (AutoStart)
		{
			CallDeferred(nameof(StartPoseServiceDelayed));
		}
	}

	private void StartPoseServiceDelayed()
	{
		// O nó pode ter sido desativado pelo diretor antes deste deferred
		// rodar (por exemplo, no modo de rede, que não usa câmera).
		if (!AutoStart)
			return;

		// Pequeno delay para garantir que o jogo está pronto
		GetTree().CreateTimer(StartupDelaySeconds).Timeout += StartPoseService;
	}

	private void StartPoseService()
	{
		if (_started)
		{
			GD.Print("PoseServiceManager: serviço já iniciado.");
			return;
		}

		string scriptPath = Path.Combine(_projectRoot, PoseServiceScript);
		if (!File.Exists(scriptPath))
		{
			GD.PrintErr($"PoseServiceManager: script não encontrado: {scriptPath}");
			return;
		}

		// Prefer the bundled launcher: it creates .venv and installs the Python
		// dependencies on first run, then starts the service.
		if (TryStartViaLauncher())
			return;

		// Resolve o executável Python: usa .venv/bin/python se existir, senão o configurado ou python3
		string pythonExe = ResolvePythonExecutable();
		
		// Verifica se o Python está disponível
		if (!IsCommandAvailable(pythonExe))
		{
			GD.PrintErr($"PoseServiceManager: '{pythonExe}' não encontrado. Instale o Python 3.8+ e as dependências (veja requirements.txt) ou configure PythonExecutable no Inspector.");
			return;
		}

		var startInfo = new ProcessStartInfo
		{
			FileName = pythonExe,
			Arguments = $"{scriptPath} {PoseServiceArgs}".Trim(),
			WorkingDirectory = _projectRoot,
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
		};

		StartManagedProcess(startInfo);
	}

	private bool TryStartViaLauncher()
	{
		string launcher = ResolveLauncherPath();
		if (string.IsNullOrEmpty(launcher))
			return false;

		var startInfo = new ProcessStartInfo
		{
			WorkingDirectory = _projectRoot,
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
		};

		if (OperatingSystem.IsWindows())
		{
			startInfo.FileName = "cmd.exe";
			startInfo.Arguments = $"/c \"\"{launcher}\" {PoseServiceArgs}\"";
		}
		else
		{
			EnsureExecutable(launcher);
			startInfo.FileName = launcher;
			startInfo.Arguments = PoseServiceArgs;
		}

		GD.Print($"PoseServiceManager: usando launcher {launcher}.");
		return StartManagedProcess(startInfo);
	}

	private string ResolveLauncherPath()
	{
		string name = OperatingSystem.IsWindows() ? "pose_service.bat" : "pose_service.sh";
		string path = Path.Combine(_projectRoot, name);
		return File.Exists(path) ? path : string.Empty;
	}

	private static void EnsureExecutable(string path)
	{
		if (OperatingSystem.IsWindows())
			return;

		try
		{
			UnixFileMode mode = File.GetUnixFileMode(path);
			File.SetUnixFileMode(
				path,
				mode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute
			);
		}
		catch
		{
			// Sem permissão para ajustar o modo; o processo pode falhar ao iniciar.
		}
	}

	private bool StartManagedProcess(ProcessStartInfo startInfo)
	{
		try
		{
			string nvidiaLibs = BuildNvidiaLibraryPath(_projectRoot);

			if (!string.IsNullOrEmpty(nvidiaLibs))
			{
				string current = startInfo.Environment.TryGetValue(
					"LD_LIBRARY_PATH",
					out string existing
				)
					? existing
					: "";

				startInfo.Environment["LD_LIBRARY_PATH"] = string.IsNullOrEmpty(current)
					? nvidiaLibs
					: $"{nvidiaLibs}:{current}";
			}

			_poseProcess = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
			_poseProcess.OutputDataReceived += OnOutputReceived;
			_poseProcess.ErrorDataReceived += OnErrorReceived;
			_poseProcess.Exited += OnProcessExited;

			bool started = _poseProcess.Start();
			if (started)
			{
				_poseProcess.BeginOutputReadLine();
				_poseProcess.BeginErrorReadLine();
				_started = true;
				GD.Print($"PoseServiceManager: serviço de pose iniciado (PID {_poseProcess.Id}).");
				return true;
			}

			GD.PrintErr("PoseServiceManager: falha ao iniciar o processo.");
			return false;
		}
		catch (Exception ex)
		{
			GD.PrintErr($"PoseServiceManager: erro ao iniciar serviço: {ex.Message}");
			return false;
		}
	}

	private static string BuildNvidiaLibraryPath(string projectRoot)
	{
		string libRoot = Path.Combine(projectRoot, ".venv", "lib");

		if (!Directory.Exists(libRoot))
			return "";

		var directories = new System.Collections.Generic.List<string>();

		foreach (string pythonDir in Directory.GetDirectories(libRoot, "python*"))
		{
			string nvidia = Path.Combine(pythonDir, "site-packages", "nvidia");

			if (!Directory.Exists(nvidia))
				continue;

			foreach (string package in Directory.GetDirectories(nvidia))
			{
				string lib = Path.Combine(package, "lib");

				if (Directory.Exists(lib))
					directories.Add(lib);
			}
		}

		return string.Join(":", directories);
	}

	private bool IsCommandAvailable(string command)
	{
		try
		{
			var check = Process.Start(new ProcessStartInfo
			{
				FileName = "which",
				Arguments = command,
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
			});
			check?.WaitForExit(1000);
			return check?.ExitCode == 0;
		}
		catch
		{
			// Se 'which' não estiver disponível, assume que o comando pode existir
			return true;
		}
	}

	private void OnOutputReceived(object sender, DataReceivedEventArgs e)
	{
		if (!string.IsNullOrEmpty(e.Data))
		{
			GD.Print($"[pose] {e.Data}");
		}
	}

	private void OnErrorReceived(object sender, DataReceivedEventArgs e)
	{
		if (!string.IsNullOrEmpty(e.Data))
		{
			GD.PrintErr($"[pose] {e.Data}");
		}
	}

	private void OnProcessExited(object sender, EventArgs e)
	{
		if (_started)
		{
			_started = false;
			int exitCode = _poseProcess?.ExitCode ?? -1;
			GD.Print($"PoseServiceManager: serviço encerrou com código {exitCode}.");
		}
	}

	public override void _ExitTree()
	{
		if (AutoStop)
		{
			StopPoseService();
		}
	}

	public void StopPoseService()
	{
		if (_poseProcess != null && !_poseProcess.HasExited)
		{
			try
			{
				_poseProcess.Kill();
				_poseProcess.WaitForExit(2000);
				GD.Print("PoseServiceManager: serviço de pose encerrado.");
			}
			catch (Exception ex)
			{
				GD.PrintErr($"PoseServiceManager: erro ao encerrar serviço: {ex.Message}");
			}
		}
		_started = false;
	}

	private string GetProjectRoot()
	{
		// Tenta encontrar a raiz do projeto a partir do executável ou do diretório atual
		string baseDir = AppDomain.CurrentDomain.BaseDirectory;
		string projectRoot = baseDir;

		// Sobe diretórios até encontrar o arquivo .godot ou o script do pose service
		while (!string.IsNullOrEmpty(projectRoot) && projectRoot != Path.GetPathRoot(projectRoot))
		{
			string godotFile = Path.Combine(projectRoot, "project.godot");
			string poseScript = Path.Combine(projectRoot, PoseServiceScript);

			if (File.Exists(godotFile) || File.Exists(poseScript))
			{
				return projectRoot;
			}

			projectRoot = Directory.GetParent(projectRoot)?.FullName;
		}

		// Fallback: usa o diretório de trabalho atual
		return System.Environment.CurrentDirectory;
	}

	private string ResolvePythonExecutable()
	{
		// Se configurado explicitamente, usa o valor
		if (!string.IsNullOrEmpty(PythonExecutable))
			return PythonExecutable;

		// Procura .venv/bin/python na raiz do projeto
		string venvPython = Path.Combine(_projectRoot, ".venv", "bin", "python");
		if (File.Exists(venvPython))
			return venvPython;

		// Windows: .venv\Scripts\python.exe
		string venvPythonWindows = Path.Combine(_projectRoot, ".venv", "Scripts", "python.exe");
		if (File.Exists(venvPythonWindows))
			return venvPythonWindows;

		// Procura venv/bin/python (alternativa)
		string venvPythonAlt = Path.Combine(_projectRoot, "venv", "bin", "python");
		if (File.Exists(venvPythonAlt))
			return venvPythonAlt;

		string venvPythonAltWindows = Path.Combine(_projectRoot, "venv", "Scripts", "python.exe");
		if (File.Exists(venvPythonAltWindows))
			return venvPythonAltWindows;

		// Fallback: python3 do sistema
		return "python3";
	}
}