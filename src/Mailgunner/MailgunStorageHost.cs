namespace Mailgunner;

/// <summary>
/// The Mailgun host that stores a message until it is delivered. It is the host name in the message's
/// storage URL, which its log events carry (<see cref="LogEvent.StorageUrls"/>).
/// </summary>
public enum MailgunStorageHost
{
    /// <summary><c>storage-us-east4.api.mailgun.net</c>.</summary>
    UsEast4 = 1,

    /// <summary><c>storage-us-west1.api.mailgun.net</c>.</summary>
    UsWest1 = 2,

    /// <summary><c>storage-europe-west1.api.mailgun.net</c>.</summary>
    EuropeWest1 = 3,
}
