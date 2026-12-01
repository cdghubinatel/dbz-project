using Godot;

/// <summary>
/// Fonte de pessoas com as mãos levantadas. O jogo não sabe se a contagem
/// vem do teclado, de um replay ou de um serviço de câmera; ele só observa
/// esta interface.
/// </summary>
public abstract partial class RaisedPersonSource : Node
{
	/// <summary>Emitido sempre que a contagem de pessoas com as mãos levantadas muda.</summary>
	[Signal]
	public delegate void CountChangedEventHandler(int raisedCount);

	/// <summary>Emitido quando a fonte fica indisponível ou volta a responder.</summary>
	[Signal]
	public delegate void StatusChangedEventHandler(int status);

	/// <summary>Emitido quando o operador pede para zerar a contagem e a energia.</summary>
	[Signal]
	public delegate void ResetRequestedEventHandler();

	public abstract int RaisedCount { get; }

	/// <summary>
	/// Total de pessoas elegíveis na cena/área. Hoje o mock não distingue
	/// detecção de participação; a câmera poderá sobrescrever isto.
	/// </summary>
	public virtual int DetectedCount => RaisedCount;

	public virtual RaisedPersonSourceStatus Status => RaisedPersonSourceStatus.Ok;

	public virtual bool IsUsable => Status == RaisedPersonSourceStatus.Ok;

	public virtual void Reset()
	{
	}
}

public enum RaisedPersonSourceStatus
{
	Ok,
	WarmingUp,
	Stale,
	Offline,
}
