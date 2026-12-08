using System;
using System.Collections.Generic;
using System.Linq;

public enum DuelPhase
{
	Intro,
	Countdown,
	Fight,
	RoundResult,
	MatchResult,
}

public enum DuelRoundReason
{
	None,
	Knockout,
	Timeout,
	SuddenDeath,
}

public readonly record struct FireEvent(
	string DuelistId,
	float Charge,
	double AtSeconds,
	bool Fizzle
);

public readonly record struct ClashEvent(
	string DuelistA,
	string DuelistB,
	float ChargeA,
	float ChargeB,
	string WinnerId,
	int Damage,
	double StartedAt
);

/// <summary>
/// Fluxo de round do duelo: contagem, luta, resolução de disparos e confronto,
/// fim por K.O. ou tempo, melhor de 3 e morte súbita. Puro e testável.
/// </summary>
public sealed class DuelFlow
{
	public const double CountdownSeconds = 3.0;
	public const double ClashSeconds = 0.9;
	public const int MaxRounds = 3;

	private readonly string _idA;
	private readonly string _idB;
	private readonly Dictionary<string, FireEvent> _pending = new();
	private readonly Dictionary<string, double> _lastFireAt = new();
	private double _lastFizzleAt = double.NegativeInfinity;
	private ClashEvent? _pendingClash;
	private bool _clashAvailable;

	public DuelFlow(string idA, string idB)
	{
		_idA = idA;
		_idB = idB;
	}

	public DuelPhase Phase { get; private set; } = DuelPhase.Intro;
	public int RoundIndex { get; private set; } = 1;
	public int WinsA { get; private set; }
	public int WinsB { get; private set; }
	public int HpA { get; private set; } = DuelRules.MaxHp;
	public int HpB { get; private set; } = DuelRules.MaxHp;
	public bool IsSuddenDeath { get; private set; }
	public DuelRoundOutcome LastRound { get; private set; } = DuelRoundOutcome.None;
	public DuelRoundReason LastRoundReason { get; private set; } = DuelRoundReason.None;
	public bool ClashPending => _pendingClash.HasValue;

	private double _countdownEndsAt;
	private double _fightStartedAt;

	public void StartRound(double now)
	{
		Phase = DuelPhase.Countdown;
		_countdownEndsAt = now + CountdownSeconds;
		HpA = DuelRules.MaxHp;
		HpB = DuelRules.MaxHp;
		_pending.Clear();
		_lastFireAt.Clear();
		_lastFizzleAt = double.NegativeInfinity;
		_pendingClash = null;
		_clashAvailable = false;
		LastRound = DuelRoundOutcome.None;
		LastRoundReason = DuelRoundReason.None;
	}

	public void StartSuddenDeath(double now)
	{
		IsSuddenDeath = true;
		RoundIndex = MaxRounds + 1;
		StartRound(now);
	}

	public void Tick(double now)
	{
		if (Phase == DuelPhase.Countdown && now >= _countdownEndsAt)
		{
			Phase = DuelPhase.Fight;
			_fightStartedAt = now;
			return;
		}

		if (Phase != DuelPhase.Fight)
			return;

		if (_pendingClash is ClashEvent clash && now - clash.StartedAt >= ClashSeconds)
		{
			_pendingClash = null;
			_clashAvailable = false;

			if (clash.Damage > 0)
				ApplyDamage(OpponentOf(clash.WinnerId), clash.Damage);

			if (Phase != DuelPhase.Fight)
				return;
		}

		ResolvePending(now);

		if (Phase != DuelPhase.Fight)
			return;

		// O confronto tem precedência sobre o tempo de round.
		if (_pendingClash.HasValue)
			return;

		// Morte súbita só termina por dano; o tempo não decide.
		if (!IsSuddenDeath && now - _fightStartedAt >= DuelRules.RoundSeconds)
			EndRound(DuelRules.RoundOutcome(HpA, HpB), DuelRoundReason.Timeout);
	}

