using Mailgunner.Internal;

namespace Mailgunner;

/// <summary>Convenience operations over <see cref="ISuppressionList{TEntry}"/>.</summary>
public static class SuppressionListExtensions
{
    /// <summary>
    /// Removes an address from the list; an address that is not there is not an error. Use it when only the end
    /// state matters, for example when synchronizing the list with your own.
    /// </summary>
    /// <remarks>
    /// Mailgun answers <c>404</c> both for a missing address and for a wrong domain or region. After a
    /// <c>404</c> the method reads one entry of the list, so that a wrong configuration still throws.
    /// </remarks>
    /// <typeparam name="TEntry">The entry type of the list.</typeparam>
    /// <param name="list">The list.</param>
    /// <param name="address">The address to remove.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns><see langword="true"/> when the address was removed; <see langword="false"/> when it was not on the list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="list"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="address"/> is null or blank.</exception>
    /// <exception cref="MailgunnerException">The service returned any other non-success response.</exception>
    public static async Task<bool> RemoveIfExistsAsync<TEntry>(
        this ISuppressionList<TEntry> list, string address, CancellationToken cancellationToken = default)
    {
        Guard.NotNull(list, nameof(list));

        try
        {
            await list.RemoveAsync(address, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (MailgunnerException ex) when (ex.StatusCode == 404)
        {
            await list.ListPageAsync(1, cancellationToken).ConfigureAwait(false);
            return false;
        }
    }
}
