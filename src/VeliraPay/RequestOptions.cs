namespace VeliraPay;

/// <summary>Options for one request that changes something.</summary>
public sealed class RequestOptions
{
    /// <summary>
    /// Up to 255 bytes of printable ASCII, such as "order-1042-attempt-1". For 24 hours, a repeat with the same key, for the same account, mode, method and path,
    /// gets the first successful response instead of being carried out again. Reuse a key only to retry the same request: a new attempt,
    /// such as a charge replacing one that expired, needs a new key, or it gets the old charge back, and different serialized body bytes under the same key throw a <see cref="ConflictException"/>.
    /// The answers that carry a new API key or a webhook signing secret are the exception: they are never kept, so a repeat of <see cref="ApiKeyService.CreateAsync"/>,
    /// <see cref="WebhookEndpointService.CreateAsync"/> or <see cref="WebhookEndpointService.RotateSecretAsync"/> throws a <see cref="ConflictException"/> whose
    /// <see cref="ConflictException.WasReplayed"/> is true, meaning the first one succeeded. A change to an API key or a member is never kept either, since who
    /// may make it is decided on every request: a repeat of <see cref="ApiKeyService.UpdateAsync"/> or <see cref="MemberService.UpdateAsync"/> throws the same,
    /// meaning the change was made, while <see cref="ApiKeyService.RevokeAsync"/> and <see cref="MemberService.RemoveAsync"/> return normally.
    /// Without a key, the library makes one up per call while retries are on.
    /// </summary>
    public string? IdempotencyKey { get; set; }
}
