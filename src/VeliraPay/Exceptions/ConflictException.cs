namespace VeliraPay;

/// <summary>
/// The object's state does not allow the action, or an idempotency key was reused for a different request or is held by one still being processed (409).
/// Also the answer to repeating a write whose answer carried a secret, which is shown once and never replayed: see <see cref="WasReplayed"/>.
/// </summary>
public sealed class ConflictException : ApiException
{
    /// <inheritdoc cref="ApiException(string, ApiResponse)"/>
    public ConflictException(string message, ApiResponse response)
        : this(message, response, null)
    {
    }

    /// <summary>Create a new exception for a request sent with an idempotency key.</summary>
    /// <param name="message">The API's message, or a description of the status when it gave none.</param>
    /// <param name="response">The response that carried the error.</param>
    /// <param name="idempotencyKey">The Idempotency-Key the request was sent with, or null when it carried none.</param>
    public ConflictException(string message, ApiResponse response, string? idempotencyKey)
        : base(message, response)
    {
        IdempotencyKey = idempotencyKey;
    }

    /// <summary>
    /// Whether the API answered from an earlier request with the same idempotency key, which already succeeded but whose answer carried a secret:
    /// a new API key, or a webhook endpoint's signing secret. The key or the endpoint was created, or the secret rotated, but the secret itself is gone,
    /// so list the keys or the endpoints, revoke or rotate, and try again.
    /// </summary>
    public bool WasReplayed => Response.WasReplayed;

    /// <summary>
    /// The Idempotency-Key the request was sent with, the one the library made up included, such as to repeat a request still being processed under
    /// the same key once its <see cref="ApiException.RetryAfter"/> is over. Null when the request carried none, such as a read, or a write with
    /// retries off and no key given.
    /// </summary>
    public string? IdempotencyKey { get; }
}
