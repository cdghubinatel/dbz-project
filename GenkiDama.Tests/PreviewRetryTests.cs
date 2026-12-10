namespace GenkiDama.Tests;

[TestFixture]
public class PreviewRetryTests
{
    [Test]
    public void Success_clears_the_delay()
    {
        PreviewRetry retry = new();
        retry.ObserveFailure();
        retry.ObserveFailure();
        retry.ObserveSuccess();

        Assert.That(retry.Delay, Is.EqualTo(0.0f));
    }

    [Test]
    public void Missing_frame_keeps_polling_fast()
    {
        // 404 significa "serviço vivo, ainda sem frame": não pode virar
        // backoff crescente, senão o preview demora segundos para aparecer.
        PreviewRetry retry = new();

        for (int i = 0; i < 10; i++)
            retry.ObserveMissingFrame();

        Assert.That(retry.Delay, Is.EqualTo(PreviewRetry.MissingFrameDelay));
    }

    [Test]
    public void Connection_failures_back_off_up_to_the_cap()
    {
        PreviewRetry retry = new();

        retry.ObserveFailure();
        Assert.That(retry.Delay, Is.EqualTo(0.4f).Within(0.001f));

        for (int i = 0; i < 20; i++)
            retry.ObserveFailure();

        Assert.That(retry.Delay, Is.EqualTo(PreviewRetry.MaxDelay));
    }
}
