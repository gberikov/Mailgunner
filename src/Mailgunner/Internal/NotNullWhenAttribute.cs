#if !NET
namespace System.Diagnostics.CodeAnalysis;

/// <summary>
/// Compiler-support shim for target frameworks (such as <c>netstandard2.0</c>) whose base class library
/// does not ship this attribute. Lets a <c>Try…</c> method say that its result is set on success.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
internal sealed class NotNullWhenAttribute : Attribute
{
    /// <summary>Initializes a new instance of the <see cref="NotNullWhenAttribute"/> class.</summary>
    /// <param name="returnValue">The return value for which the parameter is not null.</param>
    public NotNullWhenAttribute(bool returnValue)
    {
        ReturnValue = returnValue;
    }

    /// <summary>Gets a value indicating whether the parameter is not null when the method returns this value.</summary>
    public bool ReturnValue { get; }
}
#endif
