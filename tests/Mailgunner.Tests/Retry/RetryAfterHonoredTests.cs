using System.Globalization;
using System.Net;
using Mailgunner.Tests.Fakes;
using Xunit;

namespace Mailgunner.Tests.Retry;

public class RetryAfterHonoredTests
{
    private static StubHttpMessageHandler TransientWithRetryAfter(string retryAfter) =>
        new(HttpStatusCode.OK, RetryTestHarness.SuccessBody)
        {
            ResponseSelector = index => index == 0 ? (HttpStatusCode.TooManyRequests, "{\"message\":\"slow\"}") : null,
            RetryAfterSelector = index => index == 0 ? retryAfter : null,
        };

    [Fact]
    public async Task Retry_after_delta_seconds_is_honored()
    {
        var stub = TransientWithRetryAfter("2");
        var time = new RecordingTimeProvider();
        var client = RetryTestHarness.BuildClient(stub, time);

        await client.SendAsync(RetryTestHarness.NewMessage());

        var wait = Assert.Single(time.Delays);
        Assert.True(wait >= TimeSpan.FromSeconds(2), $"wait {wait} should be >= 2s");
        Assert.True(wait <= TimeSpan.FromSeconds(30), $"wait {wait} should be <= cap");
    }

    [Fact]
    public async Task Retry_after_http_date_is_converted_to_a_relative_wait()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var httpDate = now.AddSeconds(10).ToString("R", CultureInfo.InvariantCulture);
        var stub = TransientWithRetryAfter(httpDate);
        var time = new RecordingTimeProvider(now);
        var client = RetryTestHarness.BuildClient(stub, time);

        await client.SendAsync(RetryTestHarness.NewMessage());

        var wait = Assert.Single(time.Delays);
        Assert.True(wait >= TimeSpan.FromSeconds(10), $"wait {wait} should be >= 10s");
        Assert.True(wait <= TimeSpan.FromSeconds(30), $"wait {wait} should be <= cap");
    }

    [Fact]
    public async Task A_past_http_date_falls_back_to_computed_backoff()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var pastDate = now.AddSeconds(-60).ToString("R", CultureInfo.InvariantCulture);
        var stub = TransientWithRetryAfter(pastDate);
        var time = new RecordingTimeProvider(now);
        var client = RetryTestHarness.BuildClient(
            stub, time, configure: o => o.Retry.UseJitter = false);

        await client.SendAsync(RetryTestHarness.NewMessage());

        // No usable server value ⇒ the computed exponential backoff (= BaseDelay for the first retry).
        var wait = Assert.Single(time.Delays);
        Assert.Equal(TimeSpan.FromMilliseconds(500), wait);
    }

    [Fact]
    public async Task An_absent_retry_after_uses_computed_backoff()
    {
        var stub = new StubHttpMessageHandler(HttpStatusCode.OK, RetryTestHarness.SuccessBody)
        {
            ResponseSelector = index => index == 0 ? (HttpStatusCode.ServiceUnavailable, "{\"message\":\"busy\"}") : null,
        };
        var time = new RecordingTimeProvider();
        var client = RetryTestHarness.BuildClient(
            stub, time, configure: o => o.Retry.UseJitter = false);

        await client.SendAsync(RetryTestHarness.NewMessage());

        var wait = Assert.Single(time.Delays);
        Assert.Equal(TimeSpan.FromMilliseconds(500), wait);
    }

    [Theory]
    [InlineData(429, 10_000)] // resets 10 s from now
    [InlineData(420, 10_000)]
    [InlineData(429, 3_600_000)] // an hour away: clamped to the cap
    public async Task Rate_limit_reset_is_honored_for_a_send_in_safe_mode(int status, long resetInMs)
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var stub = RejectedOnce(status, (now.ToUnixTimeMilliseconds() + resetInMs).ToString(CultureInfo.InvariantCulture));
        var time = new RecordingTimeProvider(now);
        var client = RetryTestHarness.BuildClient(stub, time, configure: o => o.Retry.SendRetryMode = SendRetryMode.Safe);

        await client.SendAsync(RetryTestHarness.NewMessage());

        Assert.Equal(TimeSpan.FromMilliseconds(Math.Min(resetInMs, 30_000)), Assert.Single(time.Delays));
        Assert.Equal(2, stub.Requests.Count);
    }

    [Theory]
    [InlineData(429, "soon")]
    [InlineData(429, "-5")]
    [InlineData(429, "1")] // in the past
    [InlineData(429, "9223372036854775807")] // beyond any representable date
    [InlineData(503, "1767225610000")] // valid, but the failure is not a rate limit
    public async Task An_unusable_rate_limit_reset_falls_back_to_computed_backoff(int status, string reset)
    {
        var time = new RecordingTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var client = RetryTestHarness.BuildClient(
            RejectedOnce(status, reset), time, configure: o => o.Retry.UseJitter = false);

        await client.SendAsync(RetryTestHarness.NewMessage());

        Assert.Equal(TimeSpan.FromMilliseconds(500), Assert.Single(time.Delays));
    }

    [Fact]
    public async Task Retry_after_takes_precedence_over_the_rate_limit_reset()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var stub = RejectedOnce(429, now.AddSeconds(20).ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));
        stub.RetryAfterSelector = _ => "2";
        var time = new RecordingTimeProvider(now);

        await RetryTestHarness.BuildClient(stub, time).SendAsync(RetryTestHarness.NewMessage());

        Assert.Equal(TimeSpan.FromSeconds(2), Assert.Single(time.Delays));
    }

    private static StubHttpMessageHandler RejectedOnce(int status, string rateLimitReset) =>
        new(HttpStatusCode.OK, RetryTestHarness.SuccessBody)
        {
            ResponseSelector = index => index == 0 ? ((HttpStatusCode)status, "{\"message\":\"slow\"}") : null,
            RateLimitResetSelector = _ => rateLimitReset,
        };
}
