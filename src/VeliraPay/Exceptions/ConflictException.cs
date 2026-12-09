namespace VeliraPay;

/// <summary>
/// The object's state does not allow the action, or an idempotency key was reused for a different request or is held by one still being processed (409).
/// Also the answer to repeating a write that succeeded but whose answer is never replayed: one that carried a secret, which is shown once, or one that
/// changed an API key or a member, which is read again instead. See <see cref="WasReplayed"/>.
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
    /// Whether the API answered from an earlier request with the same idempotency key, which already succeeded but whose answer is never kept.
    /// What to do depends on the call. After <see cref="ApiKeyService.CreateAsync"/>, <see cref="WebhookEndpointService.CreateAsync"/> or
    /// <see cref="WebhookEndpointService.RotateSecretAsync"/>, the key or the endpoint was created, or the secret rotated, but the secret itself is gone,
    /// so list the keys or the endpoints, revoke or rotate, and try again under a new idempotency key. After <see cref="ApiKeyService.UpdateAsync"/> or
    /// <see cref="MemberService.UpdateAsync"/>, the change was made, since who may make it is decided on every request and its answer is not kept:
    /// list the keys or the members to read it again, rather than revoking the key or repeating the change. <see cref="ApiKeyService.RevokeAsync"/>
    /// and <see cref="MemberService.RemoveAsync"/> take such an answer as done and return normally.
    /// </summary>
    public bool WasReplayed => Response.WasReplayed;

    /// <summary>
    /// The Idempotency-Key the request was sent with, the one the library made up included, such as to repeat a request still being processed under
    /// the same key once its <see cref="ApiException.RetryAfter"/> is over. Null when the request carried none, such as a read, or a write with
    /// retries off and no key given.
    /// </summary>
    public string? IdempotencyKey { get; }
}
