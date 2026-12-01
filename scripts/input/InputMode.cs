/// <summary>
/// Origem da contagem de pessoas durante a batalha.
/// </summary>
public enum InputMode
{
	Camera,
	Keyboard,
	CameraKeyboard,
	Network,
}

public static class InputModeInfo
{
	public static string ToId(InputMode mode)
	{
		return mode switch
		{
			InputMode.Keyboard => "keyboard",
			InputMode.CameraKeyboard => "camera_keyboard",
			InputMode.Network => "network",
			_ => "camera",
		};
	}

	public static InputMode FromId(string id)
	{
		return id?.ToLowerInvariant() switch
		{
			"keyboard" => InputMode.Keyboard,
			"camera_keyboard" => InputMode.CameraKeyboard,
			"network" => InputMode.Network,
			"hybrid" => InputMode.CameraKeyboard,
			_ => InputMode.Camera,
		};
	}

	public static string Label(InputMode mode)
	{
		return mode switch
		{
			InputMode.Keyboard => "TECLADO",
			InputMode.CameraKeyboard => "CÂMERA + TECLADO",
			InputMode.Network => "REDE LOCAL",
			_ => "CÂMERA",
		};
	}
}
