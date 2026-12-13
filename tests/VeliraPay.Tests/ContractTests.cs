using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using static VeliraPay.Tests.Support.TestSupport;

namespace VeliraPay.Tests;

/// <summary>The models against what the API and its webhooks send today: Fixtures/contract is a copy of the server's tests/Contract/corpus.</summary>
public sealed class ContractTests
{
    /// <summary>The field no typed property stands for: the name of the object, which its class gives.</summary>
    private const string Untyped = "object";

    /// <summary>The names of the corpus files.</summary>
    public static TheoryData<string> Corpus => [.. Directory.GetFiles(System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "contract"), "*.json").Select(file => System.IO.Path.GetFileNameWithoutExtension(file)).Order(StringComparer.Ordinal)];

    [Fact]
    public void ACreatedChargeReportsThatItsPaymentRequestWasQueued()
    {
        var charge = new Charge(JsonSerializer.SerializeToElement(Fixture("contract/charge_created")));

        Assert.True(charge.PaymentRequestQueued);
    }

    [Theory]
    [MemberData(nameof(Corpus))]
    public void EveryFieldTheServerSendsReachesATypedProperty(string name)
    {
        var document = Fixture($"contract/{name}");
        var typed = Typed(Read(name, document));
        var unread = Leaves(document, [])
            .Where(path => !Equals(path[^1], Untyped) && Others(At(document, path)).All(other => Typed(Read(name, Changed(document, path, other))) == typed))
            .Select(path => string.Join('.', path))
            .ToList();

        Assert.True(unread.Count == 0, $"{name}.json has fields no typed property reads: {string.Join(", ", unread)}.");
    }

    /// <summary>Read a corpus file through the model a client of the library gets it as; any other file is a webhook delivery.</summary>
    private static object Read(string name, JsonObject document)
    {
        var json = JsonSerializer.SerializeToElement(document);

        return name switch
        {
            "account" => new Account(json.GetProperty("data"), json.GetProperty("meta")),
            "overview" => new Overview(json.GetProperty("data"), json.GetProperty("meta")),
            "activity" => new Activity(json),
            "api_key" => new ApiKey(json),
            "asset" => new SupportedAsset(json),
            "charge" or "charge_created" => new Charge(json),
            "coupon" => new Coupon(json),
            "event" => new Event(json),
            "invitation" => new Invitation(json),
            "invoice" => new Invoice(json),
            "member" => new Member(json),
            "payment_link" => new PaymentLink(json),
            "payout" => new Payout(json),
            "payout_address" => new PayoutAddress(json),
            "payout_summary" => new PayoutSummary(json),
            "refund_request" => new RefundRequest(json),
            "webhook_delivery" => new WebhookDelivery(json),
            "webhook_endpoint" => new WebhookEndpoint(json.GetProperty("data"), json.GetProperty("meta")),
            _ => WebhookEvent.FromPayload(document.ToJsonString()),
        };
    }

    /// <summary>What a model's public properties hold, at any depth, as text two readings can be compared by.</summary>
    private static string Typed(object? value) => value switch
    {
        null => "null",
        string text => JsonSerializer.Serialize(text),
        bool flag => flag ? "true" : "false",
        JsonElement element => element.GetRawText(),
        DateTimeOffset time => time.ToString("O", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable items => $"[{string.Join(',', items.Cast<object?>().Select(Typed))}]",
        _ => $"{{{string.Join(',', value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetIndexParameters().Length == 0 && property.Name != nameof(ApiResource.RawJson))
            .Select(property => $"{property.Name}:{Typed(property.GetValue(value))}"))}}}",
    };

    /// <summary>The path of every field that holds a value, null, or an empty list or object.</summary>
    private static IEnumerable<object[]> Leaves(JsonNode? node, object[] path) => node switch
    {
        JsonObject { Count: > 0 } fields => fields.SelectMany(field => Leaves(field.Value, [.. path, field.Key])),
        JsonArray { Count: > 0 } items => items.SelectMany((item, index) => Leaves(item, [.. path, index])),
        _ => [path],
    };

    /// <summary>The value of one field.</summary>
    private static JsonNode? At(JsonNode? node, IEnumerable<object> path) => path.Aggregate(node, (parent, key) => key is int index ? parent![index] : parent![(string)key]);

    /// <summary>Values of the same kind as a field's, which a model reading it cannot mistake for the field's own: for null or an empty list or object, one of every kind.</summary>
    private static IEnumerable<JsonNode?> Others(JsonNode? value) => value switch
    {
        null => ["text", "2027-01-01T00:00:00Z", "1.5", 7, true, new JsonObject { ["key"] = "text" }, new JsonArray("text")],
        JsonObject or JsonArray => [new JsonArray(new JsonObject()), new JsonArray("text"), new JsonArray("1.5"), new JsonObject { ["key"] = "text" }],
        _ => value.GetValueKind() switch
        {
            JsonValueKind.True => [false],
            JsonValueKind.False => [true],
            JsonValueKind.Number => [value.GetValue<decimal>() + 1],
            _ => [Other(value.GetValue<string>())],
        },
    };

    /// <summary>A copy of the document with one field given another value.</summary>
    private static JsonObject Changed(JsonObject document, object[] path, JsonNode? other)
    {
        var copy = document.DeepClone().AsObject();
        var parent = At(copy, path[..^1])!;

        if (path[^1] is int index)
        {
            parent[index] = other;
        }
        else
        {
            parent[(string)path[^1]] = other;
        }

        return copy;
    }

    /// <summary>Another string of the same kind: a later date, a larger number, or else a longer text.</summary>
    private static string Other(string text)
    {
        if (Regex.IsMatch(text, @"^\d{4}-\d{2}-\d{2}"))
        {
            return $"{int.Parse(text[..4], CultureInfo.InvariantCulture) + 1}{text[4..]}";
        }

        return Regex.IsMatch(text, @"^-?\d+(\.\d+)?$") ? Regex.Replace(text, "^(-?)", "${1}1") : $"{text}x";
    }
}
