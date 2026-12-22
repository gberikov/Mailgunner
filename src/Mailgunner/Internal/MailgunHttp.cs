namespace Mailgunner.Internal;

/// <summary>
/// The single request/response primitive shared by every operation, so every
/// capability honors one error contract: any non-success response surfaces as
/// <see cref="MailgunnerException"/> carrying the status code and raw body.
/// </summary>
internal static class MailgunHttp
{
    /// <summary>
    /// Issues <paramref name="request"/>, reads the body, and throws <see cref="MailgunnerException"/> on a
    /// non-success status. Disposes the request and the response.
    /// </summary>
    /// <param name="httpClient">The configured typed client.</param>
    /// <param name="request">The request to send (disposed by this method).</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The status code and raw body of a success response.</returns>
    public static async Task<(int Status, string Body)> SendAsync(
        HttpClient httpClient,
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        using (request)
        using (var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
        {
#if NET
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
#else
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
#endif
            if (!response.IsSuccessStatusCode)
            {
                throw new MailgunnerException((int)response.StatusCode, body);
            }

            return ((int)response.StatusCode, body);
        }
    }

    /// <summary>
    /// Deserializes a success body with source-generated metadata. A body that is not valid JSON surfaces
    /// as <see cref="MailgunnerException"/> (status + raw body), the same contract as the send path, rather
    /// than as a raw <see cref="System.Text.Json.JsonException"/>.
    /// </summary>
    /// <typeparam name="T">The wire DTO type.</typeparam>
    /// <param name="body">The raw response body.</param>
    /// <param name="typeInfo">The source-generated metadata for <typeparamref name="T"/>.</param>
    /// <param name="status">The response status code, carried on the exception.</param>
    /// <returns>The deserialized value, or <see langword="null"/> for a JSON <c>null</c> or empty body.</returns>
    public static T? Deserialize<T>(string body, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo, int status)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize(body, typeInfo);
        }
        catch (System.Text.Json.JsonException)
        {
            throw new MailgunnerException(status, body);
        }
    }

    /// <summary>Appends one string field to a multipart body.</summary>
    /// <param name="content">The multipart body being built.</param>
    /// <param name="name">The field name.</param>
    /// <param name="value">The field value.</param>
    public static void AddField(MultipartFormDataContent content, string name, string value) =>
        content.Add(new StringContent(value), name);

    /// <summary>
    /// POSTs <paramref name="content"/> to an endpoint that queues an email, under <see cref="SendRetryMode"/>,
    /// and parses the response into a <see cref="SendResult"/>. Throws <see cref="MailgunnerException"/> on a
    /// non-success response or an unparseable success body, so every kind of send honors one contract.
    /// </summary>
    /// <param name="httpClient">The configured typed client.</param>
    /// <param name="uri">The endpoint.</param>
    /// <param name="content">The multipart body.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>Mailgun's message id and status message.</returns>
    public static async Task<SendResult> SendMessageAsync(
        HttpClient httpClient, Uri uri, HttpContent content, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = content };
        MailgunRequestMarkers.MarkAsSend(request);

        var (status, body) = await SendAsync(httpClient, request, cancellationToken).ConfigureAwait(false);
        return TryParseResult(body, out var result) ? result : throw new MailgunnerException(status, body);
    }

    /// <summary>Checks a value that becomes a path segment and percent-encodes it.</summary>
    /// <param name="value">The raw value.</param>
    /// <param name="paramName">The parameter name reported in the exception.</param>
    /// <returns>The encoded segment.</returns>
    /// <exception cref="ArgumentException">The value is blank, or is a dot segment, which would address another resource.</exception>
    public static string PathSegment(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value) || value is "." or "..")
        {
            throw new ArgumentException("A non-blank value other than \".\" and \"..\" is required.", paramName);
        }

        return Uri.EscapeDataString(value);
    }

    private static bool TryParseResult(string body, out SendResult result)
    {
        result = null!;

        if (string.IsNullOrWhiteSpace(body))
        {
            return false;
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != System.Text.Json.JsonValueKind.Object
                || !root.TryGetProperty("id", out var id)
                || !root.TryGetProperty("message", out var messageElement)
                || id.ValueKind != System.Text.Json.JsonValueKind.String
                || messageElement.ValueKind != System.Text.Json.JsonValueKind.String)
            {
                return false;
            }

            result = new SendResult(id.GetString()!, messageElement.GetString()!);
            return true;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }
}
