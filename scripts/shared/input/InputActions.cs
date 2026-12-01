using Godot;

/// <summary>
/// Ações de input compartilhadas pelo jogo. Se o projeto definir as mesmas
/// ações no InputMap, elas têm prioridade; caso contrário, estes padrões são
/// criados em runtime.
/// </summary>
public static class InputActions
{
	public const string EnergyAdd = "energy_add";
	public const string EnergyRemove = "energy_remove";
	public const string EnergyReset = "energy_reset";
	public const string OperatorMenu = "operator_menu";
	public const string OperatorRestart = "operator_restart";

	private static bool _initialized;

	public static void Ensure()
	{
		if (_initialized)
			return;

		_initialized = true;

		EnsureAction(EnergyAdd, Key.Plus, Key.Equal, Key.KpAdd);
		EnsureAction(EnergyRemove, Key.Minus, Key.KpSubtract);
		EnsureAction(EnergyReset, Key.R);
		EnsureAction(OperatorMenu, Key.Escape);
		EnsureAction(OperatorRestart, Key.F5);
	}

	private static void EnsureAction(string action, params Key[] keys)
	{
		if (!InputMap.HasAction(action))
			InputMap.AddAction(action);

		if (InputMap.ActionGetEvents(action).Count > 0)
			return;

		foreach (Key key in keys)
		{
			var inputEvent = new InputEventKey
			{
				Keycode = key,
			};

			InputMap.ActionAddEvent(action, inputEvent);
		}
	}
}
