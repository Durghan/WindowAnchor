namespace WindowAnchor;

/// <summary>Indicates monitor enumeration failed rather than returned zero monitors.</summary>
public sealed class MonitorEnumerationException : Exception
{
    public MonitorEnumerationException(string message) : base(message) { }
    public MonitorEnumerationException(string message, Exception innerException)
        : base(message, innerException) { }
}
