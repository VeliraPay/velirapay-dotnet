# Changelog

All notable changes to this library are documented here. It follows [Semantic Versioning](https://semver.org).

## Unreleased

- `PaymentLinkListOptions` gains `AcceptingPayments`: `true` for only the links a customer can pay on right now, `false` for only those that cannot (archived, past `expires_at` or at `max_payments`).
- `Overview.ActivePaymentLinks` now counts only the links a customer can pay on right now, as its summary already said: the API counted every link with the status active.

## 0.2.13 - 2026-12-02

- A `JsonNode` (`JsonValue`, `JsonObject` or `JsonArray`) given to `AddExtraParam()` on list options, or to `RequestAsync()` for a GET, is sent in the query string as a `JsonElement` is, rather than refused with an `InvalidArgumentException`.
- `ApiKeys.RevokeAsync()` and `Members.RemoveAsync()` return normally when repeated with the same idempotency key after their answer was lost, as the library's own retry does: the API keeps no answer for them and replies with a replayed conflict saying the first request succeeded, which threw a `ConflictException` though the key was revoked or the member removed.
- `ConnectionException.IdempotencyKey` and `ConflictException.IdempotencyKey` give the idempotency key the request was sent with, the one the library made up included, so a write that got no answer can be repeated under the same key; `null` when it carried none, such as a read or a write with retries off and no key given. Each exception gains a constructor that takes it, beside the one it had.
- Corrected docs: `PlanName.Pro` and `Account.IsPro` no longer say Pro keeps no fee, since it takes a smaller one, which `Account.FeePercent` gives. `MemberService` and `InvitationService` say a change is made for the member the key acts for, whose current role is checked, rather than whoever made it, and that removing a member revokes the keys acting for them. `Payout.MerchantNetworkReserve` is null for any payout with no recorded reserve, the coins received at forwarders included.

## 0.2.12 - 2026-11-29

- Billing details: a business name, a VAT or tax ID and a billing address. `CustomerOptions` gains `BusinessName`, `TaxId` and `Address` (an `AddressOptions`, whose `Country` is required whenever another part is given), `InvoiceCreateOptions` gains `CustomerBusinessName`, `CustomerTaxId`, `CustomerAddress` and `CollectBillingDetails`, and `PaymentLinkCreateOptions` and `PaymentLinkUpdateOptions` gain `CollectBillingDetails`, which makes the checkout ask for them. A charge's `Customer` (in the API and in webhooks) gains `BusinessName`, `TaxId` (a European VAT number comes back upper case with no separators, such as `DE123456789`) and `Address`, an `Address` or `null` when none was given. `Invoice` gains `CustomerBusinessName`, `CustomerTaxId`, `CustomerAddress` and `CollectBillingDetails`, and `PaymentLink` gains `CollectBillingDetails`. All of them are read-only properties on classes read from the API's JSON, so nothing existing changes.

## 0.2.11 - 2026-11-28

- `RefundRequest` gains `DetectedTxid`, the transfer the chain shows at the customer's address. A refund request no longer records a transfer it found by its amount alone, since others may pay that address too: while `Txid` is null, `DetectedTxid` names one that fits and the status stays `AwaitingTransfer` until you give it to `MarkRefundSentAsync()`. `Txid` is now only the hash you gave. `RefundRequest` is a class read from the API's JSON, so it gains a read-only property alone.
- The README says where a typed property stops short of the API's value: a `decimal` holds 28 significant digits, and `IpAsn` an `int`. `RawJson` has the value as it was sent in both cases.

## 0.2.10 - 2026-11-26

- Refunds that VeliraPay follows through, on `Charges`: `StartRefundAsync()` sets an amount aside and, without an `Address`, emails the customer a link to give one, which is the request's `AddressUrl` either way; `SetRefundAddressAsync()` takes an address they gave you some other way, `MarkRefundSentAsync()` the hash of the transfer you sent from your own wallet, which the chain is looked at for straight away, and `CompleteRefundAsync()` records the refund on your word, with or without a hash; `ResendRefundLinkAsync()` emails the link again, `CancelRefundAsync()` frees what was set aside, and `RefundRequestsAsync()` and `RetrieveRefundRequestAsync()` read them. They take `RefundRequestCreateOptions` (`Amount`, `Reason`, `Address`), `RefundAddressOptions` (`Address`), `RefundSentOptions` (`Txid`) and `RefundCompleteOptions` (`Txid`), and answer with a `RefundRequest`: its `Status`, one of the new `RefundRequestStatus` values (`awaiting_address`, `awaiting_transfer`, `confirming`, `refunded`, `canceled`, `expired`), `Amount`, `Address`, `AddressGivenBy`, `LinkExpiresAt`, `EmailedAt`, `Txid`, `DetectedAmount`, `Confirmations`, the `Refund` it was recorded as, and `IsOpen` and `IsRefunded`. A charge's refund requests are a paged list without an `IteratorAsync()`, like webhook deliveries: the page's `AutoPagingIteratorAsync()` walks them. All of them need `charges:refund`, as `RecordRefundAsync()` does, which stays as it was.
- `Refund`, what `charge.Refunds` holds, gains its credit note, `Number` (such as `"CN-0001"`, counted per account and mode), `FiatAmount` (what it is worth in the charge's currency, at the rate the charge was locked at) and `CreditNoteUrl` (the printable credit note, which the customer can open too), and `ConfirmedOnChainAt`, when the chain showed the refund landing, `null` for one recorded on your word. All four are `null` in a payload that leaves them out.
- Tax and discounts on invoices. `InvoiceItemOptions.TaxRate` is the tax on a line in percent, added after any discount, and `InvoiceCreateOptions.DiscountPercent` or `DiscountAmount`, not both and only with `Items`, is taken off the items before tax. The API ignored `tax_rate`, `discount_percent` and `discount_amount` without a word before 26 November 2026, so code that already sent them through `AddExtraParam()` or `RequestAsync()` was billed the untaxed, undiscounted total, and now bills a different one. `Invoice.Subtotal`, `Discount`, `DiscountPercent` and `Tax`, and `InvoiceItem.TaxRate`, read the breakdown back, in the API's answers and in webhooks, and are `null` for an invoice or a line without them and in a payload that leaves them out.
- Added the activity actions `refund.requested` and `refund.canceled`, and `accounting.connected` and `accounting.disconnected`, the last two among the sensitive ones.
- `Refund`, `Invoice` and `InvoiceItem` are classes read from the API's JSON, not records, so they gain read-only properties alone: no constructor or `Deconstruct` changed, and code written or compiled against 0.2.9 keeps working.

## 0.2.9 - 2026-11-24

- `InvoiceCharge` is constructed and deconstructed with its three values again, as before 0.2.8, which had added `PaidAt` and `AcceptedAt` to both and so broke code compiled against 0.2.7 and code deconstructing the record. The constructor and `Deconstruct` of 0.2.8 stay beside them, `PaidAt` and `AcceptedAt` optional as they were, so code written or compiled against either release keeps working, and `System.Text.Json` reads the record through that constructor.

## 0.2.8 - 2026-11-24

- Added the activity actions `auth.browser_signed_out`, `auth.email_change_undone`, `claude.linked` and `claude.unlinked`, all four among the sensitive ones.
- `charge.AcceptedAt`, and `PaidAt` and `AcceptedAt` on each of `invoice.Charges`, in the API and in webhooks: when the merchant accepted a short or late payment as paid, which is how the charge became paid, and null when the payment itself covered it. Check it before fulfilling an order, since a payment may be accepted only to refund it.
- `InvoiceCharge` gains `PaidAt` and `AcceptedAt`, both optional, so code deconstructing the record needs the new members.
- The unused part of a payout's network reserve is described as kept as part of the payout's network cost, which is what the settlement terms now say for every payment.

## 0.2.7 - 2026-11-20

- Added `Asset.USDT_SOLANA` and `Asset.USDC_SOLANA` for USDT and USDC on Solana.
- Added activity constants for organization creation and deletion, account deletion, recovery code regeneration and use, and account and personal data exports.
- Clarified that the settlement terms for each payment determine who keeps the unused network reserve.

## 0.2.6 - 2026-11-17

- Typed checkout questions. `CheckoutQuestionOptions` takes `Type` (one of the new `QuestionType` values: `text`, `textarea`, `number`, `email`, `phone`, `url`, `date`, `select`, `checkbox` or `country`), `Placeholder`, `Help`, a select's `Options`, `Min` and `Max` as strings, and for text a `Pattern` with its `PatternHint`, for each of up to ten questions. Only `Label` is needed now: `Required` is no longer a `required` member and is left out unless set, so `{ Label, Required }` alone is still a short text question, as before.
- `CheckoutQuestion`, what `link.CustomFields` holds, gains the same as init-only properties: `Type` is `"text"` for a link saved before types, and the settings a question does not use are `null`. `CustomFieldAnswer`, what `charge.CustomFields` holds in the API and in webhooks, gains `Type`, `"text"` for details given when creating the charge or kept before types; `Value` stays a string. Both records keep their constructors and deconstructors. Record equality now covers the new properties too, and compares `Options` by reference.
- The documented limits follow the API's: up to 10 questions on a payment link, and up to 10 details on a charge, each value up to 2,000 characters.
- `Asset.BTC_LIGHTNING`, `AddressNetwork.Lightning` and `Charge.PaymentRequest` are gone, since VeliraPay no longer offers Bitcoin over Lightning. The API never returned them for anyone, as no account ever had Lightning switched on.

## 0.2.5 - 2026-11-15

- An invoice must name its customer, by `InvoiceCreateOptions.CustomerName`, `CustomerEmail` or both: a name alone, such as the buyer's username on your site, is enough. `Invoices.CreateAsync()` with neither throws a `ValidationException` under `customer_name` and creates nothing. Both properties stay `string?`, and so do `Invoice.CustomerName`, `null` when only an email was given, and `Invoice.CustomerEmail`, `null` when only a name was. `CustomerEmail` is still needed with `SendEmail`, and an invoice without one still cannot be sent or reminded.
- The README and the doc comments now say so, in place of 0.2.4's invoice that names nobody and can be paid by whoever has its link.

## 0.2.4 - 2026-11-15

- `InvoiceCreateOptions.CustomerName` and `CustomerEmail` are optional, `string?` rather than `required string`: an invoice that names nobody can be paid by whoever has its link. `CustomerEmail` is still needed with `SendEmail`, or `CreateAsync()` throws a `ValidationException` and creates nothing, and `Invoices.SendAsync()` on an invoice without one throws a `ValidationException`. `Invoice.CustomerName` and `Invoice.CustomerEmail` are `string?` to match, `null` when the invoice has none, so code that builds with nullable warnings as errors has to handle that.
- `InvoiceCreateOptions.ExpiresAt`, a `DateTimeOffset?` sent in UTC like a payment link's: when the invoice stops taking new payments. A payment the customer already started can still be finished in its coin, and an invoice still unpaid once nothing is under way is voided on its own, with `invoice.voided`. `Invoices.SendAsync()` on an invoice that has expired or is no longer open throws a `ConflictException`. `Invoice.ExpiresAt` reads it back, `null` when the invoice has none.
- `InvoiceCreateOptions.SuccessMessage`, up to 1000 characters: what the customer is told once they have paid, in place of the account's own message. `Invoice.SuccessMessage` reads it back, `null` when the account's message applies.
- The invoices in webhooks now carry `Overdue`, `DocumentUrl`, `SuccessUrl` and `CancelUrl` as the API's own answers do, and `ExpiresAt` and `SuccessMessage` too. A delivery queued before they were added still leaves them out when it is sent again, and they read as `null` there.

## 0.2.3 - 2026-11-14

- `Charge.SwitchedFrom`, an `OriginalQuote` with `Asset`, `AssetAmount`, `ExchangeRate` and `SwitchedAt`: the quote a charge first had, when it was quoted again in the coin that arrived. TRX and USDT on Tron share deposit addresses, so a charge that expired or was canceled with nothing of its own coin while the other arrived is quoted again in that one: `Asset`, `AssetAmount`, `ExchangeRate` and `NetworkSurcharge` then describe the new coin, `FiatAmount` stays the same, and the transfer waits as a late payment (`charge.late_payment`) to accept, after which `charge.paid` follows in the new coin. A charge is quoted again at most once, so read the coin from each charge or webhook rather than the one it was created with. It is `null` for every other charge, and in a payload that leaves it out.
- `Charge.ProcessingTerms`, with `Percent`, the processing fee fixed when the charge was quoted, a `decimal` such as `1.75`, and `MaxForwardingPercent`, an `int`, the most passing a managed payment on may cost in percent of the merchant's share, such as `10`. It is `null` for older charges, for VeliraPay's own billing and in a payload that leaves it out.
- `Payout.MerchantNetworkReserve`, a `NetworkReserve`, in the API's answers and in the `payout.sent` and `payout.confirmed` webhooks: what was set aside from the merchant's share for network costs whose exact amount is unknown when the payout goes out (ETH and the other EVM chains' own coins, TRX, and Lightning routing), and what became of it. `Reserved`, `SweepBudget`, `SweepAvailable` and `Held` are `decimal`s; `PayoutCost`, `SweepCost` and `Residual` are `decimal?`, `null` until known. The residual, what was not used once every cost is known, stays owed to the merchant and is recorded, not sent back on its own. It is `null` for older charges, Bitcoin, Litecoin, Dogecoin and Bitcoin Cash payouts, USDT and USDC paid out through forwarders, payouts not sent yet, and in a payload that leaves it out.

## 0.2.2 - 2026-11-12

- `Customer.IpCountry`, `IpAsn` and `IpNetwork`: what VeliraPay works out from the customer's IP address, in the API's answers and in webhooks alike. `IpCountry` is the country the hosted checkout placed the address in, as an ISO 3166 two-letter code or `T1` for Tor, and `null` for a charge created through the API; `IpAsn` is the number of the network (autonomous system) the address belongs to, an `int?`, and `IpNetwork` who runs it, such as `24940` and `"Hetzner Online GmbH"`. A customer on a hosting company's network is often a bot or someone hiding behind a server. They are read only, and `null` in a payload that leaves them out.

## 0.2.1 - 2026-11-12

- `InvoiceCreateOptions.SuccessUrl` and `CancelUrl`: public https:// addresses the invoice's page and its charges' checkout offer the customer a way back to, a button once they have paid and a link while it is open. `Invoice.SuccessUrl` and `Invoice.CancelUrl` read them back, and are `null` in webhooks, which leave them out.

## 0.2.0 - 2026-11-12

- Constants for more of the values the API names, as `static` classes of strings like `Asset`: `AddressNetwork`, the networks `PayoutAddresses.UpdateAsync()` and `DeleteAsync()` take (only those `PayoutAddresses.ListAsync()` returns can be set; the API answers the others with a 404), `CheckoutAppearance`, `WebhookDeliveryStatus`, `PlanName`, `AccountType`, `CheckoutLocale`, the checkout's eight languages with Arabic, and `ActivityAction`, every action of the activity log, `team.second_factor_requirement_changed` included. Plain strings keep working wherever these are taken or given.
- The overview is typed whole: `Period` (`OverviewPeriod`, its first and last day), `Funnel` (`OverviewFunnel`, how the attempts to pay ended, per coin too as `OverviewFunnelAsset`), `Attention` (`OverviewAttention`: underpaid charges and late payments as `OverviewChargeAmount`, payouts waiting for an address as `OverviewWaitingPayouts`, and failing webhook endpoints), `Assets` (`OverviewAsset`), `TopPaymentLinks` (`OverviewPaymentLink`), `Setup` (`OverviewSetup`) and `Daily` (`OverviewDay`), with amounts as `decimal` and days as `DateOnly`, and `Mode`, the key's mode the answer names. `Get()` still reads them as the API sent them.
- `Page<T>.Meta`, everything a list's answer said under `meta`, with `Mode`, the key's mode that the coins on offer and the activity log name, and `Currencies`, the currencies prices can be given in, which the coins on offer carry. `PayoutAddresses.ListAsync()` and `Payouts.SummaryAsync()` still answer with plain lists, whose answers' meta `LastResponse` holds; the mode is `VeliraPayClient.Mode`, and whether an owner lets API keys change payout addresses is `Account.ApiPayoutAddressChanges`.
- `Charge.PaymentLinkTitle` and `Charge.InvoiceNumber`, which the charges in webhooks carry beside the link's and the invoice's ids. They are null in the API's own answers, which give the ids alone.
- A `DateTimeOffset` is sent in UTC, so it means the same moment on the server whatever its offset. It used to go with its own offset, and the charges list read `CreatedFrom` and `CreatedTo` at their time of day as if it were UTC, hours off for any other offset. A `DateOnly` still goes as the day itself.
- A `double` or a `float` given through `AddExtraParam()` or `RequestAsync()` is written without an exponent, as `0.00005` rather than `5E-05`, which the API's decimal fields refuse in a query string. Every amount property is a `decimal`, sent as a decimal string as before; give amounts as `decimal` there too.
- `ConflictException.WasReplayed`, read from the `Idempotent-Replayed` header. A write whose answer carries a secret, `ApiKeys.CreateAsync()`, `WebhookEndpoints.CreateAsync()` and `WebhookEndpoints.RotateSecretAsync()`, is never replayed: repeated with the same idempotency key after its answer was lost, as the library's own retry does, it throws a `ConflictException` whose `WasReplayed` is true. The key or the endpoint was created, or the secret rotated, but the secret is gone. Their docs and the README say how to recover, and the docs of `RequestOptions.IdempotencyKey` no longer promise the first answer to every repeat.
- Corrected docs: `PaymentLinkListOptions.Search` matches a link's title only, not its code, and `EventType.ChargeLatePayment` also covers a transfer on top of a charge already paid, which is counted automatically rather than waiting to be accepted.
- The README covers the whole API, as the PHP library's does: the coins on offer and the lowest price per currency, charges with customer details and coupons, the network surcharge, short and late payments, invoices, payment links, coupons, payouts and payout addresses, events, webhook endpoints, the account and its payment settings, the overview, the activity log, API keys, members and invitations, Pro, and the constants.
- The README's webhook handler no longer throws on a charge without an `order_id`, such as one made on a payment link, in the dashboard or to pay an invoice, and leaves out the samples "Send test event" sends. It and the docs of `RequestOptions.IdempotencyKey` and `Charges.CreateAsync()` suggest a key per attempt, such as `order-1042-attempt-1`: a bare order number would hand a customer who replaces an expired charge the expired one back, for a day.
- Cloudflare's 520 to 524, its answers when it gets nothing from VeliraPay, are retried like 502, 503 and 504, reads and writes alike, since a retried write carries the same idempotency key.
- An idempotency key made only of spaces throws an `InvalidArgumentException` before anything is sent, as an empty one already did. It went out as it was, which HTTP reads as an empty header and the API as no key, so a retried write could have been carried out twice.

## 0.1.0 - 2026-11-12

The first version, covering what the PHP library covers as of its 0.6.5, and what the Node.js library 0.1.0 adds:

- `VeliraPayClient` with `Account`, `Assets`, `Charges`, `PaymentLinks`, `Invoices`, `Coupons`, `Payouts`, `PayoutAddresses`, `Events`, `WebhookEndpoints`, `Overview`, `Activity`, `ApiKeys`, `Members`, `Invitations` and `Billing`, async throughout with a `CancellationToken` on every call, answering with typed objects that keep every field the API sent (`Get()`, `RawJson`, `ToJson()`).
- Typed options for every request, sent under the API's own names, with only the properties that are set; `AddExtraParam()` for a field the library has no property for yet.
- `decimal` for every amount, read with every place the API wrote and sent as a decimal string without trailing zeros, so no precision is lost and a computed amount is not refused for its places; `DateTimeOffset` for times and `DateOnly` for days.
- `Page<T>` for lists, with `NextPageAsync()` and `AutoPagingIteratorAsync()`, and `IteratorAsync()` on every paged list but webhook deliveries, whose `Page<T>` walks on with `AutoPagingIteratorAsync()`, for `await foreach`.
- An exception per kind of failure, all extending `VeliraPayException`: `AuthenticationException`, `PermissionException`, `NotFoundException`, `ConflictException`, `ValidationException`, `RateLimitException`, `ServerException`, `InvalidRequestException`, `UnexpectedResponseException`, `ConnectionException`, `SignatureVerificationException` and `InvalidArgumentException`.
- Retries of network errors, timeouts, rate limits and outages, with an `Idempotency-Key` on every write so a retried one is carried out once.
- `Webhook.ConstructEvent()` and `ConstructEventAsync()`, which check the signature, the second one sent for a day after a secret is rotated, and its age.
- `Asset` has `BTC_LIGHTNING`, `ETH_BASE`, `ETH_ARBITRUM` and `POL` too, and charges and coins read the `network_surcharge` the API sends, and charges its `payment_request`.
- An injectable `HttpClient`, for `IHttpClientFactory`, and no dependencies beyond .NET 10.
