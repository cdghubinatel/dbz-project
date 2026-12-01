using System;
using System.Linq;

/// <summary>Fonte de intenção de um duelista por round.</summary>
public interface IDuelistInput
{
	bool OutOfFrame { get; }
	float Charge { get; }
	void Update(DuelPoseFrame frame, double now);
	bool TryConsumeFire(out float charge, out bool fizzle);
}

/// <summary>Lê o slot do protocolo v2 e dispara quando `fire_seq` muda.</summary>
public sealed class PoseDuelistInput : IDuelistInput
{
	private readonly string _slot;
	private int _lastFireSeq = -1;
	private string _lastTrack = "";
	private bool _pending;
	private float _pendingCharge;
	private bool _pendingFizzle;

	public PoseDuelistInput(string slot)
	{
		_slot = slot;
	}

	public bool OutOfFrame { get; private set; } = true;
	public float Charge { get; private set; }

	public void Update(DuelPoseFrame frame, double now)
	{
		DuelPerson person = frame?.People?.FirstOrDefault(p => p.Slot == _slot);

		if (person == null)
		{
			OutOfFrame = true;
			Charge = 0.0f;
			return;
		}

		OutOfFrame = false;
		Charge = person.Charge;

		string track = $"{person.Id}";
		if (track != _lastTrack)
		{
			// Track novo (reentrada ou reinício do serviço): adota o contador
			// atual como base para não disparar um evento fantasma.
			_lastTrack = track;
			_lastFireSeq = person.FireSeq;
			return;
		}

		if (person.FireSeq == _lastFireSeq)
			return;

		_lastFireSeq = person.FireSeq;
		_pending = true;
		_pendingCharge = person.Charge;
		_pendingFizzle = person.Gesture == "fizzle";
	}

	public bool TryConsumeFire(out float charge, out bool fizzle)
	{
		charge = _pendingCharge;
		fizzle = _pendingFizzle;

		if (!_pending)
			return false;

		_pending = false;
		return true;
	}
}

/// <summary>IA simples: carrega e dispara ao atingir um limiar sorteado.</summary>
public sealed class CpuDuelistInput : IDuelistInput
{
	private readonly Random _random;
	private float _threshold;
	private double _lastNow = -1.0;
	private float _charge;

	public CpuDuelistInput(int seed)
	{
		_random = new Random(seed);
		RollThreshold();
	}

	public bool OutOfFrame => false;
	public float Charge => _charge;

	public void Update(DuelPoseFrame frame, double now)
	{
		if (_lastNow < 0.0)
		{
			_lastNow = now;
			return;
		}

		double delta = Math.Clamp(now - _lastNow, 0.0, 0.5);
		_lastNow = now;
		_charge = Math.Min(1.0f, _charge + (float)delta / 2.0f);
	}

	public bool TryConsumeFire(out float charge, out bool fizzle)
	{
		charge = _charge;
		fizzle = false;

		if (_charge < _threshold)
			return false;

		_charge = 0.0f;
		RollThreshold();
		return true;
	}

	public void ResetForRound()
	{
		_charge = 0.0f;
		_lastNow = -1.0;
		RollThreshold();
	}

	private void RollThreshold()
	{
		_threshold = 0.55f + (float)_random.NextDouble() * 0.40f;
	}
}
