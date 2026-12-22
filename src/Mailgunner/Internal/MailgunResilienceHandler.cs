using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;

namespace Mailgunner.Internal;

/// <summary>
/// A <see cref="DelegatingHandler"/> that wraps every outbound request in a Polly v8 resilience
/// pipeline: retryable statuses (<c>429</c>/<c>420</c>/<c>408</c>/<c>5xx</c>) and transient transport failures
/// are retried with a capped exponential backoff plus bounded additive jitter, a server
/// <c>Retry-After</c> or <c>X-RateLimit-Reset</c> header takes precedence for that attempt, and the caller's
/// <see cref="CancellationToken"/> abandons a pending wait promptly. When the finite retry budget is
/// spent and the outcome is still failing, a single Warning exhaustion record is logged (status or
/// exception type and attempt count only — never the sending key or request body).
/// </summary>
internal sealed class MailgunResilienceHandler : DelegatingHandler
{
    /// <summary>
    /// The fraction of the current computed backoff added as jitter. Kept strictly below one so the
    /// smallest possible wait for the next retry (<c>base * 2</c>) always exceeds the largest possible
    /// wait for the current retry (<c>base * (1 + JitterFraction)</c>), guaranteeing a strictly
    /// increasing wait schedule regardless of the random draw.
    /// </summary>
    private const double JitterFraction = 0.5;

    private static readonly ResiliencePropertyKey<AttemptCounter> AttemptCounterKey =
        new("Mailgunner.RetryAttemptCounter");

    private static readonly ResiliencePropertyKey<bool> IsSendKey = new("Mailgunner.IsSend");

    private static readonly ResiliencePropertyKey<RetryPolicyOptions> RetryKey = new("Mailgunner.Retry");

    private static readonly Action<ILogger, int, string, Exception?> LogRetriesExhausted =
        LoggerMessage.Define<int, string>(
            LogLevel.Warning,
            new EventId(1, "RetriesExhausted"),
            "Mailgun request retries exhausted after {AttemptCount} attempt(s); final outcome {FinalOutcome}.");

    private readonly ResiliencePipeline<HttpResponseMessage> _pipeline;
    private readonly TimeProvider _timeProvider;
    private readonly Func<RetryPolicyOptions> _currentRetry;
    private readonly ILogger<MailgunResilienceHandler> _logger;
    private readonly IRetryRandom _random;

    /// <summary>
    /// Initializes a new instance of the <see cref="MailgunResilienceHandler"/> class. Used by the
    /// dependency-injection container for the unnamed client (only this public constructor is visible
    /// to the activator, so there is no constructor-selection ambiguity).
    /// </summary>
    /// <param name="timeProvider">The time provider used for all waits and HTTP-date math.</param>
    /// <param name="options">The configured Mailgunner options supplying the retry tuning.</param>
    /// <param name="logger">The logger used to emit the exhaustion record.</param>
    /// <param name="random">The (seedable) jitter source.</param>
    public MailgunResilienceHandler(
        TimeProvider timeProvider,
        IOptions<MailgunnerOptions> options,
        ILogger<MailgunResilienceHandler> logger,
        IRetryRandom random)
        : this(timeProvider, RetryOf(options), logger, random)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MailgunResilienceHandler"/> class for a named client.
    /// The tuning is read once per request, not once per handler: the HTTP client factory keeps a
    /// handler for minutes, and a send must not follow a policy the configuration no longer holds.
    /// </summary>
    /// <param name="timeProvider">The time provider used for all waits and HTTP-date math.</param>
    /// <param name="currentRetry">Returns the retry tuning in force now.</param>
    /// <param name="logger">The logger used to emit the exhaustion record.</param>
    /// <param name="random">The (seedable) jitter source.</param>
    internal MailgunResilienceHandler(
        TimeProvider timeProvider,
        Func<RetryPolicyOptions> currentRetry,
        ILogger<MailgunResilienceHandler> logger,
        IRetryRandom random)
    {
        Guard.NotNull(timeProvider, nameof(timeProvider));
        Guard.NotNull(currentRetry, nameof(currentRetry));
        Guard.NotNull(logger, nameof(logger));
        Guard.NotNull(random, nameof(random));

        _timeProvider = timeProvider;
        _currentRetry = currentRetry;
        _logger = logger;
        _random = random;
        _pipeline = BuildPipeline();
    }

