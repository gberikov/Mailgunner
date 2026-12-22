namespace Mailgunner;

/// <summary>One condition of a <see cref="LogQuery"/>, passed to Mailgun as it is.</summary>
public sealed class LogFilter
{
    /// <summary>Initializes a new instance of the <see cref="LogFilter"/> class.</summary>
    /// <param name="attribute">The Mailgun attribute, such as <c>tag</c>, <c>severity</c>, <c>subject</c>, or <c>recipient_domain</c>.</param>
    /// <param name="comparator">The comparator, such as <c>=</c>, <c>!=</c>, <c>contains</c>, <c>&lt;</c>, or <c>&gt;</c>. Which ones apply depends on the attribute.</param>
    /// <param name="values">The values to compare with.</param>
    /// <exception cref="ArgumentException">An argument is null or blank, or there is no value.</exception>
    public LogFilter(string attribute, string comparator, params string[] values)
    {
        if (string.IsNullOrWhiteSpace(attribute))
        {
            throw new ArgumentException("An attribute is required.", nameof(attribute));
        }

        if (string.IsNullOrWhiteSpace(comparator))
        {
            throw new ArgumentException("A comparator is required.", nameof(comparator));
        }

        if (values is null || values.Length == 0 || values.Any(static v => v is null))
        {
            throw new ArgumentException("At least one value is required, and none may be null.", nameof(values));
        }

        Attribute = attribute;
        Comparator = comparator;
        Values = values.ToArray();
    }

    /// <summary>Gets the attribute.</summary>
    public string Attribute { get; }

    /// <summary>Gets the comparator.</summary>
    public string Comparator { get; }

    /// <summary>Gets the values.</summary>
    public IReadOnlyList<string> Values { get; }
}
