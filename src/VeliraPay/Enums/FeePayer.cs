namespace VeliraPay;

/// <summary>
/// Who pays VeliraPay's processing fee, as <see cref="Charge.ProcessingFeePaidBy"/>, <see cref="AccountCheckout.ProcessingFeePaidBy"/>,
/// <see cref="PaymentLink.ProcessingFeePaidBy"/> and <see cref="Invoice.ProcessingFeePaidBy"/> give it and the options of charges, payment links,
/// invoices and the account's checkout take it.
/// </summary>
public static class FeePayer
{
    /// <summary>The account: the fee is taken out of what it is paid. The default.</summary>
    public const string Merchant = "merchant";

    /// <summary>The customer: the fee is added on top of the price, so the account is left the whole price before network costs.</summary>
    public const string Customer = "customer";
}
