using Godot;

/// <summary>
/// Fonte de desenvolvimento cooperativo: simula a contagem com o teclado
/// para múltiplos jogadores locais.
///
/// Jogador 1: + / -  (adiciona/remove aliado)
/// Jogador 2: U / J  (adiciona/remove aliado)
/// Jogador 3: I / K  (adiciona/remove aliado)
/// R: reseta todos
///
/// A versão final trocará esta implementação por uma fonte de câmera sem
// alterar o restante do jogo.
/// </summary>
public partial class EnergyMockInput : RaisedPersonSource
{
	[Export]
	public int MaxPeople = 60;

	// Contagem individual por jogador virtual
	private int _player1Raised;
	private int _player2Raised;
	private int _player3Raised;

	public override int RaisedCount => _player1Raised + _player2Raised + _player3Raised;

	public override int DetectedCount => RaisedCount;

	public override void _Ready()
	{
		InputActions.Ensure();
		GD.Print(
			"EnergyMockInput (Co-op): " +
			"P1: +/-  |  P2: U/J  |  P3: I/K  |  R: resetar todos. " +
			"A energia só é contabilizada durante o carregamento."
		);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey key && key.Echo)
			return;

		// Jogador 1
		if (@event.IsActionPressed(InputActions.EnergyAdd))
		{
			SetPlayerRaised(1, _player1Raised + 1);
			return;
		}

		if (@event.IsActionPressed(InputActions.EnergyRemove))
		{
			SetPlayerRaised(1, _player1Raised - 1);
			return;
		}

		// Jogador 2: U / J
		if (@event is InputEventKey key2 && key2.Pressed && !key2.Echo)
		{
			if (key2.Keycode == Key.U)
			{
				SetPlayerRaised(2, _player2Raised + 1);
				return;
			}

			if (key2.Keycode == Key.J)
			{
				SetPlayerRaised(2, _player2Raised - 1);
				return;
			}
		}

		// Jogador 3: I / K
		if (@event is InputEventKey key3 && key3.Pressed && !key3.Echo)
		{
			if (key3.Keycode == Key.I)
			{
				SetPlayerRaised(3, _player3Raised + 1);
				return;
			}

			if (key3.Keycode == Key.K)
			{
				SetPlayerRaised(3, _player3Raised - 1);
				return;
			}
		}

		if (@event.IsActionPressed(InputActions.EnergyReset))
			Reset();
	}

	public override void Reset()
	{
		SetPlayerRaised(1, 0);
		SetPlayerRaised(2, 0);
		SetPlayerRaised(3, 0);
		EmitSignal(SignalName.ResetRequested);
	}

	private void SetPlayerRaised(int player, int count)
	{
		int clamped = Mathf.Clamp(count, 0, MaxPeople);

		switch (player)
		{
			case 1:
				if (clamped == _player1Raised) return;
				_player1Raised = clamped;
				break;
			case 2:
				if (clamped == _player2Raised) return;
				_player2Raised = clamped;
				break;
			case 3:
				if (clamped == _player3Raised) return;
				_player3Raised = clamped;
				break;
			default:
				return;
		}

		EmitSignal(SignalName.CountChanged, RaisedCount);
		GD.Print(
			$"EnergyMockInput (Co-op): P1={_player1Raised} P2={_player2Raised} P3={_player3Raised} " +
			$"Total={RaisedCount} mãos levantadas"
		);
	}
}
