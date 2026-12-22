namespace Mailgunner;

/// <summary>
/// A ready-made MIME message to send with <see cref="IMailgunnerClient.SendMimeAsync"/>. The sender,
/// subject, body, and attachments are the ones inside the MIME text; <see cref="To"/> alone decides who
/// receives it, whatever the MIME headers say.
/// </summary>
public sealed class MailgunMimeMessage
{
    private const string FileName = "message.mime";

    /// <summary>Initializes a message from MIME bytes.</summary>
    /// <param name="mime">The complete MIME message. The array is referenced, not copied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="mime"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="mime"/> is empty.</exception>
    public MailgunMimeMessage(byte[] mime)
    {
        Internal.Guard.NotNull(mime, nameof(mime));
        if (mime.Length == 0)
        {
            throw new ArgumentException("The MIME message must not be empty.", nameof(mime));
        }

        Mime = new MailgunFile(FileName, mime);
    }

    /// <summary>
    /// Initializes a message from a stream. <paramref name="openMime"/> is invoked once per attempt, so it
    /// must return a fresh readable stream every time; the library disposes each one.
    /// </summary>
    /// <param name="openMime">Opens a fresh stream over the complete MIME message.</param>
    /// <param name="length">The optional length, letting the request carry <c>Content-Length</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="openMime"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative.</exception>
    public MailgunMimeMessage(Func<Stream> openMime, long? length = null)
    {
        Internal.Guard.NotNull(openMime, nameof(openMime));
        Mime = new MailgunFile(FileName, openMime, contentType: null, length);
    }

    /// <summary>Gets the recipients. At least one is required.</summary>
    public IList<EmailAddress> To { get; } = new List<EmailAddress>();

    /// <summary>
    /// Gets or sets the optional send enrichments (tags, test mode, tracking, scheduled delivery, and so
    /// on). Never set to null; a null value is rejected when the request is built.
    /// </summary>
    public MailgunSendOptions Options { get; set; } = new MailgunSendOptions();

    /// <summary>Gets the MIME text as the file part it is sent as.</summary>
    internal MailgunFile Mime { get; }
}
