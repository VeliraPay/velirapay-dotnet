namespace VeliraPay;

/// <summary>The API failed to handle the request (5xx).</summary>
public sealed class ServerException : ApiException
{
    /// <inheritdoc cref="ApiException(string, ApiResponse)"/>
    public ServerException(string message, ApiResponse response)
        : this(message, response, null)
    {
    }

    /// <summary>Create a server error with the key sent on the request.</summary>
    public ServerException(string message, ApiResponse response, string? idempotencyKey)
        : base(message, response)
    {
        IdempotencyKey = idempotencyKey;
    }

    /// <summary>The key to reuse if the write reached the API before the failure.</summary>
    public string? IdempotencyKey { get; }
}
