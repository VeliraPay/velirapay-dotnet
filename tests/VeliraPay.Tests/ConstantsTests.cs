using System.Reflection;
using static VeliraPay.Tests.Support.TestSupport;

namespace VeliraPay.Tests;

/// <summary>The constants for the values the API names, held against its own lists in velirapay.com, which they must be updated with.</summary>
public sealed class ConstantsTests
{
    [Fact]
    public void EveryCurrencyThePricesCanBeInHasAConstant()
    {
        // config('velirapay.currencies')
        Assert.Equal(["USD", "EUR", "GBP", "CAD", "AUD", "CHF", "TRY"], Values(typeof(Currency)));
    }

    [Fact]
    public void EveryRoleHasAConstant()
    {
        // App\Enums\TeamRole
        Assert.Equal(["owner", "admin", "finance", "support", "viewer"], Values(typeof(MemberRole)));
    }

    [Fact]
    public void EveryPayoutNetworkHasAConstant()
    {
        // App\Enums\AddressFormat
        Assert.Equal(
            ["bitcoin", "litecoin", "dogecoin", "bitcoincash", "zcash", "evm", "bsc", "base", "arbitrum", "polygon", "tron", "monero", "solana"],
            Values(typeof(AddressNetwork)));
        Assert.Equal("bitcoincash", AddressNetwork.BitcoinCash);
        Assert.Equal("zcash", AddressNetwork.Zcash);
        Assert.Equal("evm", AddressNetwork.Evm);
    }

    [Fact]
    public void EveryAssetHasAConstant()
    {
        // App\Enums\Asset, in its order. Asset.Values, which a coin from the API is checked against, holds the same.
        Assert.Equal(
            [
                "BTC", "LTC", "DOGE", "BCH", "ZEC", "ETH", "XMR", "SOL", "BNB", "TRX", "USDT", "USDC", "USDT_TRON", "USDC_BASE", "USDC_POLYGON",
                "USDT_BSC", "USDC_BSC", "USDT_POLYGON", "USDT_ARBITRUM", "USDC_ARBITRUM", "ETH_BASE", "ETH_ARBITRUM", "POL", "USDT_SOLANA", "USDC_SOLANA",
            ],
            Values(typeof(Asset)));
        Assert.Equal(Values(typeof(Asset)), Asset.Values);
        Assert.Equal("ZEC", Asset.ZEC);
    }

    [Fact]
    public void EveryCheckoutAppearanceDeliveryStatusPlanAndAccountTypeHasAConstant()
    {
        // App\Enums\CheckoutAppearance, App\Enums\WebhookDeliveryStatus and App\Enums\Plan, and the types AccountResource gives.
        Assert.Equal(["auto", "light", "dark"], Values(typeof(CheckoutAppearance)));
        Assert.Equal(["pending", "succeeded", "failed"], Values(typeof(WebhookDeliveryStatus)));
        Assert.Equal(["free", "pro"], Values(typeof(PlanName)));
        Assert.Equal(["personal", "organization"], Values(typeof(AccountType)));
    }

    [Fact]
    public void EveryFeePayerHasAConstant()
    {
        // App\Enums\FeePayer
        Assert.Equal(["merchant", "customer"], Values(typeof(FeePayer)));
    }

    [Fact]
    public void EveryCheckoutLanguageHasAConstant()
    {
        // config('velirapay.locales'), which App\Support\Locales offers at checkout, Arabic included.
        Assert.Equal(["en", "fr", "de", "es", "tr", "pt", "ru", "ar"], Values(typeof(CheckoutLocale)));
        Assert.Equal("pt", CheckoutLocale.Portuguese);
    }

    [Fact]
    public void EveryQuestionTypeHasAConstant()
    {
        // App\Enums\QuestionType
        Assert.Equal(["text", "textarea", "number", "email", "phone", "url", "date", "select", "checkbox", "country"], Values(typeof(QuestionType)));
    }

