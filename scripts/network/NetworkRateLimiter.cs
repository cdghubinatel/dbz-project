using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Rate limit por IP em janelas fixas de um segundo.
/// Sem Godot, para poder ser testado com um relógio injetado.
/// </summary>
public sealed class NetworkRateLimiter
{
	private sealed class Bucket
	{
		public DateTime WindowStart;
		public int Count;
	}

	private readonly object _sync = new();
	private readonly Dictionary<string, Bucket> _buckets = new();
	private readonly int _maxPerWindow;
	private readonly double _windowSeconds;
	private readonly int _maxBuckets;
	private readonly double _retentionSeconds;

	public NetworkRateLimiter(
		int maxPerWindow,
		double windowSeconds = 1.0,
		int maxBuckets = 512,
		double retentionSeconds = 5.0
	)
	{
		_maxPerWindow = Math.Max(1, maxPerWindow);
		_windowSeconds = windowSeconds > 0.0 ? windowSeconds : 1.0;
		_maxBuckets = Math.Max(1, maxBuckets);
		_retentionSeconds = Math.Max(_windowSeconds, retentionSeconds);
	}

	/// <summary>
	/// Registra uma requisição do <paramref name="key"/> e informa se ela
	/// está dentro do limite da janela atual.
	/// </summary>
	public bool TryAcquire(string key, DateTime nowUtc)
	{
		lock (_sync)
		{
			if (!_buckets.TryGetValue(key, out Bucket bucket) ||
				(nowUtc - bucket.WindowStart).TotalSeconds >= _windowSeconds)
			{
				bucket = new Bucket { WindowStart = nowUtc, Count = 0 };
				_buckets[key] = bucket;
			}

			bucket.Count++;
			Prune(nowUtc);

			return bucket.Count <= _maxPerWindow;
		}
	}

	private void Prune(DateTime nowUtc)
	{
		if (_buckets.Count <= _maxBuckets)
			return;

		DateTime cutoff = nowUtc.AddSeconds(-_retentionSeconds);
		foreach (string key in _buckets
			.Where(kvp => kvp.Value.WindowStart < cutoff)
			.Select(kvp => kvp.Key)
			.ToList())
		{
			_buckets.Remove(key);
		}
	}
}
