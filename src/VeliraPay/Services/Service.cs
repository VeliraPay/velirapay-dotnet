using System.Text.Json;

namespace VeliraPay;

/// <summary>The requests shared by every group of endpoints.</summary>
public abstract class Service
{
    /// <summary>Create a group of endpoints that sends its requests through a transport.</summary>
    private protected Service(HttpTransport transport)
    {
        Transport = transport;
    }

    /// <summary>Sends the requests.</summary>
    private protected HttpTransport Transport { get; }

    /// <summary>Send a request and return the object under the response's "data" key.</summary>
    private protected async Task<JsonElement> RequestAsync(HttpMethod method, string path, BaseOptions? body, RequestOptions? requestOptions, CancellationToken cancellationToken)
        => Data(await RespondAsync(method, path, body, requestOptions, cancellationToken).ConfigureAwait(false));

    /// <summary>Send a request and return the whole response, for answers whose meta matters too.</summary>
    private protected Task<ApiResponse> RespondAsync(HttpMethod method, string path, BaseOptions? body, RequestOptions? requestOptions, CancellationToken cancellationToken)
        => Transport.RequestAsync(method, path, null, body?.Parameters, requestOptions?.IdempotencyKey, cancellationToken);

    /// <summary>
    /// Send a removal whose answer the API never keeps, since who may make it is decided on every request. Repeated with the same idempotency key,
    /// as a retry after a lost answer is, it is answered with a replayed conflict saying the earlier request already succeeded: the removal is done.
    /// </summary>
    private protected async Task DeleteNeverReplayedAsync(string path, RequestOptions? requestOptions, CancellationToken cancellationToken)
    {
        try
        {
            await RespondAsync(HttpMethod.Delete, path, null, requestOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (ConflictException exception) when (exception.WasReplayed)
        {
            // The earlier request with this key removed it, which is what was asked.
        }
    }

    /// <summary>Fetch one page of a list.</summary>
    private protected async Task<Page<T>> PageAsync<T>(string path, IReadOnlyList<string> query, Func<JsonElement, T> hydrate, CancellationToken cancellationToken)
        where T : ApiResource
    {
        var response = await Transport.RequestAsync(HttpMethod.Get, path, query, null, null, cancellationToken).ConfigureAwait(false);
        var data = List(response).Select(hydrate).ToList();
        var meta = Meta(response);
        var currentPage = JsonValues.TryGet(meta, "current_page", out var current) ? JsonValues.Integer(current) ?? 1 : 1;

        return new Page<T>(
            data,
            currentPage,
            JsonValues.TryGet(meta, "last_page", out var last) ? JsonValues.Integer(last) ?? currentPage : currentPage,
            JsonValues.TryGet(meta, "per_page", out var perPage) ? JsonValues.Integer(perPage) ?? data.Count : data.Count,
            JsonValues.TryGet(meta, "total", out var total) ? JsonValues.Integer(total) ?? data.Count : data.Count,
            meta,
            (page, token) => PageAsync(path, WithPage(query, page), hydrate, token));
    }

    /// <summary>Capture the filters before a caller can change them or dispose their JSON document.</summary>
    private protected static IReadOnlyList<string> Query(BaseOptions? options) => options is null ? [] : ParamsEncoder.Query(options.Parameters);

    /// <summary>Read the object under a response's "data" key.</summary>
    private protected static JsonElement Data(ApiResponse response)
    {
        if (!JsonValues.TryGet(response.Json(), "data", out var data) || data.ValueKind != JsonValueKind.Object || data.GetPropertyCount() == 0)
        {
            throw new UnexpectedResponseException("The VeliraPay API answered without the object it was asked for.", response);
        }

        return data;
    }

    /// <summary>Read what is under a response's "meta" key.</summary>
    private protected static JsonElement Meta(ApiResponse response)
        => JsonValues.TryGet(response.Json(), "meta", out var meta) && meta.ValueKind == JsonValueKind.Object ? meta : JsonValues.EmptyObject;

    /// <summary>Read the objects of the list under a response's "data" key.</summary>
    private protected static IEnumerable<JsonElement> List(ApiResponse response)
    {
        if (!JsonValues.TryGet(response.Json(), "data", out var data) || data.ValueKind != JsonValueKind.Array)
        {
            throw new UnexpectedResponseException("The VeliraPay API answered without the list it was asked for.", response);
        }

        foreach (var item in data.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || item.GetPropertyCount() == 0)
            {
                throw new UnexpectedResponseException("The VeliraPay API must return a non-empty object for each list item.", response);
            }

            yield return item;
        }
    }

    /// <summary>Build a path with the given ids escaped into its {id} placeholders, in order.</summary>
    /// <exception cref="InvalidArgumentException">An id is empty, or one a URL would read as a directory.</exception>
    private protected static string Path(string template, params string?[] ids)
    {
        var path = template;

        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new InvalidArgumentException($"The id in {template} cannot be empty.");
            }

            // A URL reads "." and ".." as steps along the path, and the API an escaped slash as a plain one: either would reach another endpoint.
            if (id is "." or ".." || id.Contains('/'))
            {
                throw new InvalidArgumentException($"The id in {template} cannot be \"{id}\".");
            }

            var at = path.IndexOf("{id}", StringComparison.Ordinal);
            path = string.Concat(path.AsSpan(0, at), Uri.EscapeDataString(id), path.AsSpan(at + 4));
        }

        return path;
    }

    /// <summary>The parameters of a list request with another page.</summary>
    private static List<string> WithPage(IReadOnlyList<string> query, int page)
    {
        var parameters = new List<string>(query);
        var index = parameters.FindIndex(pair => pair.StartsWith("page=", StringComparison.Ordinal));
        var number = FormattableString.Invariant($"page={page}");

        if (index >= 0)
        {
            parameters[index] = number;
        }
        else
        {
            parameters.Add(number);
        }

        return parameters;
    }
}