    private static Func<RetryPolicyOptions> RetryOf(IOptions<MailgunnerOptions> options)
    {
        Guard.NotNull(options, nameof(options));
        return () => options.Value.Retry;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Guard.NotNull(request, nameof(request));

        var retry = _currentRetry();
        var context = ResilienceContextPool.Shared.Get(cancellationToken);
        var counter = new AttemptCounter();
        context.Properties.Set(RetryKey, retry);
        context.Properties.Set(AttemptCounterKey, counter);
        context.Properties.Set(IsSendKey, MailgunRequestMarkers.IsSend(request));

        try
        {
            var response = await _pipeline
                .ExecuteAsync(
                    async ctx => await SendAttemptAsync(request, retry.AttemptTimeout, ctx.CancellationToken).ConfigureAwait(false),
                    context)
                .ConfigureAwait(false);

            if (retry.MaxRetryAttempts > 0
                && counter.Retries >= retry.MaxRetryAttempts
                && RetryClassification.IsRetryableStatus((int)response.StatusCode))
            {
                LogRetriesExhausted(
                    _logger,
                    counter.Retries + 1,
                    ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture),
                    null);
            }

            return response;
        }
        catch (Exception ex) when (
            retry.MaxRetryAttempts > 0
            && counter.Retries >= retry.MaxRetryAttempts
            && RetryClassification.IsTransientTransport(ex, cancellationToken))
        {
            LogRetriesExhausted(_logger, counter.Retries + 1, ex.GetType().Name, null);
            throw;
        }
        finally
        {
            ResilienceContextPool.Shared.Return(context);
        }
    }

    /// <summary>
    /// Runs one attempt under <see cref="RetryPolicyOptions.AttemptTimeout"/>. A timeout is reported as
    /// <see cref="TimeoutException"/> (retryable under the full policy); the caller's own cancellation
    /// propagates unchanged.
    /// </summary>
    private async Task<HttpResponseMessage> SendAttemptAsync(
        HttpRequestMessage request, TimeSpan timeout, CancellationToken callerToken)
    {
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(callerToken);
        attempt.CancelAfter(timeout);
        try
        {
            return await base.SendAsync(request, attempt.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (attempt.IsCancellationRequested && !callerToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"The Mailgun request attempt exceeded the attempt timeout of {timeout}.", ex);
        }
    }

    private ResiliencePipeline<HttpResponseMessage> BuildPipeline()
    {
        // The pipeline outlives a configuration change, so it allows the largest budget and
        // ShouldRetry applies the one in force for the request.
        var retry = new RetryStrategyOptions<HttpResponseMessage>
        {
            ShouldHandle = args => new ValueTask<bool>(ShouldRetry(args.Outcome, args.AttemptNumber, args.Context)),
            MaxRetryAttempts = RetryPolicyOptions.MaxAllowedRetryAttempts,
            DelayGenerator = args =>
                new ValueTask<TimeSpan?>(ComputeDelay(args.Outcome, args.AttemptNumber, RetryOf(args.Context))),
            OnRetry = args =>
            {
                if (args.Context.Properties.TryGetValue(AttemptCounterKey, out var counter))
                {
                    counter.Retries++;
                }

                return default;
            },
        };

        return new ResiliencePipelineBuilder<HttpResponseMessage> { TimeProvider = _timeProvider }
            .AddRetry(retry)
            .Build();
    }

    private static RetryPolicyOptions RetryOf(ResilienceContext context) =>
        context.Properties.GetValue(RetryKey, null!);

    private static bool ShouldRetry(
        Outcome<HttpResponseMessage> outcome, int attemptNumber, ResilienceContext context)
    {
        var retry = RetryOf(context);
        if (attemptNumber >= retry.MaxRetryAttempts)
        {
            return false;
        }

        var isSend = context.Properties.TryGetValue(IsSendKey, out var send) && send;
        if (isSend)
        {
            switch (retry.SendRetryMode)
            {
                case SendRetryMode.Safe:
                    // A send is not idempotent: retry only a rate-limit rejection.
                    return outcome.Result is { } rejected && RetryClassification.IsRateLimited((int)rejected.StatusCode);
                case SendRetryMode.Full:
                    break;
                default:
                    throw new InvalidOperationException("The send retry mode must be Safe or Full.");
            }
        }

        if (outcome.Exception is { } exception)
        {
            return RetryClassification.IsTransientTransport(exception, context.CancellationToken);
        }

        return outcome.Result is { } response
            && RetryClassification.IsRetryableStatus((int)response.StatusCode);
    }

    private TimeSpan? ComputeDelay(Outcome<HttpResponseMessage> outcome, int attemptNumber, RetryPolicyOptions retry)
    {
        // A wait requested by the server takes precedence (clamped to the cap).
        if (outcome.Result is { } response)
        {
            var now = _timeProvider.GetUtcNow();
            var requested = RetryClassification.ParseRetryAfter(response.Headers.RetryAfter, now);

            // Mailgun can send the reset time with any response; it explains the failure only for a rate limit.
            if (requested is null && RetryClassification.IsRateLimited((int)response.StatusCode))
            {
                requested = RetryClassification.ParseRateLimitReset(response.Headers, now);
            }

            if (requested is { } wait)
            {
                return RetryClassification.Cap(wait, retry.MaxSingleWait);
            }
        }

        // Fallback: exponential base growth plus bounded additive jitter, then cap.
        return ComputeBackoffDelay(retry, attemptNumber);
    }

    /// <summary>
    /// Computes the exponential-backoff-plus-jitter wait for the given 0-based retry attempt,
    /// saturated at <see cref="RetryPolicyOptions.MaxSingleWait"/>. Computed in <c>double</c> so a
    /// large <see cref="RetryPolicyOptions.BaseDelay"/> or attempt count cannot overflow the tick
    /// count the way multiplying <see cref="TimeSpan"/> values directly used to. <c>internal</c>
    /// (rather than <c>private</c>) so the saturating behavior can be pinned directly at
    /// configurations — such as <see cref="TimeSpan.MaxValue"/> — that a real wait can never reach
    /// end-to-end, since a wait that long exceeds what <see cref="Task.Delay(TimeSpan)"/> itself can
    /// schedule.
    /// </summary>
    /// <param name="retry">The retry tuning in force for the request.</param>
    /// <param name="attemptNumber">The 0-based retry attempt number.</param>
    /// <returns>The computed, capped wait.</returns>
    internal TimeSpan ComputeBackoffDelay(RetryPolicyOptions retry, int attemptNumber)
    {
        var capTicks = (double)retry.MaxSingleWait.Ticks;
        var baseTicks = Math.Min(retry.BaseDelay.Ticks * Math.Pow(2, attemptNumber), capTicks);
        var jitterTicks = retry.UseJitter ? baseTicks * _random.NextDouble() * JitterFraction : 0d;
        var totalTicks = baseTicks + jitterTicks;

        // capTicks may itself be the double rounding of long.MaxValue up to exactly 2^63 (when
        // MaxSingleWait is TimeSpan.MaxValue), which does not fit back into a long. Comparing in
        // double space and returning the configured MaxSingleWait verbatim once saturated avoids
        // ever casting a value that could round up to (or past) that boundary — an unchecked cast
        // there would silently wrap to a large negative TimeSpan instead of throwing.
        return totalTicks >= capTicks
            ? retry.MaxSingleWait
            : TimeSpan.FromTicks((long)totalTicks);
    }

    /// <summary>Per-execution mutable retry count carried through the resilience context.</summary>
    private sealed class AttemptCounter
    {
        public int Retries;
    }
}
