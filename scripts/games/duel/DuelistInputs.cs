using Godot;
using System;
using System.Linq;

/// <summary>Fonte de intenção de um duelista por round.</summary>
public interface IDuelistInput
{
	bool OutOfFrame { get; }
	float Charge { get; }
	void Update(DuelPoseFrame frame, double now);
	bool TryConsumeFire(out float charge, out bool fizzle);
	void ResetPending();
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
	private string _lastGesture = "";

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
		bool newTrack =
			track != _lastTrack || person.FireSeq < _lastFireSeq;

		if (newTrack)
		{
			// Track novo ou contador reiniciado: adota o estado atual como base
			// para não disparar um evento fantasma.
			_lastTrack = track;
			_lastFireSeq = person.FireSeq;
			_lastGesture = person.Gesture;
			return;
		}

		if (person.Gesture == "fizzle" && _lastGesture != "fizzle")
		{
			_pending = true;
			_pendingCharge = ShotCharge(person);
			_pendingFizzle = true;
		}

		_lastGesture = person.Gesture;

		if (person.FireSeq == _lastFireSeq)
			return;


		_lastFireSeq = person.FireSeq;
		_pending = true;
		_pendingCharge = ShotCharge(person);
		_pendingFizzle = false;
	}

	/// <summary>
	/// Usa a carga gravada no disparo quando o serviço a publica; sem ela
	/// (pacote antigo) cai na carga corrente do frame.
	/// </summary>
	private static float ShotCharge(DuelPerson person) =>
		person.FireCharge >= 0.0f ? person.FireCharge : person.Charge;

	public bool TryConsumeFire(out float charge, out bool fizzle)
	{
		charge = _pendingCharge;
		fizzle = _pendingFizzle;

		if (!_pending)
			return false;

		_pending = false;
		return true;
	}

	public void ResetPending()
	{
		_pending = false;
	}
}

/// <summary>IA simples: carrega e dispara ao atingir um limiar sorteado.</summary>
public sealed class CpuDuelistInput : IDuelistInput
{
	// O jogador leva 2 s para encher a carga e ainda precisa fazer o gesto.
	// A 0,3/s a CPU dispara a cada ~2 s, dando tempo para o ciclo humano.
	private const float ChargePerSecond = 0.3f;

	private readonly Random _random;
	private float _threshold;
	private double _lastNow = -1.0;
	private double _scheduledFireAt = double.PositiveInfinity;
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

		if (now >= _scheduledFireAt)
		{
			_charge = Math.Min(1.0f, _charge + (float)delta * 3.0f);
			return;
		}

		_charge = Math.Min(1.0f, _charge + (float)delta * ChargePerSecond);
	}

	public bool TryConsumeFire(out float charge, out bool fizzle)
	{
		charge = _charge;
		fizzle = false;

		bool scheduled = _lastNow >= _scheduledFireAt;
		if (!scheduled && _charge < _threshold)
			return false;

		_charge = 0.0f;
		_scheduledFireAt = double.PositiveInfinity;
		RollThreshold();
		return true;
	}

	public void NotifyOpponentFire(double now)
	{
		double delay = 0.15 + _random.NextDouble() * 0.20;
		_scheduledFireAt = now + delay;
	}

	public void ResetForRound()
	{
		_charge = 0.0f;
		_lastNow = -1.0;
		_scheduledFireAt = double.PositiveInfinity;
		RollThreshold();
	}

	public void ResetPending()
	{
		_scheduledFireAt = double.PositiveInfinity;
	}

	private void RollThreshold()
	{
		_threshold = 0.55f + (float)_random.NextDouble() * 0.40f;
	}
}

/// <summary>
/// Entrada de teclado apenas para desenvolvimento (flag DUEL_KEYS=1):
/// C carrega, F dispara. Não substitui a câmera na operação.
/// </summary>
public sealed class KeyboardDuelistInput : IDuelistInput
{
	private double _lastNow = -1.0;
	private bool _fireWasDown;
	private float _charge;

	public bool OutOfFrame => false;
	public float Charge => _charge;

	public void Update(DuelPoseFrame frame, double now)
	{
		if (_lastNow < 0.0)
			_lastNow = now;

		double delta = System.Math.Clamp(now - _lastNow, 0.0, 0.5);
		_lastNow = now;

		if (Input.IsKeyPressed(Key.C))
			_charge = System.Math.Min(1.0f, _charge + (float)delta / 2.0f);
		else
			_charge = System.Math.Max(0.0f, _charge - (float)delta * 0.15f);
	}

	public bool TryConsumeFire(out float charge, out bool fizzle)
	{
		charge = _charge;
		fizzle = _charge < DuelRules.MinCharge;

		bool down = Input.IsKeyPressed(Key.F);
		bool pressed = down && !_fireWasDown;
		_fireWasDown = down;

		if (!pressed)
			return false;

		_charge = 0.0f;
		return true;
	}

	public void ResetPending()
	{
		_fireWasDown = false;
	}
}
