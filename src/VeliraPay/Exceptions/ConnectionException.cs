namespace VeliraPay;

/// <summary>The API could not be reached, or its answer could not be read, after any retries.</summary>
public sealed class ConnectionException : VeliraPayException
{
    /// <summary>Create a new exception.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The network error that caused it.</param>
    public ConnectionException(string message, Exception? innerException = null)
        : this(message, innerException, null)
    {
    }

    /// <summary>Create a new exception for a request sent with an idempotency key.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The network error that caused it.</param>
    /// <param name="idempotencyKey">The Idempotency-Key the request was sent with, or null when it carried none.</param>
    public ConnectionException(string message, Exception? innerException, string? idempotencyKey)
        : base(message, innerException)
    {
        IdempotencyKey = idempotencyKey;
    }

    /// <summary>
    /// The Idempotency-Key the request was sent with, the one the library made up included, under which repeating it is safe: a write may have been
    /// carried out though its answer never came, and a repeat with this key gets the first request's answer if it succeeded. Null for a read, or for
    /// a write with retries off and no key given.
    /// </summary>
    public string? IdempotencyKey { get; }
}
