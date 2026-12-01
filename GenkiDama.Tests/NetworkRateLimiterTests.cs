using System;
using NUnit.Framework;

namespace GenkiDama.Tests;

[TestFixture]
public class NetworkRateLimiterTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void TryAcquire_PermiteAteOLimiteDaJanela()
    {
        var limiter = new NetworkRateLimiter(maxPerWindow: 3);

        Assert.That(limiter.TryAcquire("1.2.3.4", T0), Is.True);
        Assert.That(limiter.TryAcquire("1.2.3.4", T0.AddMilliseconds(100)), Is.True);
        Assert.That(limiter.TryAcquire("1.2.3.4", T0.AddMilliseconds(200)), Is.True);
        Assert.That(limiter.TryAcquire("1.2.3.4", T0.AddMilliseconds(300)), Is.False);
    }

    [Test]
    public void TryAcquire_ResetaNaJanelaSeguinte()
    {
        var limiter = new NetworkRateLimiter(maxPerWindow: 1);

        Assert.That(limiter.TryAcquire("ip", T0), Is.True);
        Assert.That(limiter.TryAcquire("ip", T0.AddMilliseconds(500)), Is.False);
        Assert.That(limiter.TryAcquire("ip", T0.AddSeconds(1)), Is.True);
    }

    [Test]
    public void TryAcquire_ContaCadaChaveSeparadamente()
    {
        var limiter = new NetworkRateLimiter(maxPerWindow: 1);

        Assert.That(limiter.TryAcquire("a", T0), Is.True);
        Assert.That(limiter.TryAcquire("b", T0), Is.True);
        Assert.That(limiter.TryAcquire("a", T0), Is.False);
    }

    [Test]
    public void TryAcquire_LimiteMinimoEhUm()
    {
        var limiter = new NetworkRateLimiter(maxPerWindow: 0);

        Assert.That(limiter.TryAcquire("ip", T0), Is.True);
        Assert.That(limiter.TryAcquire("ip", T0), Is.False);
    }
}
