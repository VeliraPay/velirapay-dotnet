using System.Text.Json;

namespace VeliraPay;

/// <summary>A shareable checkout page that creates a charge for each customer who pays through it.</summary>
public sealed class PaymentLink : ApiResource
{
    /// <summary>Read a payment link from the JSON the API sent.</summary>
    /// <param name="json">The payment link, as a JSON object.</param>
    public PaymentLink(JsonElement json)
        : base(json)
    {
        var data = RawJson;

        Id = JsonValues.String(data, "id", JsonValues.String(data, "code"));
        Title = JsonValues.String(data, "title");
        Description = JsonValues.NullableString(data, "description");
        PricingType = JsonValues.String(data, "pricing_type");
        Amount = JsonValues.NullableDecimal(data, "amount");
        SuggestedAmounts = JsonValues.Amounts(data, "suggested_amounts");
        MinAmount = JsonValues.NullableDecimal(data, "min_amount");
        MaxAmount = JsonValues.NullableDecimal(data, "max_amount");
        Currency = JsonValues.String(data, "currency");
        AcceptedAssets = JsonValues.NullableStrings(data, "accepted_assets");
        Status = JsonValues.String(data, "status");
        SuccessUrl = JsonValues.NullableString(data, "success_url");
        CancelUrl = JsonValues.NullableString(data, "cancel_url");
        CollectName = JsonValues.Bool(data, "collect_name");
        RequireEmail = JsonValues.Bool(data, "require_email");
        CollectBillingDetails = JsonValues.Bool(data, "collect_billing_details");
        ProcessingFeePaidBy = JsonValues.NullableString(data, "processing_fee_paid_by");
        CustomFields = [.. JsonValues.Records(data, "custom_fields").Select(field => new CheckoutQuestion(JsonValues.String(field, "label"), JsonValues.Bool(field, "required"))
        {
            Type = JsonValues.String(field, "type", QuestionType.Text),
            Placeholder = JsonValues.NullableString(field, "placeholder"),
            Help = JsonValues.NullableString(field, "help"),
            Options = JsonValues.NullableStrings(field, "options"),
            Min = JsonValues.NullableString(field, "min"),
            Max = JsonValues.NullableString(field, "max"),
            Pattern = JsonValues.NullableString(field, "pattern"),
            PatternHint = JsonValues.NullableString(field, "pattern_hint"),
        })];
        SuccessMessage = JsonValues.NullableString(data, "success_message");
        ExpiresAt = JsonValues.Date(data, "expires_at");
        MaxPayments = JsonValues.NullableInt(data, "max_payments");
        AcceptingPayments = JsonValues.Bool(data, "accepting_payments");
        ViewsCount = JsonValues.Int(data, "views_count");
        CheckoutUrl = JsonValues.String(data, "checkout_url");
        CreatedAt = JsonValues.Date(data, "created_at");
        UpdatedAt = JsonValues.Date(data, "updated_at");
    }

    /// <summary>The link's public code, also the last segment of its checkout URL.</summary>
    public string Id { get; }

    /// <summary>The title shown on the checkout.</summary>
    public string Title { get; }

    /// <summary>The description shown on the checkout.</summary>
    public string? Description { get; }

    /// <summary>One of the <see cref="VeliraPay.PricingType"/> values: fixed or open.</summary>
    public string PricingType { get; }

    /// <summary>The price of a fixed-price link.</summary>
    public decimal? Amount { get; }

    /// <summary>Amounts offered as shortcuts on an open-price link.</summary>
    public IReadOnlyList<decimal> SuggestedAmounts { get; }

    /// <summary>The least a customer may pay on an open-price link.</summary>
    public decimal? MinAmount { get; }

    /// <summary>The most a customer may pay on an open-price link.</summary>
    public decimal? MaxAmount { get; }

    /// <summary>The fiat currency the link is priced in.</summary>
    public string Currency { get; }

    /// <summary>The coins the link takes, or null for every coin the account can receive.</summary>
    public IReadOnlyList<string>? AcceptedAssets { get; }

    /// <summary>One of the <see cref="PaymentLinkStatus"/> values: active or archived.</summary>
    public string Status { get; }

    /// <summary>Where the customer is sent after paying.</summary>
    public string? SuccessUrl { get; }

    /// <summary>Where the customer is sent when they give up.</summary>
    public string? CancelUrl { get; }

    /// <summary>Whether the checkout asks for the customer's name.</summary>
    public bool CollectName { get; }

    /// <summary>Whether the checkout requires the customer's email address.</summary>
    public bool RequireEmail { get; }

    /// <summary>Whether the checkout asks for the customer's business name, tax number and billing address.</summary>
    public bool CollectBillingDetails { get; }

    /// <summary>Who pays the processing fee on the link's payments, one of the <see cref="FeePayer"/> values, or null to follow the account's default (<see cref="AccountCheckout.ProcessingFeePaidBy"/>) as it is when each customer pays.</summary>
    public string? ProcessingFeePaidBy { get; }

    /// <summary>The questions the checkout asks.</summary>
    public IReadOnlyList<CheckoutQuestion> CustomFields { get; }

    /// <summary>The message shown once the payment lands.</summary>
    public string? SuccessMessage { get; }

    /// <summary>When the link stops taking payments.</summary>
    public DateTimeOffset? ExpiresAt { get; }

    /// <summary>How many payments the link takes before it closes.</summary>
    public int? MaxPayments { get; }

    /// <summary>Whether the link takes payments right now.</summary>
    public bool AcceptingPayments { get; }

    /// <summary>How many times the checkout was opened.</summary>
    public int ViewsCount { get; }

    /// <summary>The checkout page to share.</summary>
    public string CheckoutUrl { get; }

    /// <summary>When the link was created.</summary>
    public DateTimeOffset? CreatedAt { get; }

    /// <summary>When the link was last changed.</summary>
    public DateTimeOffset? UpdatedAt { get; }

    /// <summary>Whether the link is active rather than archived.</summary>
    public bool IsActive => Status == PaymentLinkStatus.Active;

    /// <summary>Whether the link was archived.</summary>
    public bool IsArchived => Status == PaymentLinkStatus.Archived;

    /// <summary>Whether the link has a set price rather than one the customer names.</summary>
    public bool HasFixedAmount => PricingType == VeliraPay.PricingType.Fixed;
}

/// <summary>A question a payment link's checkout asks, with its settings: those its type does not use are null.</summary>
/// <param name="Label">The question.</param>
/// <param name="Required">Whether the customer must answer it.</param>
public sealed record CheckoutQuestion(string Label, bool Required)
{
    /// <summary>One of the <see cref="QuestionType"/> values, or one the API added after this version of the library; "text" for a link saved before types.</summary>
    public string Type { get; init; } = QuestionType.Text;

    /// <summary>A hint shown in the empty field, for text, textarea, number, email and url.</summary>
    public string? Placeholder { get; init; }

    /// <summary>A line shown under the field.</summary>
    public string? Help { get; init; }

    /// <summary>The choices of a select question, in order.</summary>
    public IReadOnlyList<string>? Options { get; init; }

    /// <summary>For text and textarea the fewest characters, for number the lowest value, for date the earliest as YYYY-MM-DD.</summary>
    public string? Min { get; init; }

    /// <summary>For text and textarea the most characters, for number the highest value, for date the latest as YYYY-MM-DD.</summary>
    public string? Max { get; init; }

    /// <summary>For text: a regular expression the whole answer has to match.</summary>
    public string? Pattern { get; init; }

    /// <summary>The message shown when an answer does not match <see cref="Pattern"/>.</summary>
    public string? PatternHint { get; init; }
}
