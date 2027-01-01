using System.Runtime.CompilerServices;

namespace VeliraPay;

/// <summary>The /v1/members endpoints. Reading needs the sensitive members:read; changing a role or removing someone needs members:write on a key acting for a current owner.</summary>
public sealed class MemberService : Service
{
    internal MemberService(HttpTransport transport)
        : base(transport)
    {
    }

    /// <summary>List the account's members, oldest first.</summary>
    /// <param name="options">The page to fetch.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task<Page<Member>> ListAsync(ListOptions? options = null, CancellationToken cancellationToken = default)
        => PageAsync("/v1/members", Query(options), member => new Member(member), cancellationToken);

    /// <summary>Iterate over every member, oldest first, fetching pages as they are reached.</summary>
    /// <param name="options">How many members to fetch at a time.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    public async IAsyncEnumerable<Member> IteratorAsync(ListOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var page = await ListAsync(options, cancellationToken).ConfigureAwait(false);

        await foreach (var member in page.AutoPagingIteratorAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return member;
        }
    }

    /// <summary>
    /// Give a member another role: "admin", "finance", "support" or "viewer". An owner is never changed this way.
    /// Taking the admin role away also gives every webhook endpoint of the account, in live and test mode, a new signing secret. The old one keeps signing
    /// for a day, and the owners and admins are emailed which endpoints got one, so give each receiver its new secret within that day.
    /// The answer is never replayed, since who may make the change is decided on every request: when it is lost and the request is repeated with the
    /// same idempotency key, as a retry is, the call throws a <see cref="ConflictException"/> whose <see cref="ConflictException.WasReplayed"/> is true.
    /// The role was changed then: list the members to read it again, rather than repeating the change.
    /// </summary>
    /// <param name="id">The member's id.</param>
    /// <param name="options">The role.</param>
    /// <param name="requestOptions">An idempotency key.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="ConflictException">The role was already changed by an earlier request with the same idempotency key, whose answer was lost.</exception>
    public async Task<Member> UpdateAsync(string id, MemberUpdateOptions options, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        return new Member(await RequestAsync(HttpMethod.Patch, Path("/v1/members/{id}", id), options, requestOptions, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Remove a member, which also revokes the API keys acting for them. An owner is never removed this way.
    /// Removing an admin also gives every other webhook endpoint of the account, in live and test mode, a new signing secret. The old one keeps signing
    /// for a day, and the owners and admins are emailed which endpoints got one, so give each receiver its new secret within that day.
    /// The answer is never replayed: a repeat
    /// with the same idempotency key, as a retry after a lost answer is, is answered with a conflict whose <see cref="ConflictException.WasReplayed"/>
    /// is true, which this takes as the member removed and returns normally.
    /// </summary>
    /// <param name="id">The member's id.</param>
    /// <param name="requestOptions">An idempotency key.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task RemoveAsync(string id, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        => DeleteNeverReplayedAsync(Path("/v1/members/{id}", id), requestOptions, cancellationToken);
}
