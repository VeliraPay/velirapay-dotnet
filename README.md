# VeliraPay for .NET

[![Tests](https://github.com/VeliraPay/velirapay-dotnet/actions/workflows/tests.yml/badge.svg)](https://github.com/VeliraPay/velirapay-dotnet/actions/workflows/tests.yml)
[![NuGet](https://img.shields.io/nuget/v/VeliraPay)](https://www.nuget.org/packages/VeliraPay)
[![License](https://img.shields.io/github/license/VeliraPay/velirapay-dotnet)](https://github.com/VeliraPay/velirapay-dotnet/blob/main/LICENSE)

The official .NET library for [VeliraPay](https://velirapay.com), the crypto payment processor. It covers every endpoint of the v1 API, from charges, invoices, payment links, coupons and payouts to webhook endpoints, API keys, members and your account, and verifies the webhooks VeliraPay sends you. It is async throughout, uses `decimal` for every amount, and has no dependencies beyond .NET itself.

- [Requirements](#requirements)
- [Installation](#installation)
- [Charging a customer](#charging-a-customer)
- [Which one to use](#which-one-to-use)
- [Supported coins](#supported-coins)
- [Charges](#charges)
- [Short and late payments](#short-and-late-payments)
- [Refunds](#refunds)
- [Invoices](#invoices)
- [Payment links](#payment-links)
- [Coupons](#coupons)
- [Payouts](#payouts)
- [Payout addresses](#payout-addresses)
- [Events](#events)
- [Verifying webhooks](#verifying-webhooks)
- [Webhook endpoints](#webhook-endpoints)
- [Your account](#your-account)
- [Overview and activity](#overview-and-activity)
- [API keys](#api-keys)
- [Members and invitations](#members-and-invitations)
- [Pro](#pro)
- [What the client covers](#what-the-client-covers)
- [Constants](#constants)
- [Lists and pagination](#lists-and-pagination)
- [Errors](#errors)
- [Retries and idempotency](#retries-and-idempotency)
- [Test mode](#test-mode)
- [Configuration](#configuration)

The full API reference is at [velirapay.com/docs](https://velirapay.com/docs).

## Requirements

.NET 10 or later.

## Installation

```bash
dotnet add package VeliraPay
```

## Charging a customer

Create an API key in the dashboard under **Developers → API keys**. Keep it on your server: anyone holding it can create charges and read your payments.

To charge a customer, create a charge with what you already know about them, and send them to its checkout page:

```csharp
using VeliraPay;

var velirapay = new VeliraPayClient(Environment.GetEnvironmentVariable("VELIRAPAY_API_KEY"));

var charge = await velirapay.Charges.CreateAsync(new ChargeCreateOptions
{
    Amount = 49.90m,
    Currency = Currency.EUR,
    Asset = Asset.BTC,
    Customer = new CustomerOptions { Email = "ada@example.com", Name = "Ada Lovelace" },
    Metadata = new() { ["order_id"] = "1042" },
    SuccessUrl = "https://example.com/orders/1042",
}, new RequestOptions { IdempotencyKey = "order-1042-attempt-1" });

// Save charge.Id with the order, then send the customer to charge.CheckoutUrl, such as with Results.Redirect(charge.CheckoutUrl!).
```

They pay there, and VeliraPay tells your server about it with a [webhook](#verifying-webhooks). The exchange rate is locked when the charge is created, and the customer has 30 minutes to pay. The idempotency key makes the call safe to retry: use a new one for a new attempt, such as a charge replacing one that expired ([Retries and idempotency](#retries-and-idempotency)).

Options are typed classes whose properties are sent under the names the API gives them, in snake_case: `SuccessUrl` goes as `success_url`. Only the properties you set are sent; one you set to `null` is sent as `null`, which clears that field in an update. Objects come back as typed classes, such as `charge.AssetAmount` and `charge.Customer.IpAddress`. Every amount is a `decimal`, read with every place the API wrote, up to the 28 significant digits a `decimal` holds, and sent as a decimal string. An amount written with more digits than that, which no coin on offer comes to, is rounded in the property, and `RawJson` keeps it as it was sent. Trailing zeros are left out, as the API counts every place written: `49.90m * 1.20m` goes as `"59.88"`, not `"59.8800"`. Round an amount to the places a field takes, such as 2 for a price, before sending it. Every time is a `DateTimeOffset`, sent in UTC whatever its offset, and every day a `DateOnly`. `CheckoutUrl` is `string?` because the charges in webhooks leave it out; a charge the API answers with always has one.

## Which one to use

| When | Use | |
| --- | --- | --- |
| You are asking one customer for one payment | A [charge](#charges) | The default. It has one checkout page for that one payment, with the rate locked for 30 minutes. |
| The customer should choose the coin, or pays later | An [invoice](#invoices) | It names the customer by name, email or both, stays open until it is paid unless you give it an expiry, can be itemised, can be emailed and reminded when it has their email, and lets them pick the coin on its page. |
| Many customers pay through the same public page | A [payment link](#payment-links), created once | A product sold again and again, a tip jar, a link on your site. |

Do not create a new payment link for each customer or each order.

A charge needs its coin up front, because its exchange rate, amount and deposit address depend on it. Ask the customer on your own page, and offer them the coins from [`velirapay.Assets.ListAsync()`](#supported-coins).

## Supported coins

`Assets.ListAsync()` gives the coins that can be paid in the key's mode, whether your account takes each, and the lowest price a charge in each can have, in one page:

```csharp
var coins = await velirapay.Assets.ListAsync(new AssetListOptions { Currency = Currency.EUR });

foreach (var coin in coins)
{
    Console.WriteLine($"{coin.Id}: {coin.Name} on {coin.Network}"); // "USDT: Tether USD on Ethereum (ERC-20)"; Id is what a charge's Asset takes
    var accepted = coin.Accepted;                 // whether your account takes it, which needs a payout address for its network
    var minimumAmount = coin.MinimumAmount;       // 10, in the coin, or null when it has no minimum of its own
    var minimumPrice = coin.MinimumPrice;         // 8.71, the lowest price in EUR right now
    var networkSurcharge = coin.NetworkSurcharge; // null, or what a charge in it asks on top of the price, in the coin
}

var currencies = coins.Currencies; // ["USD", "EUR", "GBP", …], the currencies prices can be given in
```

Without `Currency`, prices are in your account's default currency.

No charge, payment link or invoice can ask for less than the lowest price of its currency: 0.50 in USD, EUR, GBP and CHF, 0.70 CAD, 0.80 AUD and 25.00 TRY, below which a payment would be mostly network fees. Some coins start higher: USDT and USDC on Ethereum where the gas of paying one out stays within the limit on network costs, at today's gas price and never above 10 of the token, and Bitcoin, Litecoin, Dogecoin, Bitcoin Cash and Zcash where the payout's own network fee does. `MinimumPrice` is the figure to check for each coin; a coin's own minimum is in the coin, so it moves a little with the market. Below either, `Charges.CreateAsync()` throws a `ValidationException`.

A coin with a `NetworkSurcharge`, such as USDT on Tron (2.50 USDT), asks the customer for that much more than the price, to pay for passing the payment on, so tell them before they choose it. VeliraPay keeps it: it is not part of your payout, and a refund cannot include it. A charge in such a coin counts it in `AssetAmount` and gives it again as `charge.NetworkSurcharge`.

The coins of BNB Chain, Base, Arbitrum One, Polygon and Zcash can only be paid in live mode. A coin is only offered while VeliraPay can also pay it out, so `Asset` holds codes that are not on offer at a given time: `Assets.ListAsync()` and the account's `AcceptedAssets` say which are.

## Charges

A charge is how you ask a customer for a payment, in one coin.

```csharp
// For an amount you set, with whatever you already know.
var charge = await velirapay.Charges.CreateAsync(new ChargeCreateOptions
{
    Amount = 150.00m,
    Currency = Currency.USD,
    Asset = Asset.USDC, // USD Coin on Ethereum
    Description = "Pro plan, 1 year",
    Metadata = new() { ["order_id"] = "1042" },
    Customer = new CustomerOptions { Email = "ada@example.com", Name = "Ada Lovelace" },
    CustomFields = [new CustomFieldOptions { Label = "Company", Value = "Analytical Engines" }], // shown with the charge in the dashboard
    SuccessUrl = "https://example.com/orders/1042",            // a button back once they have paid
    CancelUrl = "https://example.com/cart",                    // a link back from the checkout
    SuccessMessage = "Thank you, your licence is on its way.", // on the page and in the receipt
    // SendEmail = true, // In test mode, use an account member's email.
});

// For one of your payment links: the currency comes from the link, and so does the price when it is fixed.
var linked = await velirapay.Charges.CreateAsync(new ChargeCreateOptions { PaymentLink = "p4n8r2t6y1ua", Asset = Asset.ETH });

// With one of your coupons: FiatAmount is the lower price, and DiscountAmount what the coupon took off.
var discounted = await velirapay.Charges.CreateAsync(new ChargeCreateOptions
{
    PaymentLink = "p4n8r2t6y1ua",
    Asset = Asset.ETH,
    Coupon = "SPRING10",
    Customer = new CustomerOptions { Email = "ada@example.com" }, // required for a once-per-customer coupon
});
var discount = discounted.DiscountAmount; // 15.00

var retrieved = await velirapay.Charges.RetrieveAsync("k3v9x2m7q8wz");
var isPaid = retrieved.IsPaid;          // also IsPending, IsUnderpaid, IsExpired, IsCanceled and IsOpen
var toSend = retrieved.AssetAmount;     // 0.0025, what the customer has to send
var received = retrieved.ReceivedAmount; // what arrived so far
var transfers = retrieved.Transactions;  // each with its Txid, Amount, Confirmations and ExplorerUrl

var paid = await velirapay.Charges.ListAsync(new ChargeListOptions { Status = ChargeStatus.Paid });
var hers = await velirapay.Charges.ListAsync(new ChargeListOptions
{
    Search = "ada@example.com", // part of a code, email, name or description, or exactly an address, a transaction hash or an IP address
    Asset = Asset.BTC,
    CreatedFrom = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero),
});

// Optional actions on a pending charge. Use an account member's email in test mode.
// await velirapay.Charges.SendAsync("k3v9x2m7q8wz");

// Only while the charge is pending and no transfer to it has been seen.
// await velirapay.Charges.CancelAsync("k3v9x2m7q8wz");
```

`SendAsync()` needs a customer email and only works while the charge is pending, or it throws a `ConflictException`. Creating a charge with `SendEmail` but no customer email throws a `ValidationException` and creates nothing. A charge can be emailed once every 10 minutes, and the accounts of one owner can send 100 emails to customers an hour between them, 10 until one of them has been paid in live mode: charges, invoices and refund notices together. Past either, a `RateLimitException` says how long to wait. In test mode, emails only go to members of your account.

If `PaymentRequestQueued` is `false`, the charge was created but the queue rejected the payment email. Share the checkout URL or retry `SendAsync()` with the same charge ID. Queue acceptance does not confirm inbox delivery.

`Metadata` holds up to 20 keys of at most 40 characters each. Values are strings of at most 500 characters, numbers, booleans or `null`.

The accounts of one owner can create 300 charges in each mode within 30 minutes, through the API, the MCP server and the dashboard together, and 30 until one of them has been paid in live mode; paid live charges do not count, and payments customers start on the hosted checkout are not counted. Past that, `CreateAsync()` throws a `RateLimitException` whose `RetryAfter` says how long to wait.

`charge.ProcessingTerms` holds what was fixed when the charge was quoted: `Percent`, the processing fee in percent of what it takes in (such as `1.75`), and `MaxForwardingPercent`, the most that passing a managed payment on to your payout address may cost, in percent of your share (`10`). It is `null` for older charges and for VeliraPay's own billing.

### Who pays the processing fee

The processing fee comes out of what you are paid, unless you have the customer pay it on top of the price. Pass `ProcessingFeePaidBy = FeePayer.Customer`, or set it on a payment link, an invoice or the account's checkout (`AccountCheckoutOptions.ProcessingFeePaidBy`):

```csharp
var charge = await velirapay.Charges.CreateAsync(new ChargeCreateOptions
{
    Amount = 150.00m,
    Currency = Currency.USD,
    Asset = Asset.BTC,
    ProcessingFeePaidBy = FeePayer.Customer, // left out or null, the payment link's choice or else the account's applies
});

var fee = charge.ProcessingSurcharge; // in the coin, counted in AssetAmount; null while you pay the fee
var price = charge.FiatAmount;        // 150.00, your price either way
```

The charge then gives the fee as `ProcessingSurcharge`, worked out from the rate in `ProcessingTerms` so that what is left once the fee is taken is the whole price, and `FiatAmount` stays your price. `charge.ProcessingFeePaidBy` says who pays on each charge, `FeePayer.Merchant` or `FeePayer.Customer`, fixed when it was made: its own choice, or else its payment link's or invoice's, or else the account's. A payload that leaves it out, such as the made-up charge of a test delivery, reads as `FeePayer.Merchant` with a `null` `ProcessingSurcharge`. Like the network surcharge, a processing fee the customer paid is never refundable.

### Customer details

`charge.Customer` holds what is known about who pays, to help you spot fraud before you ship anything. When the customer starts the payment on the hosted checkout, VeliraPay records the IP address and browser they did it from. A charge you create from your server comes from your server rather than the customer, so give what you know:

```csharp
var charge = await velirapay.Charges.CreateAsync(new ChargeCreateOptions
{
    Amount = 150.00m,
    Currency = Currency.USD,
    Asset = Asset.BTC,
    Customer = new CustomerOptions
    {
        Email = "ada@example.com",
        Name = "Ada Lovelace",
        IpAddress = "203.0.113.7",     // the customer's own address, such as HttpContext.Connection.RemoteIpAddress
        UserAgent = "Mozilla/5.0 (…)", // their browser's, such as Request.Headers.UserAgent
        Reference = "cus_1042",        // your own id for the customer
        Phone = "+44 20 7946 0958",
        Country = "GB",                // ISO 3166 two-letter code
        BusinessName = "Analytical Engines Ltd",
        TaxId = "DE123456789",         // read back upper case without separators
        Address = new AddressOptions { Line1 = "12 St James's Square", City = "London", PostalCode = "SW1Y 4JH", Country = "GB" }, // Country is required with any other part
        Metadata = new() { ["orders"] = 7 }, // the same limits as the charge's metadata
    },
});

var country = charge.Customer.Country; // "GB"; also Email, Name, BusinessName, TaxId, Address (null when none was given), IpAddress, IpCountry, IpAsn, IpNetwork, UserAgent, Reference, Phone and Metadata
```

Every field is optional. The older `CustomerEmail` property still works.

The customer also comes back with what VeliraPay works out from the IP address, which you cannot give: `IpCountry`, the country the hosted checkout placed it in, as an ISO 3166 two-letter code or `"T1"` for Tor (`null` for a charge created through the API), and `IpAsn` and `IpNetwork`, the number of the network it belongs to and who runs it, such as `24940` and `"Hetzner Online GmbH"`. `IpAsn` is an `int?`, so a number above 2,147,483,647, which only private networks use, reads as `null` and `RawJson` has it. A customer on a hosting company's network is often a bot or someone hiding behind a server, and a country that differs from the one they gave is worth a second look.

## Short and late payments

A charge is `underpaid` when less than is due arrived. The customer can still top it up until its rate lock ends, and a transfer that reaches it after that, or reaches a charge that expired or was canceled, is a late payment. Both wait for you: accept what arrived as payment, or send it back and record the refund.

```csharp
// Settle an underpaid charge, or a late payment on an expired or canceled one, as paid for what arrived and confirmed.
var accepted = await velirapay.Charges.AcceptAsync("k3v9x2m7q8wz");

// Record a refund you sent from your own wallet. VeliraPay sends nothing itself.
var refunded = await velirapay.Charges.RecordRefundAsync("k3v9x2m7q8wz", new RefundOptions
{
    Amount = 0.0005m,       // in the charge's coin
    Txid = "7d1c5e9a…",     // the transaction that carried it
    Reason = "Returned item",
});

var refunds = refunded.Refunds; // each with its Amount, Txid, Reason, ExplorerUrl and credit note; RefundedAmount adds them up
```

`AcceptAsync()` throws a `ConflictException` for any other charge, and for an underpaid one while a payment to it is still confirming. A refund of an underpaid charge or a late payment needs it accepted first, and neither the network surcharge nor a processing fee the customer paid is ever refundable: `RecordRefundAsync()` throws a `ValidationException` otherwise. To have VeliraPay ask the customer for the address and follow the transfer, [start the refund](#refunds) instead.

Each arrives as the `charge.late_payment` webhook: a transfer to an expired or canceled charge as soon as it is seen, and a late top-up to an underpaid charge once it has confirmed. A transfer on top of a charge already paid sends `charge.late_payment` too, but is counted automatically and waits for nothing.

TRX and USDT on Tron (`Asset.USDT_TRON`) share deposit addresses. When a charge in one of them expired or was canceled with nothing of its own coin while the other arrived, VeliraPay quotes it again in the coin that arrived: `Asset`, `AssetAmount`, `ExchangeRate` and `NetworkSurcharge` then describe that coin, `FiatAmount` stays the same, and `charge.SwitchedFrom` keeps the first quote, with its `Asset`, `AssetAmount`, `ExchangeRate` and `SwitchedAt`. The transfer then waits as a late payment, and once you accept it `charge.paid` follows in the new coin. A charge is quoted again at most once, and `SwitchedFrom` is `null` for every other charge, so read the coin from each charge or webhook rather than remembering the one you created it with.

## Refunds

A refund goes from your own wallet, since a payment forwarded to you cannot be pulled back. Start one, and VeliraPay asks the customer for the address, watches it for your transfer and records the refund, with a credit note, once the transfer has its confirmations:

```csharp
var refund = await velirapay.Charges.StartRefundAsync("k3v9x2m7q8wz", new RefundRequestCreateOptions
{
    Amount = 0.0005m, // in the charge's coin, set aside at once
    Reason = "Returned item",
    // Address = "bc1q…", when the customer already gave you one
}, new RequestOptions { IdempotencyKey = "refund-1042-1" });

var link = refund.AddressUrl; // emailed to the charge's customer email; send it yourself when there is none

// Once the customer gave the address, refund.Status is RefundRequestStatus.AwaitingTransfer: send refund.Amount to refund.Address.
// Giving the hash looks at the chain straight away, rather than waiting for the next look.
var confirming = await velirapay.Charges.MarkRefundSentAsync("k3v9x2m7q8wz", refund.Id, new RefundSentOptions { Txid = "7d1c5e9a…" });

// Or record it on your word, for a transfer the chain is not seen to carry, such as one in Monero.
var recorded = await velirapay.Charges.CompleteRefundAsync("k3v9x2m7q8wz", refund.Id, new RefundCompleteOptions { Txid = "7d1c5e9a…" });
var creditNote = recorded.Refund?.CreditNoteUrl; // with its Number ("CN-0001") and FiatAmount

await velirapay.Charges.SetRefundAddressAsync("k3v9x2m7q8wz", refund.Id, new RefundAddressOptions { Address = "bc1q…" }); // one they gave you some other way
await velirapay.Charges.ResendRefundLinkAsync("k3v9x2m7q8wz", refund.Id); // email the link again
await velirapay.Charges.CancelRefundAsync("k3v9x2m7q8wz", refund.Id);     // frees what it set aside

var started = await velirapay.Charges.RefundRequestsAsync("k3v9x2m7q8wz"); // newest first
var again = await velirapay.Charges.RetrieveRefundRequestAsync("k3v9x2m7q8wz", refund.Id);
```

A refund request moves from `RefundRequestStatus.AwaitingAddress` through `AwaitingTransfer` and `Confirming`, which `IsOpen` covers and during which what it set aside cannot be refunded twice, to `Refunded`, with the refund in `Refund` and `IsRefunded` true. It ends `Canceled` when you stop it and `Expired` when the customer never gave the address before the link lapsed. `Txid` is the hash you gave, and `DetectedTxid`, `DetectedAmount` and `Confirmations` say what the chain shows at the address. Until you give a hash, a transfer that fits the refund is only shown, as `DetectedTxid`, since others may pay that address too: pass it to `MarkRefundSentAsync()` to say it is yours, and the refund is recorded once it has its confirmations. The refund's `ConfirmedOnChainAt` is when the chain showed it landing, and `null` for one recorded on your word.

The amount can be no more than what is left to refund: what the charge took in, less its network surcharge, the processing fee the customer paid on it, earlier refunds and what other open refund requests set aside, and nothing while it is underpaid or holds a late payment, or `StartRefundAsync()` throws a `ValidationException`. The calls that take an address throw one too for an address on another network or mode, a deposit address or one on the sanctions list, and those that take a hash for one that already stands for a payment, a payout or another refund. A refund no longer at the step a call is for throws a `ConflictException`: `SetRefundAddressAsync()` once it has its address, `MarkRefundSentAsync()` unless it waits for your transfer or is confirming, `ResendRefundLinkAsync()` unless it waits for the address or when the email could not go, and `CompleteRefundAsync()` and `CancelRefundAsync()` once it is no longer open. They all need `charges:refund`, which full access includes. Watching for the transfer is best effort, so `CompleteRefundAsync()` is always there to record it yourself.

## Invoices

An invoice is a bill with a hosted page, where the customer pays in the coin of their choice. Use it for a bill to pay later, or when the customer should choose the coin.

```csharp
var invoice = await velirapay.Invoices.CreateAsync(new InvoiceCreateOptions
{
    CustomerName = "Grace Hopper",
    CustomerEmail = "grace@example.com",
    Currency = Currency.USD,
    Items =
    [
        new InvoiceItemOptions { Description = "Consulting", Quantity = 10, UnitAmount = 100.00m },
        new InvoiceItemOptions { Description = "Hosting", Quantity = 1, UnitAmount = 250.00m },
    ],
    DueAt = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)),
    ExpiresAt = DateTimeOffset.UtcNow.AddDays(30), // no new payment can start after this
    SuccessUrl = "https://example.com/orders/1042",
    SuccessMessage = "Thank you, your receipt is on its way.", // on the page and in the receipt
    // SendEmail = true, // In test mode, use an account member's email.
});

var number = invoice.Number;  // "INV-0042"
var page = invoice.HostedUrl; // where the customer pays

// Optional actions on an open invoice. Choose one.
// await velirapay.Invoices.SendAsync(invoice.Id);
// await velirapay.Invoices.VoidAsync(invoice.Id);

var overdue = await velirapay.Invoices.ListAsync(new InvoiceListOptions { Overdue = true });
var hers = await velirapay.Invoices.ListAsync(new InvoiceListOptions { Search = "grace@example.com" });
```

Give `Amount` instead of `Items` to bill a single total. Invoices do not take coupons. `invoice.Charges` lists all charges for the invoice, including earlier quotes. The same coin can appear more than once.

`ProcessingFeePaidBy` says who pays the processing fee once the customer picks a coin: `FeePayer.Customer` adds it on top of the total, which each charge gives as its `ProcessingSurcharge`. Left out, `invoice.ProcessingFeePaidBy` is `null` and the account's default applies as it is when the customer pays.

An itemised invoice can carry tax and a discount. Each line takes a `TaxRate` in percent, added on top of its price after any discount, and the invoice either `DiscountPercent` or `DiscountAmount`, taken off the items before tax:

```csharp
var taxed = await velirapay.Invoices.CreateAsync(new InvoiceCreateOptions
{
    CustomerEmail = "grace@example.com",
    Currency = Currency.EUR,
    Items =
    [
        new InvoiceItemOptions { Description = "Consulting", Quantity = 10, UnitAmount = 100.00m, TaxRate = 20m },
        new InvoiceItemOptions { Description = "Hosting", Quantity = 1, UnitAmount = 250.00m },
    ],
    DiscountPercent = 10m, // or DiscountAmount = 50.00m, in the invoice's currency
});

var total = taxed.Amount; // 1305.00: Subtotal 1250.00, less Discount 125.00, plus Tax 180.00
```

The invoice reads them back as `Subtotal`, `Discount`, `DiscountPercent` and `Tax`, and each item as `TaxRate`, all `null` for an invoice or a line without them. `Amount` is what the customer is charged. A discount needs `Items`, and giving both kinds throws a `ValidationException`. The API ignored `tax_rate`, `discount_percent` and `discount_amount` before 26 November 2026, so code that already sent them through `AddExtraParam()` now bills a different total.

An invoice names its customer by `CustomerName`, `CustomerEmail` or both. A name alone is enough, such as the buyer's username on your site (`CustomerName = "buyer_1042"`); leaving out both throws a `ValidationException`, whose `FirstError("customer_name")` says so, and creates nothing. `invoice.CustomerName` is `null` when only an email was given, and `invoice.CustomerEmail` when only a name was. Only an invoice with an email can be emailed: `CreateAsync()` with `SendEmail` but no `CustomerEmail` throws a `ValidationException` and creates nothing, and `SendAsync()` on an invoice without one throws a `ValidationException` too. `SuccessMessage` is what the customer is told once they have paid, in place of your account's own message.

An invoice stays open until it is paid or voided, unless you give it `ExpiresAt`. From then on no new payment can start, though one the customer already started can still be finished in its coin, and an invoice still unpaid once nothing is under way is voided on its own, with `invoice.voided`. `SendAsync()` on an invoice that has expired or is no longer open throws a `ConflictException`. `invoice.ExpiresAt` reads it back, `null` when the invoice has none.

VeliraPay can accept an email request while the queue is unavailable and retry it automatically. `invoice.SentAt` stays `null` until the first non-reminder email enters the queue. A reminder also triggers `invoice.sent` but leaves that timestamp unchanged. While a retry is pending, another send returns HTTP 429 with `Retry-After`. Check the invoice's email status in the dashboard before resending.

An invoice can be emailed once every 10 minutes, and its emails count towards the hourly limit under [Charges](#charges); past either, `SendAsync()` throws a `RateLimitException`, and `CreateAsync()` with `SendEmail` throws it and creates nothing. In test mode, invoices are only emailed to members of your account, and anyone else is refused with a `ValidationException`.

## Payment links

A payment link is one reusable public checkout page, for a fixed price or one the customer chooses, opened by many customers who each pick their own coin. Create it once and share it. To charge one customer, [create a charge](#charges) instead.

```csharp
var link = await velirapay.PaymentLinks.CreateAsync(new PaymentLinkCreateOptions
{
    Title = "Pro plan",
    PricingType = PricingType.Fixed,
    Amount = 150.00m,
    Currency = Currency.EUR,
    AcceptedAssets = [Asset.BTC, Asset.ETH, Asset.USDC], // null takes every coin the account takes
    SuccessUrl = "https://example.com/thanks",
    CustomFields =
    [
        new CheckoutQuestionOptions { Label = "Company" }, // short text, optional
        new CheckoutQuestionOptions { Label = "Seats", Type = QuestionType.Number, Required = true, Min = "1", Max = "50" },
        new CheckoutQuestionOptions { Label = "Billing", Type = QuestionType.Select, Options = ["Monthly", "Yearly"] },
    ],
});

var url = link.CheckoutUrl; // https://velirapay.com/pay/…

var tipJar = await velirapay.PaymentLinks.CreateAsync(new PaymentLinkCreateOptions
{
    Title = "Tip jar",
    PricingType = PricingType.Open,
    Currency = Currency.USD,
    SuggestedAmounts = [5.00m, 10.00m, 25.00m],
    MinAmount = 1.00m,
});

await velirapay.PaymentLinks.UpdateAsync(link.Id, new PaymentLinkUpdateOptions { Title = "Pro plan (yearly)" });
await velirapay.PaymentLinks.ArchiveAsync(link.Id); // stops taking payments
await velirapay.PaymentLinks.RestoreAsync(link.Id);

var active = await velirapay.PaymentLinks.ListAsync(new PaymentLinkListOptions { Status = PaymentLinkStatus.Active, Search = "Pro plan" }); // Search looks in titles
```

A link asks up to ten questions. Each needs only its `Label`; `Type` is one of the `QuestionType` values (short or long text, number, email, phone, link, date, dropdown, checkbox or country) and is short text when left out. A question can also have a `Placeholder`, a `Help` line, a dropdown's `Options`, bounds as strings in `Min` and `Max` (lengths for text, values for a number, `YYYY-MM-DD` for a date) and, for short text, a regular expression in `Pattern` that the whole answer has to match, with `PatternHint` shown when it does not. `link.CustomFields` reads every setting back as `CheckoutQuestion`s, `null` where a question does not use it. The answers land on the charge as `charge.CustomFields`, each a `CustomFieldAnswer` with its `Label`, its `Value`, always a string (a ticked checkbox is `"yes"`, a phone number E.164, a country its two-letter code), and the question's `Type`.

`ProcessingFeePaidBy` says who pays the processing fee on the link's payments, `FeePayer.Merchant` or `FeePayer.Customer`, which adds it on top of the price. `null`, the default, follows the account's default as it is when each customer pays, and `UpdateAsync()` with `ProcessingFeePaidBy = null` sets a link back to it.

## Coupons

A coupon takes a percentage or a fixed amount off a payment. Customers type its code on the hosted checkout of a payment link, you add it to the link's URL so it is already applied (`https://velirapay.com/pay/p4n8r2t6y1ua?coupon=SPRING10`), or you give it as `Coupon` when you [create a charge](#charges).

```csharp
var coupon = await velirapay.Coupons.CreateAsync(new CouponCreateOptions
{
    Code = "SPRING10",                  // 3 to 32 letters, digits, dashes or underscores, stored in capitals
    PercentOff = 10m,                   // or AmountOff = 5.00m with a Currency
    MaxRedemptions = 100,               // an open charge holds a use until it is paid, expires or is canceled
    OncePerCustomer = true,             // the customer's email is then required to use it
    PaymentLinks = ["p4n8r2t6y1ua"],    // empty for every link, and charges made without one
    ExpiresAt = DateTimeOffset.UtcNow.AddDays(30),
});

var code = coupon.Id;              // "SPRING10": the code is the id, and is matched in any case
var redeemed = coupon.TimesRedeemed; // how many paid charges used it

await velirapay.Coupons.UpdateAsync("SPRING10", new CouponUpdateOptions { Active = false }); // pause it
await velirapay.Coupons.DeleteAsync("SPRING10"); // charges that used it keep its code and their discount

var found = await velirapay.Coupons.ListAsync(new CouponListOptions { Search = "spring" });
```

`Currency` is required with `AmountOff` or `MinAmount`, and the coupon then only works on payments in that currency. A coupon cannot take a payment under the lowest price of its currency. Once a coupon exists, its code, discount, currency and minimum amount cannot change: `UpdateAsync()` takes `MaxRedemptions`, `OncePerCustomer`, `PaymentLinks` (which replaces the whole list), `Active` and `ExpiresAt`.

A coupon that cannot be used makes `Charges.CreateAsync()` throw a `ValidationException` on `coupon` saying why: it does not exist in this mode, is paused, has expired, is limited to other links, is for another currency, needs a higher price, would leave less than the lowest price to pay or is used up, or it is once per customer and the charge has no customer email or that customer already used it.

## Payouts

Every paid charge has one payout: what came in, what was kept, what you are owed, what actually landed and the transaction that carried it. These only read: payouts go out on their own, and nothing here can raise, redirect or reverse one.

```csharp
var payout = await velirapay.Payouts.RetrieveAsync("k3v9x2m7q8wz"); // by the charge's id; a NotFoundException until it is paid

var sent = payout.IsSent;          // confirmed: the money is in your wallet
var gross = payout.GrossAmount;    // what the customer paid
var fee = payout.FeeAmount;        // what was kept
var net = payout.NetAmount;        // what you are owed, before the chain's own fee
var networkFee = payout.NetworkFee; // what the chain charged
var landed = payout.SentAmount;    // what therefore reached you
var txid = payout.PayoutTxid;      // the transaction, and payout.ExplorerUrl its page on a block explorer
var error = payout.LastError;      // why the last try did not work, or why it is held

var failed = await velirapay.Payouts.ListAsync(new PayoutListOptions { Status = PayoutStatus.Failed });
var tether = await velirapay.Payouts.ListAsync(new PayoutListOptions { Asset = Asset.USDT, Search = "0x9a4f" }); // a charge id or a transaction hash

foreach (var coin in await velirapay.Payouts.SummaryAsync())
{
    Console.WriteLine($"{coin.Asset}: {coin.PaidOutAmount} paid out, {coin.InFlightAmount} on its way, {coin.OwedAmount} owed");
    var waiting = coin.WaitingForAddress; // how many payouts wait for you to give an address
}
```

Your share pays the network costs of forwarding it. Where their exact amount is unknown when a payout goes out, for ETH and TRX, and BNB, POL and ETH on Base and Arbitrum One when a payment was not received at a forwarder, an estimate is set aside from your share first, and `payout.MerchantNetworkReserve` says what became of it, in the payout's coin: `Reserved` is what was set aside, `PayoutCost` what forwarding cost, `SweepBudget` and `SweepCost` what was allowed for and spent sweeping VeliraPay's fee to its cold wallet afterwards, `SweepAvailable` what is left of that budget, `Held` what is still held for you, and `Residual` what was not used once every cost is known. `PayoutCost`, `SweepCost` and `Residual` are `null` until known. The residual is not sent back: VeliraPay keeps it as part of the payout's network cost, as the [settlement terms](https://velirapay.com/docs/settlement) say. `MerchantNetworkReserve` is `null` for any payout with no recorded reserve: older charges, payouts not sent yet, coins paid out through forwarders (USDT and USDC, and BNB, POL and ETH on Base and Arbitrum One received at one, as new charges in them are), and every other coin.

## Payout addresses

Payouts go to the address you keep for each network family, one per family and mode: `bitcoin`, `evm` for Ethereum and its tokens, `bsc` for BNB Chain, `tron` and so on, with constants in `AddressNetwork`.

```csharp
foreach (var address in await velirapay.PayoutAddresses.ListAsync()) // needs payout_addresses:read
{
    Console.WriteLine($"{address.Network}: {address.Address ?? "none, so its coins' payouts wait"} ({string.Join(", ", address.Assets)})");
}

await velirapay.PayoutAddresses.UpdateAsync(AddressNetwork.Bitcoin, new PayoutAddressUpdateOptions { Address = "bc1q…" });
await velirapay.PayoutAddresses.DeleteAsync(AddressNetwork.Bitcoin);
```

`ListAsync()` has one entry per network with coins on offer in the key's mode, and only those can be set or removed: any other network is a `NotFoundException`. The networks of BNB Chain, Base, Arbitrum One, Polygon and Zcash are only on offer in live mode. A `zcash` address is a transparent one, `t1…` or `t3…`, or the `tex1…` an exchange gives; shielded and unified addresses (`z…`, `u1…`) are refused. Changing an address needs the sensitive `payout_addresses:write` permission and an owner switching on "Let API keys and AI apps change payout addresses" under Payment settings, which `Account.ApiPayoutAddressChanges` reports; until then the API answers with a `PermissionException`. Owners and admins are emailed about every change, and payouts to a new address wait 48 hours once the account has been paid out (`PayoutsHeldUntil`).

## Events

Every change to a charge or an invoice is recorded as an event, such as `charge.paid` or `invoice.viewed`. Webhooks carry the same events.

```csharp
var events = await velirapay.Events.ListAsync(new EventListOptions { Charge = "k3v9x2m7q8wz" });
var detected = await velirapay.Events.ListAsync(new EventListOptions { Type = EventType.ChargePaymentDetected });

var paidEvent = await velirapay.Events.RetrieveAsync("9b1f7a3e-2c4d-4e8f-a6b0-1d2c3e4f5a6b");
var isPaid = paidEvent.Is(EventType.ChargePaid);
var details = paidEvent.Details; // what was recorded, such as the amount and txid of a payment or a refund
var paidCharge = paidEvent.Charge; // the charge as it stood when the event happened, without its timeline
```

## Verifying webhooks

Add an endpoint in the dashboard under **Developers → Webhooks**, or [with the API](#webhook-endpoints), and keep its signing secret (`whsec_…`). Each delivery is a `POST` with a JSON body and the headers `X-VeliraPay-Signature` (`t={timestamp},v1={signature}`), `X-VeliraPay-Event` (the event type) and `X-VeliraPay-Delivery` (the delivery's id). `Webhook.ConstructEventAsync()` reads a delivery's body, checks its signature and parses it. Give it the **raw** body: a body parsed and written out again no longer matches its signature. In an ASP.NET Core minimal API:

```csharp
using VeliraPay;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var webhookSecret = Environment.GetEnvironmentVariable("VELIRAPAY_WEBHOOK_SECRET");
if (string.IsNullOrWhiteSpace(webhookSecret))
{
    throw new InvalidOperationException("Set VELIRAPAY_WEBHOOK_SECRET.");
}

app.MapPost("/webhooks/velirapay", async (HttpRequest request) =>
{
    WebhookEvent webhookEvent;

    try
    {
        webhookEvent = await Webhook.ConstructEventAsync(request.Body, request.Headers[Webhook.SignatureHeader], webhookSecret, cancellationToken: request.HttpContext.RequestAborted);
    }
    catch (SignatureVerificationException)
    {
        return Results.BadRequest();
    }
    catch (InvalidArgumentException)
    {
        return Results.BadRequest();
    }

    // Sent when the endpoint is added or moved: it receives nothing else until it answers.
    if (webhookEvent.IsVerification)
    {
        var challenge = webhookEvent.ChallengeResponse();
        return challenge is null ? Results.BadRequest() : Results.Text(challenge, "application/json");
    }

    // Dashboard samples and test-mode payments must not fulfil live orders.
    if (webhookEvent.Test || !webhookEvent.IsLiveMode)
    {
        return Results.Ok();
    }

    // The same event can arrive more than once: remember this key, and skip the events you have handled.
    var key = webhookEvent.EventId ?? webhookEvent.Id;

    // Charges made on a payment link, in the dashboard or for an invoice carry no order_id of yours.
    if (webhookEvent.Is(EventType.ChargePaid) && webhookEvent.Charge is { } charge && charge.Metadata.TryGetValue("order_id", out var orderId))
    {
        var orderNumber = orderId.ToString();
        if (charge.AcceptedAt is not null)
        {
            // You accepted a short or late payment as paid, perhaps only to refund it: hold the order for a person to decide.
        }
        else
        {
            // Fulfil the order.
        }
    }

    return Results.StatusCode(503);
});

app.Run();
```

Set `VELIRAPAY_WEBHOOK_SECRET` in the receiver process. The example answers challenges and skips dashboard samples and test-mode events, but returns 503 for live events until you add durable handling. Check the expected charge, amount and currency and safely store the event with its deduplication key before replacing that response with a 2xx. Before fulfilling, also make sure the charge is the one you saved for the order and that its `AcceptedAt` is null. When it is set, you accepted a short or late payment as paid, perhaps only to refund it, so hold the order for a person to decide. A delivery first made before 25 November 2026 may have no such field, which `AcceptedAt` reads as null too, so read the charge from the API when `webhookEvent.CreatedAt` is earlier than that. Use a separate test-order path when testing your integration.

Where you already hold the body, `Webhook.ConstructEvent(payload, signatureHeader, secret)` takes it as a `string` or as bytes.

Some things to know:

- **Answer the verification challenge.** When an endpoint is added, or its URL changes, VeliraPay sends it a signed `webhook.verification` delivery and sends it nothing else until it answers with HTTP 200 and the challenge, as `ChallengeResponse()` gives it. Endpoint URLs must use `https://`.
- **Read metadata defensively.** `charge.Metadata` holds only what was given when the charge was created: a charge made on a payment link, in the dashboard or to pay an invoice has none of your keys, and a value can be a number or a boolean rather than a string. Use `TryGetValue`, and `ToString()` rather than `GetString()`, which throws on a number. A delivery that throws answers 500 and is sent again for three days.
- **Test mode has its own endpoints.** `webhookEvent.Mode` is `"test"` or `"live"` according to the endpoint. The dashboard's "Send test event" and `WebhookEndpoints.TestAsync()` send a sample `charge.paid` with `webhookEvent.Test` set to `true` and no `EventId`. On a live endpoint, `Mode` stays `"live"` but `IsLiveMode` is `false` for the sample. Check both `Test` and `IsLiveMode` before shipping anything.
- **A second signature for a day after a rotation.** For a day after you rotate the signing secret, the `X-VeliraPay-Signature` header carries a `v1` made with the old secret too, so a receiver that still has the old one keeps working. Rotate more than once in a day and each replaced secret keeps signing until its own day is over. `ConstructEvent()` accepts a delivery whichever `v1` matches.
- **Signatures expire.** A signature more than 5 minutes from the current time is rejected, which stops an intercepted delivery from being replayed. Change the limit with the `tolerance` argument; `TimeSpan.Zero` turns the age check off.
- **Answer quickly.** A delivery counts as delivered when your endpoint answers with a 2xx status within 15 seconds, so queue slow work. Redirects are not followed, so a 3xx counts as a failure: give the endpoint's final URL.
- **VeliraPay makes up to 14 attempts per delivery.** After the first attempt, retries follow in 1 minute, 5 minutes, 30 minutes, 1 hour, 2 hours, 4 hours and 8 hours, then every 10 hours. A test event gets one attempt, even on a paused endpoint.
- **VeliraPay pauses an endpoint after 15 failed deliveries since its last success.** Test failures, skipped deliveries while paused and failures on VeliraPay's side don't count. Owners and admins get failure alerts at most once a day per endpoint and an extra alert when the endpoint is paused. Once you resume it, use `WebhookEndpoints.RetryDeliveryAsync()` to retry a delivery from the 30-day log. Each manual retry starts a new round of attempts with the same delivery ID.
- **Skip duplicates by event.** A retried delivery keeps its id (`webhookEvent.Id`, the `X-VeliraPay-Delivery` header), but each endpoint gets its own copy of an event under its own id. `webhookEvent.EventId` is the same on every copy, and is the event's id in the events API, so `EventId ?? Id` is the key to remember.
- **Fulfil once.** A paid invoice sends both `charge.paid`, for the charge that paid it, and `invoice.paid`. Fulfil on one of them. Before fulfilling on either, check `AcceptedAt` on the charge that paid, `webhookEvent.Charge` or the paid entry of `webhookEvent.Invoice.Charges`. When it is set, you accepted a short or late payment as paid, perhaps only to refund it, so hold the order for a person to decide.
- **Deliveries can arrive out of order.** When the order matters, fetch the current state with `velirapay.Charges.RetrieveAsync(webhookEvent.Charge!.Id)`.
- **Read the coin from each delivery.** A charge in TRX or USDT on Tron can be quoted again in the other coin once, so its `Asset` and amounts can differ from those it was created with; `charge.SwitchedFrom` then keeps the first quote ([Short and late payments](#short-and-late-payments)).

`charge.payment_detected` arrives as soon as a transfer is seen, before it is confirmed: tell the customer, but do not fulfil. It and `charge.late_payment` carry that transfer as `webhookEvent.Transaction` ([Short and late payments](#short-and-late-payments)). `payout.sent` arrives when your share of a paid charge has been broadcast, and `payout.confirmed` when the chain has confirmed it; both carry the charge, and the payout as `webhookEvent.Payout`, the same object `Payouts.RetrieveAsync()` answers with. Book the money on `payout.confirmed`: a broadcast payout can still fail and go out again, so `payout.sent` can arrive more than once for a charge.

The charge in a delivery is not quite the one the API answers with, and neither is the invoice in an older delivery:

- A charge's coin amounts and exchange rate, those of `SwitchedFrom` included, carry all 18 decimal places (`0.002500000000000000` rather than `0.0025`); as `decimal` values they compare equal.
- A charge has no `Timeline`, `Refunds`, `CheckoutUrl` or `ReceiptUrl`. Its payment link and invoice come with their title and number, as `charge.PaymentLinkTitle` and `charge.InvoiceNumber`, which the API's own answers leave out.
- An invoice carries every field the API's does. A delivery queued before `Overdue`, `DocumentUrl`, `SuccessUrl`, `CancelUrl`, `ExpiresAt` and `SuccessMessage` were added to them still leaves those out when it is sent again, and they read as `null`.
- `charge.refunded` carries no refund. Read it from the event, with `(await velirapay.Events.RetrieveAsync(webhookEvent.EventId!)).Details`, which holds its `amount`, and `txid` and `reason` when you gave them.

To test your handler, sign a payload yourself: `Webhook.GenerateSignatureHeader(payload, "whsec_test")` gives the header VeliraPay would send.

## Webhook endpoints

List them to see from your code why deliveries are not arriving:

```csharp
foreach (var endpoint in await velirapay.WebhookEndpoints.ListAsync())
{
    Console.WriteLine($"{endpoint.Url}: {(endpoint.IsReceiving ? "receiving" : "not receiving")}, {endpoint.FailedDeliveriesCount} of {endpoint.DeliveriesCount} failed in 30 days");
}

var failures = await velirapay.WebhookEndpoints.DeliveriesAsync("12", new WebhookDeliveryListOptions { Status = WebhookDeliveryStatus.Failed });

// One delivery with every attempt to send it, the latest first.
var delivery = await velirapay.WebhookEndpoints.RetrieveDeliveryAsync("12", failures[0].Id);

foreach (var attempt in delivery.AttemptLog)
{
    Console.WriteLine($"{attempt.Attempt}: {attempt.ResponseStatus?.ToString() ?? attempt.Error} after {attempt.DurationMs} ms");
}

var body = delivery.Payload; // the JSON body it carried, or null for a key without events:read
```

A key with the sensitive `webhook_endpoints:write` permission can also add and change them, up to 10 per mode and 3 on one host. A new endpoint is sent its verification challenge at once, and the answer that adds it, or rotates its secret, is the only one that carries the signing secret:

```csharp
var endpoint = await velirapay.WebhookEndpoints.CreateAsync(new WebhookEndpointCreateOptions
{
    Url = "https://example.com/webhooks/velirapay",
    Events = [EventType.ChargePaid, EventType.InvoicePaid],
});

var secret = endpoint.Secret;                 // "whsec_…": store it now, as it is never shown again
var whyNotVerified = endpoint.VerificationError; // null once the endpoint answered the challenge

await velirapay.WebhookEndpoints.UpdateAsync(endpoint.Id, new WebhookEndpointUpdateOptions { Active = false });
await velirapay.WebhookEndpoints.VerifyAsync(endpoint.Id); // send the challenge again
await velirapay.WebhookEndpoints.TestAsync(endpoint.Id);   // a sample charge.paid, marked Test

var rotated = await velirapay.WebhookEndpoints.RotateSecretAsync(endpoint.Id);
var newSecret = rotated.Secret; // the old one keeps signing for a day, until rotated.PreviousSecretExpiresAt

await velirapay.WebhookEndpoints.RetryDeliveryAsync(endpoint.Id, "9d2e0b8a-…");
await velirapay.WebhookEndpoints.DeleteAsync(endpoint.Id);
```

Adding an endpoint, giving one a new URL, `VerifyAsync()`, `TestAsync()` and `RetryDeliveryAsync()` each send the endpoint a request, so they share two limits. Each key gets 10 requests a minute. The account gets 30 a minute across all keys, dashboard users and AI apps in both modes combined. The API returns 429 at either limit. A short wait is [retried](#retries-and-idempotency) for you, and a longer one throws a `RateLimitException` whose `RetryAfter` says how long to wait. Deliveries are kept for 30 days, and like a charge's refund requests they are a paged list without an `IteratorAsync()` ([Lists and pagination](#lists-and-pagination)).

If the answer that adds an endpoint or rotates its secret is lost, its secret is gone: see [Retries and idempotency](#retries-and-idempotency).

## Your account

```csharp
var account = await velirapay.Account.RetrieveAsync();

var name = account.DisplayName;              // also SupportEmail, SupportPhone, LogoUrl, LogoDarkUrl, BrandColor, TermsUrl and RefundPolicyUrl
var accepts = account.AcceptedAssets;        // ["BTC", "ETH", …], the coins it takes right now, in the key's mode
var mode = account.Mode;                     // "live" or "test"
var plan = account.Plan;                     // "free" or "pro" (PlanName), with FeePercent, ProEndsAt and IsPro
var appearance = account.Checkout?.Appearance; // "auto", "light" or "dark" (CheckoutAppearance), with CoinOrder, DefaultCoin and the defaults
var feePayer = account.Checkout?.ProcessingFeePaidBy; // who pays the processing fee when a charge, link or invoice does not say: "merchant" or "customer" (FeePayer)
var prefix = account.Invoices?.NumberPrefix; // with Footer and ShowBusinessDetails
var language = account.CheckoutLocale;       // the checkout's fallback language (CheckoutLocale), or null for English
var remotePayoutChanges = account.ApiPayoutAddressChanges; // whether an owner lets API keys and AI apps change payout addresses

var business = account.Business;   // as entered under Business details in the dashboard's settings
var legalName = business.LegalName; // also Type (BusinessType), RegistrationNumber, TaxId, Address, Industry, ProductDescription, MonthlyVolume and Phone
```

Every business field is `null` until it is filled in, and for a key without the sensitive `account:write` permission, which full access does not include. `Type`, `Industry` and `MonthlyVolume` are also `null` for a value the API added after this version of the library, which `business.Get("industry")` still gives.

A key with the sensitive `account:write` permission can change the account, in the shape it is read in, with `null` to clear a field, and one with `payment_settings:write` the payment settings:

```csharp
await velirapay.Account.UpdateAsync(new AccountUpdateOptions
{
    DisplayName = "Acme",
    Checkout = new AccountCheckoutOptions { Appearance = CheckoutAppearance.Dark, CoinOrder = [Asset.BTC, Asset.ETH] },
});

await velirapay.Account.UpdatePaymentSettingsAsync(new PaymentSettingsUpdateOptions
{
    DefaultCurrency = Currency.EUR,
    UnderpaymentTolerance = 1.5m, // how far short, in percent, still counts as paid
    CheckoutLocale = CheckoutLocale.French,
    InvoiceReminders = true,
});
```

## Overview and activity

`Overview.RetrieveAsync()` gives the dashboard's figures for the last 30 days in the key's mode, and what needs attention now. It needs `overview:read`.

```csharp
var overview = await velirapay.Overview.RetrieveAsync();

var volume = overview.Volume;              // in overview.Currency, with VolumeChangePercent against the 30 days before
var conversion = overview.ConversionRatePercent; // the share of the period's paid, expired and canceled charges that were paid; null when none
var abandoned = overview.Funnel.Abandoned; // also Started, Paid, Waiting, Incomplete, and the same per coin in Funnel.Assets

foreach (var shortPayment in overview.Attention.UnderpaidCharges) // and Attention.LatePayments
{
    Console.WriteLine($"{shortPayment.Id}: {shortPayment.ReceivedAmount} of {shortPayment.Amount} {shortPayment.Asset}");
}

var waiting = overview.Attention.PayoutsWaitingForAddress; // per coin, with Count
var failing = overview.Attention.FailingWebhookEndpoints;
var topLinks = overview.TopPaymentLinks;   // Id, Title and PaidCharges, up to four
var shares = overview.Assets;              // per coin, with PaidCharges and SharePercent
var setUp = overview.Setup.PayoutAddress && overview.Setup.WebhookEndpoint; // also PaymentLink, PaidCharge and PublicProfile

foreach (var day in overview.Daily) // from overview.Period.From to overview.Period.To
{
    Console.WriteLine($"{day.Date}: {day.Volume} paid, {day.SentVolume} paid out, {day.PaidCharges} charges");
}
```

The activity log lists what was done in the account and who did it, newest first, in the key's mode and what belongs to none, such as sign-ins. It needs the sensitive `activity:read` permission.

```csharp
var sensitive = await velirapay.Activity.ListAsync(new ActivityListOptions { Action = "sensitive" });
var keys = await velirapay.Activity.ListAsync(new ActivityListOptions { Action = ActivityAction.ApiKeyCreated, From = new DateOnly(2026, 11, 1) });

foreach (var entry in sensitive)
{
    Console.WriteLine($"{entry.CreatedAt}: {entry.Actor} {entry.Description} ({entry.Action}, from {entry.IpAddress})");
}
```

## API keys

Keys come in two kinds: `vp_live_` works in live mode, `vp_test_` in test mode, and neither can see the other's objects. Reading them needs the sensitive `api_keys:read` permission and changing them `api_keys:write`.

```csharp
var apiKey = await velirapay.ApiKeys.CreateAsync(new ApiKeyCreateOptions
{
    Name = "Shop server",
    Permissions = [ApiKeyPermission.ChargesRead, ApiKeyPermission.ChargesWrite], // leave out for full access
    AllowedIps = ["203.0.113.7"],                                                // leave out for anywhere
});

var plaintext = apiKey.Key; // "vp_live_…", shown this once

await velirapay.ApiKeys.UpdateAsync(apiKey.Id, new ApiKeyUpdateOptions { Name = "Shop server (EU)" });
await velirapay.ApiKeys.RevokeAsync(apiKey.Id);
```

A new key is made in the mode of the key that makes it, up to 10 active keys per mode. A key can make or change no key with a permission or an address it does not have itself, nor touch a key that reaches further. Full access gives every permission but the sensitive ones, which a key only has when it was made with them ticked. If the answer that creates a key is lost, the key is gone, while a `ConflictException` whose `WasReplayed` is true from `UpdateAsync()` means the change was made: see [Retries and idempotency](#retries-and-idempotency).

## Members and invitations

Reading members and invitations needs the sensitive `members:read` permission, and changing them `members:write`. Changes are made in the name of the member the key acts for: whoever made it, or whoever last gave it a sensitive permission it did not have.

```csharp
foreach (var member in await velirapay.Members.ListAsync()) // oldest first
{
    Console.WriteLine($"{member.Name} <{member.Email}>: {member.Role}");
}

await velirapay.Invitations.CreateAsync(new InvitationCreateOptions { Email = "grace@example.com", Role = MemberRole.Admin });
await velirapay.Members.UpdateAsync("3", new MemberUpdateOptions { Role = MemberRole.Finance });
await velirapay.Members.RemoveAsync("3"); // which also revokes the keys acting for them

var pending = await velirapay.Invitations.ListAsync();
await velirapay.Invitations.CancelAsync(pending[0].Id);
```

Invitations and role changes take `MemberRole.Admin`, `Finance`, `Support` or `Viewer`; nobody is made an owner, and owners are never changed or removed this way. A key acting for an owner or an admin can invite people and cancel invitations, and only one acting for an owner can change a role or remove a member. The member's role is checked on every request, so a key stops being able to once they no longer have it. A `ConflictException` whose `WasReplayed` is true from `UpdateAsync()` means the role was changed: see [Retries and idempotency](#retries-and-idempotency).

Taking an admin's role away gives every webhook endpoint of the account, in live and test mode, a new signing secret, and removing an admin does so for every endpoint they did not set up. The old secrets keep signing for a day, and the owners and admins are emailed which endpoints got a new one, which the answer does not say: give each receiver its new secret, from the dashboard, within that day.

## Pro

Pro takes a processing fee of 0.25% rather than the Free plan's 1.75%; `account.FeePercent` gives the account's own. A live key with `billing:write`, which full access includes, can start paying for a month of it in crypto:

```csharp
var payment = await velirapay.Billing.StartProPaymentAsync(new ProPaymentOptions { Asset = Asset.BTC });

var checkout = payment.CheckoutUrl; // where to pay it, with Price, Currency, AssetAmount and ExpiresAt
var isNew = payment.Started;        // false when a payment already waiting is given instead: in that coin, or in its own once something was sent to it
```

## What the client covers

| Property | Methods |
| --- | --- |
| `Charges` | `CreateAsync`, `RetrieveAsync`, `ListAsync`, `IteratorAsync`, `SendAsync`, `CancelAsync`, `AcceptAsync`, `RecordRefundAsync`, `SimulateAsync`, `RefundRequestsAsync`, `RetrieveRefundRequestAsync`, `StartRefundAsync`, `SetRefundAddressAsync`, `MarkRefundSentAsync`, `CompleteRefundAsync`, `ResendRefundLinkAsync`, `CancelRefundAsync` |
| `Invoices` | `CreateAsync`, `RetrieveAsync`, `ListAsync`, `IteratorAsync`, `SendAsync`, `VoidAsync` |
| `PaymentLinks` | `CreateAsync`, `RetrieveAsync`, `UpdateAsync`, `ListAsync`, `IteratorAsync`, `ArchiveAsync`, `RestoreAsync` |
| `Coupons` | `CreateAsync`, `RetrieveAsync`, `UpdateAsync`, `ListAsync`, `IteratorAsync`, `DeleteAsync` |
| `Assets` | `ListAsync` |
| `Payouts` | `RetrieveAsync` (by the charge's id), `ListAsync`, `IteratorAsync`, `SummaryAsync` |
| `PayoutAddresses` | `ListAsync`, `UpdateAsync`, `DeleteAsync` |
| `Events` | `RetrieveAsync`, `ListAsync`, `IteratorAsync` |
| `WebhookEndpoints` | `CreateAsync`, `RetrieveAsync`, `UpdateAsync`, `DeleteAsync`, `ListAsync`, `IteratorAsync`, `VerifyAsync`, `TestAsync`, `RotateSecretAsync`, `DeliveriesAsync`, `RetrieveDeliveryAsync`, `RetryDeliveryAsync` |
| `Account` | `RetrieveAsync`, `UpdateAsync`, `UpdatePaymentSettingsAsync` |
| `Overview` | `RetrieveAsync` |
| `Activity` | `ListAsync`, `IteratorAsync` |
| `ApiKeys` | `CreateAsync`, `UpdateAsync`, `RevokeAsync`, `ListAsync`, `IteratorAsync` |
| `Members` | `UpdateAsync`, `RemoveAsync`, `ListAsync`, `IteratorAsync` |
| `Invitations` | `CreateAsync`, `CancelAsync`, `ListAsync`, `IteratorAsync` |
| `Billing` | `StartProPaymentAsync` |

Every method takes a `CancellationToken`, and those that change something a `RequestOptions` with an idempotency key. Each answers with an object such as a `Charge`, and objects have helpers such as `charge.IsPaid`. `Get("field")` reads a field this version of the library has no property for, `RawJson` is the whole object as a `JsonElement`, and `ToJson()` gives it back as the API sent it. To send a field the options have no property for, use `options.AddExtraParam("field", value)`: a `decimal` goes as a string, as amounts should, and a `double` as a JSON number without an exponent. The API still reads a number under 0.0001 in a JSON body as one with an exponent, which its amount fields refuse, so give amounts as `decimal`.

Most endpoints need a permission, which a key with full access has, except the sensitive ones, such as `webhook_endpoints:write` and `api_keys:write`: only a key made with them ticked has those. A key without the permission an endpoint needs gets a `PermissionException` naming it.

For an endpoint the library has no method for yet, send the request yourself: `await velirapay.RequestAsync(HttpMethod.Get, "/v1/charges", new Dictionary<string, object?> { ["per_page"] = 5 })` answers with the response, whose `Json()` decodes it.

## Constants

Values the API names are strings, with constants in static classes, so a value the API adds later still comes through, and a plain string works wherever a constant does:

| Class | Values |
| --- | --- |
| `Asset` | The coins, each on one network, such as `Asset.BTC`, `Asset.USDT` (Ethereum) and `Asset.USDT_TRON` |
| `Currency` | `USD`, `EUR`, `GBP`, `CAD`, `AUD`, `CHF`, `TRY` |
| `ChargeStatus`, `RefundRequestStatus`, `InvoiceStatus`, `PaymentLinkStatus`, `PayoutStatus`, `WebhookDeliveryStatus` | The states of each, such as `ChargeStatus.Paid` |
| `EventType` | The events of webhooks and the events API, such as `EventType.ChargePaid` |
| `PricingType` | `Fixed` or `Open`, for payment links |
| `AddressNetwork` | The networks payout addresses are kept for, such as `AddressNetwork.Evm` |
| `ApiKeyPermission` | The permissions of a restricted key, such as `ApiKeyPermission.ChargesRead` |
| `MemberRole` | `Owner`, `Admin`, `Finance`, `Support`, `Viewer` |
| `ActivityAction` | The actions of the activity log, such as `ActivityAction.ApiKeyCreated` |
| `Mode` | `Live` or `Test` |
| `PlanName`, `AccountType` | `Free` or `Pro`; `Personal` or `Organization` |
| `CheckoutAppearance`, `CheckoutLocale` | `Auto`, `Light` or `Dark`; the checkout's languages, such as `CheckoutLocale.French` |
| `FeePayer` | `Merchant` or `Customer`, who pays the processing fee |
| `BusinessType`, `Industry`, `MonthlyVolume` | The business details |

## Lists and pagination

`ListAsync()` methods answer with one page, newest first (members oldest first). Set `Page` and `PerPage` (up to 100, 25 by default):

```csharp
var page = await velirapay.Charges.ListAsync(new ChargeListOptions { Status = ChargeStatus.Paid, PerPage = 100 });

foreach (var charge in page)
{
    // …
}

var total = page.Total;
var next = page.HasMore ? await page.NextPageAsync() : null;
```

`IteratorAsync()` walks every page, fetching each one as it is reached. When objects leave the list meanwhile, as when you archive the active payment links it gives you, those after them move onto a page already read and are passed over, so collect the list before changing what it filters by. Every paged list has one but webhook deliveries and a charge's refund requests, whose first page walks on with `AutoPagingIteratorAsync()`:

```csharp
await foreach (var charge in velirapay.Charges.IteratorAsync(new ChargeListOptions { Status = ChargeStatus.Paid }))
{
    // …
}

var deliveries = await velirapay.WebhookEndpoints.DeliveriesAsync("12");

await foreach (var delivery in deliveries.AutoPagingIteratorAsync())
{
    // …
}
```

A page keeps what its answer said under `meta` as `page.Meta`, and reads two parts of it: `page.Mode`, the key's mode, which the coins on offer and the activity log name, and `page.Currencies`, the currencies prices can be given in, which the coins on offer carry. `Assets.ListAsync()` answers with a single page holding every coin, and `PayoutAddresses.ListAsync()` and `Payouts.SummaryAsync()` with plain lists. Their mode is the client's own `velirapay.Mode`, read from the key, and whether an owner lets API keys change payout addresses is `Account.ApiPayoutAddressChanges`; `velirapay.LastResponse` holds the whole answer right after the call.

## Errors

A failed request throws an exception carrying the API's message. They all extend `VeliraPayException`:

| Exception | When |
| --- | --- |
| `AuthenticationException` | The API key is missing, wrong or revoked (401). |
| `PermissionException` | The API key may not do this (403): a restricted key without the permission the endpoint needs, or a key used from an IP address it does not allow. The message names which. |
| `NotFoundException` | The object does not exist, or belongs to the other mode (404). |
| `ConflictException` | The object cannot make that change (409), such as canceling a charge that is no longer pending or accepting one that is neither underpaid nor late, or an idempotency key reused for a different request. `WasReplayed` is true when it answers a write that already succeeded but whose answer is never kept, because it carried a secret or changed an API key or a member ([Retries and idempotency](#retries-and-idempotency)). `IdempotencyKey` is the key the request was sent with. |
| `ValidationException` | The request has invalid fields (422). `Errors` lists them by field, and `FirstError("amount")` gives the first message for one. |
| `RateLimitException` | Too many requests (429), including emails to customers and charges past their limits. `RetryAfter` says how long to wait. |
| `ServerException` | VeliraPay had a problem (5xx), such as no exchange rate being available to create a charge with (503). |
| `InvalidRequestException` | Any other answer that is not a success, such as a 400. |
| `UnexpectedResponseException` | A 2xx response the library cannot read. The write may have succeeded. If you retry it, reuse the exception’s `IdempotencyKey` when present. |
| `ConnectionException` | The API could not be reached, or did not answer in time, after any retries. `IdempotencyKey` is the key a write was sent with, to repeat it safely. |
| `SignatureVerificationException` | A webhook's signature is missing, does not match, or is too old. |
| `InvalidArgumentException` | The library was given something it cannot use, such as an API key that does not start with `vp_live_` or `vp_test_`. |

Every exception from an API answer extends `ApiException`, with `Status`, `Body` (the decoded response), `Header(name)`, `RetryAfter` and the `Response` itself. A canceled `CancellationToken` throws an `OperationCanceledException`, as usual in .NET.

```csharp
try
{
    await velirapay.Charges.CreateAsync(new ChargeCreateOptions { Amount = 0m, Currency = Currency.EUR, Asset = Asset.BTC });
}
catch (ValidationException exception)
{
    var errors = exception.Errors; // { "amount": ["…"] }
}
catch (ApiException exception)
{
    var status = exception.Status;
}
```

## Retries and idempotency

Each key can make 120 requests a minute. The limit across keys on the same IPv4 address or IPv6 /64 is 600 requests a minute.

Requests that fail with a network error, a timeout, a rate limit (429) or an outage (502, 503, 504, and Cloudflare's 520 to 524) are tried again up to twice, waiting a little longer each time, or as long as the API's `Retry-After` header asks. A 500 is retried for reads only, since a write may have been carried out. A 409 is retried only when it carries a `Retry-After`: that is the API still working on an earlier request with the same idempotency key, and the retry gets that request's answer once it is done. A `Retry-After` longer than `MaxRetryAfter` (10 seconds unless [configured](#configuration) otherwise) is not waited out: the exception is thrown straight away, and its `RetryAfter` says how long to wait.

While retries are on, each write carries an `Idempotency-Key` header, so the API carries out a retried request once. The library makes up a key per call; give your own to make a call safe to repeat across processes, such as after a crash:

```csharp
var charge = await velirapay.Charges.CreateAsync(
    new ChargeCreateOptions { Amount = 49.90m, Currency = Currency.EUR, Asset = Asset.BTC },
    new RequestOptions { IdempotencyKey = "order-1042-attempt-1" });

var replayed = velirapay.LastResponse?.WasReplayed; // true when the API answered from the earlier request
```

What the API does with a key:

- A successful answer is replayed for 24 hours to a request repeating the key, with `WasReplayed` true. A request the API refused (4xx), or that failed before anything was saved, stores nothing, so repeating it runs it again. One that failed on the API's side after something was saved, or whose answer never came back, keeps its key: a repeat is answered with a conflict (409) that is not a replay, so read the object and send the request under a new key.
- Reuse a key only to retry the same request. A new attempt needs a new key: a charge replacing one that expired, under the key of the first, would get the expired charge back for a day. Hence keys such as `order-1042-attempt-1`, not the bare order number.
- A key covers one account, one mode, one method and one path, and every API key of that account and mode shares it. Reusing it with a different serialized JSON body or query string throws a `ConflictException`. Keep the body bytes unchanged, including property order and whitespace, even when the decoded values would be the same.
- A request holds its key for up to three minutes while it is processed; another one with the same key in that time gets a 409 with `Retry-After: 1`, which the library waits out and retries.
- The API accepts at most 255 bytes. The library requires printable ASCII, where each character is one byte, and rejects blank or non-ASCII values with `InvalidArgumentException` before sending a request.

`ServerException` and `RateLimitException` both carry the request’s `IdempotencyKey`. If a write times out and its retry hits a rate limit, the original write may have succeeded. Wait for the `RetryAfter` interval when given, then retry the same request with that key.

When the API still cannot be reached after the retries, a write may have been carried out all the same, so the `ConnectionException`'s `IdempotencyKey` holds the key it was sent with, the one the library made up included: repeating the call with `new RequestOptions { IdempotencyKey = exception.IdempotencyKey }` is safe, and gets the first request's answer if it succeeded.

An answer that carries a secret is never stored: creating an API key (`ApiKeys.CreateAsync()`) and adding a webhook endpoint (`WebhookEndpoints.CreateAsync()`) or rotating its secret (`RotateSecretAsync()`) succeed once, and a repeat with the same key, the library's own retry after a lost answer included, throws a `ConflictException` whose `WasReplayed` is true. The write landed, but its secret is gone, so recover rather than repeat with a new key:

- **An API key:** list the keys, revoke the one you never saw, and create another.
- **A webhook endpoint:** list the endpoints and rotate the new one's secret, or delete it and add it again.
- **A rotated secret:** rotate again to get one you can read. The secret your receiver holds keeps signing until its own day is over, counted from the lost rotation, so put the new one in place within that time. `PreviousSecretExpiresAt` then says when the lost one stops.

```csharp
try
{
    var apiKey = await velirapay.ApiKeys.CreateAsync(new ApiKeyCreateOptions { Name = "Shop server" }, new RequestOptions { IdempotencyKey = "shop-server-key-1" });
}
catch (ConflictException exception) when (exception.WasReplayed)
{
    // The key was created, but the answer carrying it was lost: find it with ApiKeys.ListAsync(), where its Prefix
    // and CreatedAt tell it apart, revoke it, and create another under a new idempotency key.
}
```

Revoking an API key (`ApiKeys.RevokeAsync()`) or removing a member (`Members.RemoveAsync()`) is not replayed either, since who may do it is decided on every request: a repeat with the same key, the library's own retry after a lost answer included, is answered with a conflict whose `WasReplayed` is true, which these two methods take as done and return normally. Changing a key or a member's role (`UpdateAsync()` on either) is not replayed for the same reason, and still throws that conflict: the change was made, so read the key or the member again with `ListAsync()` rather than revoking the key or repeating the change.

## Test mode

Keys starting with `vp_test_` work in test mode: charges are paid with test coins on each chain's test network, and nothing touches real funds. Test and live objects are fully separate, each mode has its own webhooks, and emails only go to members of your account. The coins of BNB Chain, Base, Arbitrum One, Polygon and Zcash have no test mode, so they can only be used with a live key.

```csharp
var isTest = velirapay.IsTestMode; // read from the key's prefix

// Pay a test charge without any coins: it becomes paid, and the webhooks go out as for a real payment.
// On a test charge that expired or was canceled, the payment arrives late and waits for Charges.AcceptAsync(). An amount with more decimal places than the coin has is refused.
await velirapay.Charges.SimulateAsync("k3v9x2m7q8wz");
await velirapay.Charges.SimulateAsync("k3v9x2m7q8wz", new ChargeSimulateOptions { Amount = 0.001m }); // less than is due, to try an underpayment
```

[`examples/ChargeACustomer`](https://github.com/VeliraPay/velirapay-dotnet/tree/main/examples/ChargeACustomer) creates a test charge and reads it back: `VELIRAPAY_API_KEY=vp_test_… dotnet run --project examples/ChargeACustomer`.

## Configuration

```csharp
using VeliraPay;

var velirapay = new VeliraPayClient(Environment.GetEnvironmentVariable("VELIRAPAY_API_KEY"), new VeliraPayClientOptions
{
    BaseUrl = VeliraPayClient.DefaultBaseUrl,   // https://api.velirapay.com
    MaxRetries = 2,                             // 0 turns retries off
    MaxRetryAfter = TimeSpan.FromSeconds(10),   // the longest Retry-After waited out before trying again
    Timeout = TimeSpan.FromSeconds(30),         // how long one attempt may take
    AppInfo = "MyShop/2.1",                     // added to the User-Agent
});
```

A client is safe to share between threads; keep one for the life of your application. Without an `HttpClient` of your own, every client shares one the library makes, which does not follow redirects and renews its connections every few minutes.

To use `IHttpClientFactory`, give the client the `HttpClient` it makes. Registered as a typed client, it needs no package beyond `Microsoft.Extensions.Http`, which ASP.NET Core already has:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("VeliraPay")
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
    .AddTypedClient((http, services) => new VeliraPayClient(services.GetRequiredService<IConfiguration>()["VeliraPay:ApiKey"], http));
```

Then ask for a `VeliraPayClient` wherever you need one. The `HttpClient`'s own `Timeout` (100 seconds unless set) applies alongside the library's.

## Development

```bash
dotnet build -warnaserror
dotnet test --solution VeliraPay.slnx
```

The tests run on .NET 10 and .NET 11, so the .NET 11 SDK builds them. They answer every request from memory, with xUnit; nothing reaches the network.

## License

MIT. See [LICENSE](https://github.com/VeliraPay/velirapay-dotnet/blob/main/LICENSE).
