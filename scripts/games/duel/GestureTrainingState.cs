/// <summary>
/// Progresso do treino de gestos: viu a pose de carga e viu um disparo válido.
/// Puro para poder ser testado sem cena, câmera ou serviço.
/// </summary>
public sealed class GestureTrainingState
{
	private int _lastFireSeq = -1;
	private string _lastTrack = "";

	public bool InFrame { get; private set; }
	public bool ChargeSeen { get; private set; }
	public bool FireSeen { get; private set; }
	public float Charge { get; private set; }
	public bool Ready => ChargeSeen && FireSeen;

	public void Observe(DuelPerson person, double now)
	{
		if (person == null)
		{
			InFrame = false;
			Charge = 0.0f;
			return;
		}

		InFrame = true;
		Charge = person.Charge;
		ChargeSeen |=
			person.HandsTogether || person.Gesture == "charging" || person.Charge > 0.0f;

		string track = person.Id.ToString();

		if (track != _lastTrack || person.FireSeq < _lastFireSeq)
		{
			// Track novo ou contador reiniciado: adota o estado atual como base.
			_lastTrack = track;
			_lastFireSeq = person.FireSeq;
			return;
		}

		if (person.FireSeq > _lastFireSeq)
		{
			_lastFireSeq = person.FireSeq;
			FireSeen = true;
		}
	}

	public void Reset()
	{
		_lastFireSeq = -1;
		_lastTrack = "";
		InFrame = false;
		ChargeSeen = false;
		FireSeen = false;
		Charge = 0.0f;
	}
}