	public void RegisterFire(FireEvent fire)
	{
		if (Phase != DuelPhase.Fight || ClashPending)
			return;

		if (fire.Fizzle)
		{
			_lastFizzleAt = fire.AtSeconds;
			return;
		}

		if (fire.AtSeconds - _lastFizzleAt < DuelRules.FizzleCooldownSeconds)
			return;

		if (_lastFireAt.TryGetValue(fire.DuelistId, out double last))
		{
			if (fire.AtSeconds - last < DuelRules.FireCooldownSeconds)
				return;
		}

		_lastFireAt[fire.DuelistId] = fire.AtSeconds;
		_pending[fire.DuelistId] = fire;
	}

	public void ApplyDamage(string duelistId, int amount)
	{
		if (Phase != DuelPhase.Fight || amount <= 0)
			return;

		if (duelistId == _idA)
			HpA = Math.Max(0, HpA - amount);
		else if (duelistId == _idB)
			HpB = Math.Max(0, HpB - amount);

		if (IsSuddenDeath)
		{
			EndRound(
				duelistId == _idA ? DuelRoundOutcome.B : DuelRoundOutcome.A,
				DuelRoundReason.SuddenDeath
			);
			return;
		}

		if (HpA <= 0 || HpB <= 0)
			EndRound(DuelRules.RoundOutcome(HpA, HpB), DuelRoundReason.Knockout);
	}

	public void Advance(double now)
	{
		if (Phase != DuelPhase.RoundResult)
			return;

		if (DuelRules.MatchIsOver(WinsA, WinsB))
		{
			Phase = DuelPhase.MatchResult;
			return;
		}

		if (DuelRules.NeedsSuddenDeath(WinsA, WinsB))
		{
			StartSuddenDeath(now);
			return;
		}

		RoundIndex++;
		StartRound(now);
	}

	private void ResolvePending(double now)
	{
		if (_pending.Count == 0)
			return;

		bool anyOldEnough = _pending.Values.Any(
			fire => now - fire.AtSeconds >= DuelRules.ClashWindowSeconds
		);

		if (!anyOldEnough)
			return;

		var fires = _pending.Values.ToList();
		_pending.Clear();

		if (fires.Count == 2)
		{
			FireEvent a = fires[0];
			FireEvent b = fires[1];

			if (Math.Abs(a.AtSeconds - b.AtSeconds) <= DuelRules.ClashWindowSeconds)
			{
				string winner = "";
				int damage = 0;

				if (a.Charge > b.Charge)
				{
					winner = a.DuelistId;
					damage = DuelRules.ClashDamage(a.Charge, b.Charge);
				}
				else if (b.Charge > a.Charge)
				{
					winner = b.DuelistId;
					damage = DuelRules.ClashDamage(a.Charge, b.Charge);
				}

				_pendingClash = new ClashEvent(
					a.DuelistId,
					b.DuelistId,
					a.Charge,
					b.Charge,
					winner,
					damage,
					now
				);
				_clashAvailable = true;
				return;
			}
		}

		foreach (FireEvent fire in fires)
			ApplyDamage(OpponentOf(fire.DuelistId), DuelRules.Damage(fire.Charge));
	}

	public bool TryTakeClash(out ClashEvent clash)
	{
		if (_clashAvailable && _pendingClash.HasValue)
		{
			clash = _pendingClash.Value;
			_clashAvailable = false;
			return true;
		}

		clash = default;
		return false;
	}

	private void EndRound(DuelRoundOutcome outcome, DuelRoundReason reason)
	{
		LastRound = outcome;
		LastRoundReason = reason;
		Phase = DuelPhase.RoundResult;

		if (outcome == DuelRoundOutcome.A || outcome == DuelRoundOutcome.Draw)
			WinsA++;
		if (outcome == DuelRoundOutcome.B || outcome == DuelRoundOutcome.Draw)
			WinsB++;

		if (DuelRules.MatchIsOver(WinsA, WinsB))
			Phase = DuelPhase.MatchResult;
	}

	public string OpponentOf(string duelistId) => duelistId == _idA ? _idB : _idA;
}
