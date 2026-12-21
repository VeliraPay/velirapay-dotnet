namespace VeliraPay;

/// <summary>The API answered with something this library cannot read, such as a successful answer that is not JSON.</summary>
public sealed class UnexpectedResponseException : ApiException
{
    /// <summary>The request key, if any, since the API may already have completed the write.</summary>
    public string? IdempotencyKey => Response.IdempotencyKey;

    /// <inheritdoc cref="ApiException(string, ApiResponse)"/>
    public UnexpectedResponseException(string message, ApiResponse response)
        : base(message, response)
    {
    }
}
