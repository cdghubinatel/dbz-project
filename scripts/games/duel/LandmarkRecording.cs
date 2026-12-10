using System;
using System.IO;

/// <summary>
/// Caminho e argumento da gravação de landmarks do treino. Fica puro para
/// testar sem cena, serviço ou sistema de arquivos do Godot.
/// </summary>
public static class LandmarkRecording
{
	public static string BuildPath(string userDirectory, DateTime now)
	{
		string path = Path.Combine(
			userDirectory,
			"pose",
			$"landmarks-{now:yyyyMMdd-HHmmss}.jsonl"
		);

		return path.Replace('\\', '/');
	}

	public static string BuildArgument(string path) => $"--record-landmarks \"{path}\"";
}
