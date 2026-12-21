namespace VeliraPay;

/// <summary>Too many requests were made, or a limit such as emailing an invoice again was reached (429). <see cref="ApiException.RetryAfter"/> says how long to wait.</summary>
public sealed class RateLimitException : ApiException
{
    /// <inheritdoc cref="ApiException(string, ApiResponse)"/>
    public RateLimitException(string message, ApiResponse response)
        : this(message, response, null)
    {
    }

    /// <summary>Create a rate limit error with the key sent on the request.</summary>
    public RateLimitException(string message, ApiResponse response, string? idempotencyKey)
        : base(message, response)
    {
        IdempotencyKey = idempotencyKey;
    }

    /// <summary>The key to reuse if an earlier attempt reached the API.</summary>
    public string? IdempotencyKey { get; }
}