    [Fact]
    public void EveryActivityActionHasAConstant()
    {
        // App\Enums\ActivityAction, in its order.
        Assert.Equal(
            [
                "wallets.changed", "wallets.api_access_changed", "team.second_factor_requirement_changed", "payment_settings.updated", "profile.updated",
                "business_details.updated", "api_key.created", "api_key.updated", "api_key.revoked", "webhook.created", "webhook.updated", "webhook.deleted",
                "webhook.secret_rotated", "member.invited", "member.joined", "member.role_changed", "member.removed", "payment_link.created",
                "payment_link.updated", "payment_link.archived", "payment_link.restored", "member.invitation_canceled", "charge.payment_requested",
                "webhook.disabled", "charge.canceled", "charge.accepted", "refund.recorded", "refund.requested", "refund.canceled", "refund.hash_released", "invoice.voided", "plan.payment_started",
                "plan.subscription_canceled", "plan.subscription_resumed", "auth.signed_in", "auth.sign_in_failed", "auth.password_changed",
                "auth.two_factor_enabled", "auth.two_factor_disabled", "auth.signed_out_elsewhere", "auth.browser_signed_out", "auth.two_factor_failed", "auth.email_changed",
                "auth.email_change_undone",
                "auth.passkey_added", "auth.passkey_removed", "coupon.created", "coupon.updated", "coupon.deleted", "auth.app_connected",
                "auth.app_disconnected", "chat.connected", "chat.updated", "chat.removed", "chat.disabled", "sanctions.matched", "sanctions.accepted",
                "sanctions.return_requested", "auth.social_connected", "auth.social_disconnected",
                "team.created", "team.deleted", "auth.account_deleted", "auth.recovery_codes_regenerated", "auth.recovery_code_used",
                "data.exported", "auth.data_exported", "claude.linked", "claude.unlinked",
            ],
            Values(typeof(ActivityAction)));
        Assert.Equal("team.second_factor_requirement_changed", ActivityAction.SecondFactorRequirementChanged);
        Assert.Equal("member.invitation_canceled", ActivityAction.InvitationCanceled);
    }

    [Fact]
    public void TheSensitiveActivityActionsAreMarkedSo()
    {
        // ActivityAction::isSensitive(), which the log lists with action=sensitive.
        string[] sensitive =
        [
            "wallets.changed", "wallets.api_access_changed", "team.second_factor_requirement_changed", "api_key.created", "api_key.updated", "api_key.revoked",
            "webhook.secret_rotated", "member.invited", "member.joined", "member.role_changed", "member.removed", "auth.sign_in_failed", "auth.password_changed",
            "auth.two_factor_enabled", "auth.two_factor_disabled", "auth.signed_out_elsewhere", "auth.browser_signed_out", "auth.two_factor_failed",
            "auth.email_changed", "auth.email_change_undone", "auth.passkey_added", "auth.passkey_removed", "member.invitation_canceled", "webhook.disabled",
            "auth.app_connected", "auth.app_disconnected", "chat.disabled", "sanctions.matched", "sanctions.accepted", "sanctions.return_requested",
            "auth.social_connected", "auth.social_disconnected", "team.deleted", "auth.account_deleted", "auth.recovery_codes_regenerated",
            "auth.recovery_code_used", "data.exported", "auth.data_exported", "claude.linked", "claude.unlinked",
        ];

        Assert.Equal([.. sensitive.Order(StringComparer.Ordinal)], MarkedSensitive(typeof(ActivityAction)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryRefundRequestStatusHasAConstant()
    {
        // App\Enums\RefundRequestStatus
        Assert.Equal(["awaiting_address", "awaiting_transfer", "confirming", "refunded", "canceled", "expired"], Values(typeof(RefundRequestStatus)));
    }

    [Fact]
    public void TheLibrarysOwnChecksUseTheConstants()
    {
        var account = new Account(Element(Json("""{"id":"acme","type":"organization","plan":{"name":"pro"},"checkout":{}}""")));
        var delivery = new WebhookDelivery(Element(Json("""{"id":"1","status":"succeeded"}""")));

        Assert.True(account.IsOrganization);
        Assert.True(account.IsPro);
        Assert.Equal(CheckoutAppearance.Auto, account.Checkout?.Appearance);
        Assert.True(delivery.Succeeded);
        Assert.Equal(PlanName.Free, new Account(Element(Json("""{"id":"acme"}"""))).Plan);
    }

    /// <summary>The values of a class's string constants, in the order they are declared.</summary>
    private static List<string> Values(Type constants)
        => [.. constants.GetFields(BindingFlags.Public | BindingFlags.Static).Where(field => field.IsLiteral).OrderBy(field => field.MetadataToken).Select(field => (string)field.GetRawConstantValue()!)];

    /// <summary>The values of a class's string constants whose documentation, in the XML file built beside the library, ends with "Sensitive.".</summary>
    private static IEnumerable<string> MarkedSensitive(Type constants)
    {
        var documentation = System.Xml.Linq.XDocument.Load(System.IO.Path.ChangeExtension(constants.Assembly.Location, ".xml"));
        var marked = documentation.Descendants("member")
            .Where(member => member.Element("summary")?.Value.Trim().EndsWith("Sensitive.", StringComparison.Ordinal) == true)
            .Select(member => (string)member.Attribute("name")!)
            .ToHashSet(StringComparer.Ordinal);

        return constants.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && marked.Contains($"F:{constants.FullName}.{field.Name}"))
            .Select(field => (string)field.GetRawConstantValue()!);
    }
}
