using Godot;

/// <summary>
/// Ajustes opcionais de totem. Ativados com o argumento <c>--kiosk</c>.
/// </summary>
public static class KioskMode
{
	private static bool _applied;

	public static void ApplyIfRequested()
	{
		if (_applied)
			return;

		_applied = true;

		if (!HasArgument("--kiosk"))
			return;

		DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
		Input.MouseMode = Input.MouseModeEnum.Hidden;
		GD.Print("KioskMode: fullscreen e cursor oculto ativados.");
	}

	private static bool HasArgument(string argument)
	{
		foreach (string value in OS.GetCmdlineArgs())
		{
			if (value == argument)
				return true;
		}

		return false;
	}
}
