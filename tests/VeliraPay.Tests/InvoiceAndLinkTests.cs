using VeliraPay.Tests.Support;
using static VeliraPay.Tests.Support.TestSupport;

namespace VeliraPay.Tests;

/// <summary>Invoices, payment links and coupons.</summary>
public sealed class InvoiceAndLinkTests
{
    [Fact]
    public void InvoiceDatesDoNotGuessTheMonthOrSupplyTodaysDate()
    {
        var invoice = new Invoice(Element(new JsonObject
        {
            ["due_at"] = "05/12/2027",
            ["paid_at"] = "09:45",
            ["expires_at"] = "2026-02-29T12:30:45Z",
            ["voided_at"] = "2026-11-20T24:00:00Z",
        }));

        Assert.Null(invoice.DueAt);
        Assert.Null(invoice.PaidAt);
        Assert.Null(invoice.ExpiresAt);
        Assert.Null(invoice.VoidedAt);
    }

    [Fact]
    public void InvoiceTimesAssumeUtcOnlyWhenNoOffsetIsGiven()
    {
        var invoice = new Invoice(Element(new JsonObject
        {
            ["due_at"] = "2028-02-29",
            ["created_at"] = "2028-02-28 09:00:00",
            ["sent_at"] = "2028-02-28T15:15:00.123456+05:30",
        }));

        Assert.Equal(new DateOnly(2028, 2, 29), invoice.DueAt);
        Assert.Equal(new DateTimeOffset(2028, 2, 28, 9, 0, 0, TimeSpan.Zero), invoice.CreatedAt);
        Assert.Equal(TimeSpan.FromMinutes(330), invoice.SentAt?.Offset);
        Assert.Equal(new DateTimeOffset(2028, 2, 28, 9, 45, 0, 123, 456, TimeSpan.Zero), invoice.SentAt);
    }

    [Fact]
    public async Task AnInvoiceIsCreatedWithItsDueDateAsADay()
    {
        var http = new MockHttp().Json(Data(Fixture("legacy_invoice")), 201);

        var invoice = await Client(http).Invoices.CreateAsync(new InvoiceCreateOptions
        {
            CustomerName = "Grace Hopper",
            CustomerEmail = "grace@example.com",
            Currency = Currency.USD,
            Items =
            [
                new InvoiceItemOptions { Description = "Consulting", Quantity = 10, UnitAmount = 100.00m },
                new InvoiceItemOptions { Description = "Hosting", Quantity = 2.5m, UnitAmount = 100.00m },
            ],
            DueAt = new DateOnly(2026, 10, 15),
            SuccessUrl = "https://example.com/orders/1042",
            CancelUrl = "https://example.com/checkout",
            SendEmail = true,
        });

        var request = http.LastRequest;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v1/invoices", request.Path);
        AssertJson(
            """
            {"customer_name":"Grace Hopper","customer_email":"grace@example.com","currency":"USD",
             "items":[{"description":"Consulting","quantity":"10","unit_amount":"100"},{"description":"Hosting","quantity":"2.5","unit_amount":"100"}],
             "due_at":"2026-10-15","success_url":"https://example.com/orders/1042","cancel_url":"https://example.com/checkout","send_email":true}
            """,
            request.Body);
        Assert.Equal("w7c2h5j9d3kx", invoice.Id);
    }

    [Fact]
    public async Task AnInvoiceIsCreatedWithBillingDetails()
    {
        var http = new MockHttp().Json(Data(Fixture("legacy_invoice")), 201);

        await Client(http).Invoices.CreateAsync(new InvoiceCreateOptions
        {
            CustomerName = "Grace Hopper",
            CustomerBusinessName = "Hopper Compilers Inc.",
            CustomerTaxId = "FR12345678901",
            CustomerAddress = new AddressOptions { Line1 = "1 Rue de Rivoli", City = "Paris", PostalCode = "75001", Country = "FR" },
            CollectBillingDetails = true,
            Currency = Currency.USD,
            Amount = 50.00m,
        });

        AssertJson(
            """
            {"customer_name":"Grace Hopper","customer_business_name":"Hopper Compilers Inc.","customer_tax_id":"FR12345678901",
             "customer_address":{"line1":"1 Rue de Rivoli","city":"Paris","postal_code":"75001","country":"FR"},
             "collect_billing_details":true,"currency":"USD","amount":"50"}
            """,
            http.LastRequest.Body);
    }

    [Fact]
    public async Task APaymentLinkIsCreatedAndUpdatedWithBillingDetailsCollected()
    {
        var http = new MockHttp().Json(Data(Fixture("payment_link")), 201).Json(Data(Fixture("payment_link")));
        var client = Client(http);

        await client.PaymentLinks.CreateAsync(new PaymentLinkCreateOptions { Title = "Tip jar", PricingType = PricingType.Open, Currency = Currency.USD, CollectBillingDetails = true });
        Assert.True(http.LastRequest.Json!["collect_billing_details"]!.GetValue<bool>());

        await client.PaymentLinks.UpdateAsync("p4n8r2t6y1ua", new PaymentLinkUpdateOptions { CollectBillingDetails = false });
        Assert.False(http.LastRequest.Json!["collect_billing_details"]!.GetValue<bool>());
    }

    [Fact]
    public async Task AnInvoiceAndPaymentLinkWithoutBillingDetailsReadThemAsNullAndFalse()
    {
        var http = new MockHttp().Json(Data(Fixture("legacy_invoice").With(("customer_business_name", null), ("customer_tax_id", null), ("customer_address", null), ("collect_billing_details", false))));

        var invoice = await Client(http).Invoices.RetrieveAsync("w7c2h5j9d3kx");

        Assert.Null(invoice.CustomerBusinessName);
        Assert.Null(invoice.CustomerTaxId);
        Assert.Null(invoice.CustomerAddress);
        Assert.False(invoice.CollectBillingDetails);
        Assert.False(new PaymentLink(Element(Json("""{"id":"p4n8r2t6y1ua"}"""))).CollectBillingDetails);
    }

    [Fact]
    public async Task AnInvoiceAndAPaymentLinkAreCreatedSayingWhoPaysTheProcessingFee()
    {
        var http = new MockHttp()
            .Json(Data(Fixture("legacy_invoice").With(("processing_fee_paid_by", "customer"))), 201)
            .Json(Data(Fixture("payment_link").With(("processing_fee_paid_by", "merchant"))), 201)
            .Json(Data(Fixture("payment_link").With(("processing_fee_paid_by", null))));
        var client = Client(http);

        var invoice = await client.Invoices.CreateAsync(new InvoiceCreateOptions { CustomerName = "Grace Hopper", Currency = Currency.USD, Amount = 50.00m, ProcessingFeePaidBy = FeePayer.Customer });
        Assert.Equal("""{"customer_name":"Grace Hopper","currency":"USD","amount":"50","processing_fee_paid_by":"customer"}""", http.LastRequest.Body);
        Assert.Equal(FeePayer.Customer, invoice.ProcessingFeePaidBy);

        var link = await client.PaymentLinks.CreateAsync(new PaymentLinkCreateOptions { Title = "Tip jar", PricingType = PricingType.Open, Currency = Currency.USD, ProcessingFeePaidBy = FeePayer.Merchant });
        Assert.Equal("merchant", http.LastRequest.Json!["processing_fee_paid_by"]!.GetValue<string>());
        Assert.Equal(FeePayer.Merchant, link.ProcessingFeePaidBy);

        var cleared = await client.PaymentLinks.UpdateAsync("p4n8r2t6y1ua", new PaymentLinkUpdateOptions { ProcessingFeePaidBy = null });
        Assert.Equal("""{"processing_fee_paid_by":null}""", http.LastRequest.Body);
        Assert.Null(cleared.ProcessingFeePaidBy);
    }

    [Fact]
    public void AnInvoiceAndAPaymentLinkThatSayNothingOfTheProcessingFeeFollowTheAccount()
    {
        Assert.Null(new Invoice(Element(Fixture("legacy_invoice"))).ProcessingFeePaidBy);
        Assert.Null(new PaymentLink(Element(Fixture("payment_link"))).ProcessingFeePaidBy);
    }

    [Fact]
    public async Task AnInvoiceIsReadIntoTypedProperties()
    {
        var http = new MockHttp().Json(Data(Fixture("legacy_invoice")));

        var invoice = await Client(http).Invoices.RetrieveAsync("w7c2h5j9d3kx");

        Assert.Equal("/v1/invoices/w7c2h5j9d3kx", http.LastRequest.Path);
        Assert.Equal("INV-0042", invoice.Number);
        Assert.Equal(InvoiceStatus.Open, invoice.Status);
        Assert.True(invoice.IsOpen);
        Assert.False(invoice.IsPaid || invoice.IsVoid);
        Assert.False(invoice.Overdue);
        Assert.Equal("Grace Hopper", invoice.CustomerName);
        Assert.Equal("grace@example.com", invoice.CustomerEmail);
        Assert.Equal("Hopper Compilers Inc.", invoice.CustomerBusinessName);
        Assert.Equal("FR12345678901", invoice.CustomerTaxId);
        Assert.NotNull(invoice.CustomerAddress);
        Assert.Equal("1 Rue de Rivoli", invoice.CustomerAddress.Line1);
        Assert.Equal("Paris", invoice.CustomerAddress.City);
        Assert.Equal("75001", invoice.CustomerAddress.PostalCode);
        Assert.Equal("FR", invoice.CustomerAddress.Country);
        Assert.True(invoice.CollectBillingDetails);
        Assert.Equal("Thanks for your business.", invoice.Memo);
        Assert.Equal(1250.00m, invoice.Amount);
        Assert.Equal("USD", invoice.Currency);
        Assert.Equal(2, invoice.Items.Count);
        Assert.Equal(2.5m, invoice.Items[1].Quantity);
        Assert.Equal(100.00m, invoice.Items[1].UnitAmount);
        Assert.Equal(250.00m, invoice.Items[1].Total);
        Assert.Null(invoice.Items[1].TaxRate);
        Assert.Null(invoice.Subtotal);
        Assert.Null(invoice.Discount);
        Assert.Null(invoice.DiscountPercent);
        Assert.Null(invoice.Tax);
        Assert.Equal(new DateOnly(2026, 10, 15), invoice.DueAt);
        Assert.Equal(Utc("2026-10-31T23:59:59Z"), invoice.ExpiresAt);
        Assert.Equal("https://velirapay.com/i/w7c2h5j9d3kx", invoice.HostedUrl);
        Assert.Equal("https://velirapay.com/i/w7c2h5j9d3kx/document", invoice.DocumentUrl);
        Assert.Equal("https://example.com/orders/1042", invoice.SuccessUrl);
        Assert.Null(invoice.CancelUrl);
        Assert.Equal("Thanks, Grace. Your receipt is on its way.", invoice.SuccessMessage);
        Assert.Equal([new InvoiceCharge("m2q7w4e9r1ty", "expired", "ETH")], invoice.Charges);
        Assert.Equal(Utc("2026-09-21T08:00:00Z"), invoice.SentAt);
        Assert.Null(invoice.PaidAt);
    }

    [Fact]
    public async Task AnInvoiceIsCreatedWithTaxOnItsLinesAndADiscountAsDecimalStrings()
    {
        var http = new MockHttp()
            .Json(Data(Fixture("legacy_invoice").With(("amount", "1305.00"), ("subtotal", "1250.00"), ("discount", "125.00"), ("discount_percent", "10.00"), ("tax", "180.00"))), 201)
            .Json(Data(Fixture("legacy_invoice").With(("amount", "1299.00"), ("subtotal", "1250.00"), ("discount", "50.00"), ("tax", "99.00"))), 201);
        var client = Client(http);

        var invoice = await client.Invoices.CreateAsync(new InvoiceCreateOptions
        {
            CustomerName = "Grace Hopper",
            Currency = Currency.USD,
            Items =
            [
                new InvoiceItemOptions { Description = "Consulting", Quantity = 10, UnitAmount = 100.00m, TaxRate = 20.00m },
                new InvoiceItemOptions { Description = "Hosting", Quantity = 2.5m, UnitAmount = 100.00m },
            ],
            DiscountPercent = 10.00m,
        });

        Assert.Equal(
            """{"customer_name":"Grace Hopper","currency":"USD","items":[{"description":"Consulting","quantity":"10","unit_amount":"100","tax_rate":"20"},{"description":"Hosting","quantity":"2.5","unit_amount":"100"}],"discount_percent":"10"}""",
            http.LastRequest.Body);
        Assert.Equal(1305.00m, invoice.Amount);
        Assert.Equal(1250.00m, invoice.Subtotal);
        Assert.Equal(125.00m, invoice.Discount);
        Assert.Equal(10.00m, invoice.DiscountPercent);
        Assert.Equal(180.00m, invoice.Tax);

        var fixedDiscount = await client.Invoices.CreateAsync(new InvoiceCreateOptions
        {
            CustomerName = "Grace Hopper",
            Currency = Currency.USD,
            Items = [new InvoiceItemOptions { Description = "Consulting", Quantity = 1, UnitAmount = 1250.00m, TaxRate = 8.25m }, new InvoiceItemOptions { Description = "Setup", Quantity = 1, UnitAmount = 0m, TaxRate = 0m }],
            DiscountAmount = 50.00m,
        });

        Assert.Equal(
            """{"customer_name":"Grace Hopper","currency":"USD","items":[{"description":"Consulting","quantity":"1","unit_amount":"1250","tax_rate":"8.25"},{"description":"Setup","quantity":"1","unit_amount":"0","tax_rate":"0"}],"discount_amount":"50"}""",
            http.LastRequest.Body);
        Assert.Equal(50.00m, fixedDiscount.Discount);
        Assert.Null(fixedDiscount.DiscountPercent);
        Assert.Equal(99.00m, fixedDiscount.Tax);
    }

    [Fact]
    public void AnInvoiceFromBeforeTaxAndDiscountsReadsThemAsNull()
    {
        var attributes = Fixture("legacy_invoice").Without("subtotal", "discount", "discount_percent", "tax");
        attributes["items"] = new JsonArray([.. attributes["items"]!.AsArray().Select(item => item!.AsObject().Without("tax_rate"))]);

        var invoice = new Invoice(Element(attributes));

        Assert.Null(invoice.Subtotal);
        Assert.Null(invoice.Discount);
        Assert.Null(invoice.DiscountPercent);
        Assert.Null(invoice.Tax);
        Assert.All(invoice.Items, item => Assert.Null(item.TaxRate));
        Assert.Equal(1250.00m, invoice.Amount);
    }

    [Fact]
    public async Task AnInvoiceIsCreatedForAUsernameAloneWithAnExpiryInUtcAndAMessage()
    {
        var http = new MockHttp().Json(Data(Fixture("legacy_invoice").With(("customer_name", "buyer_1042"), ("customer_email", null))), 201);

        var invoice = await Client(http).Invoices.CreateAsync(new InvoiceCreateOptions
        {
            CustomerName = "buyer_1042",
            Currency = Currency.EUR,
            Amount = 150.00m,
            ExpiresAt = new DateTimeOffset(2026, 10, 31, 20, 0, 0, TimeSpan.FromHours(2)),
            SuccessMessage = "Thanks, your order is on its way.",
        });

        Assert.Equal(
            """{"customer_name":"buyer_1042","currency":"EUR","amount":"150","expires_at":"2026-10-31T18:00:00+00:00","success_message":"Thanks, your order is on its way."}""",
            http.LastRequest.Body);
        Assert.Equal("buyer_1042", invoice.CustomerName);
        Assert.Null(invoice.CustomerEmail);
    }

    [Fact]
    public void AnInvoiceFromBeforeExpiriesAndMessagesReadsThemAsNull()
    {
        var invoice = new Invoice(Element(Fixture("legacy_invoice").Without("expires_at", "success_message")));

        Assert.Null(invoice.ExpiresAt);
        Assert.Null(invoice.SuccessMessage);
        Assert.Equal("Grace Hopper", invoice.CustomerName);
    }

    [Fact]
    public async Task AnInvoiceIsSentAndVoided()
    {
        var http = new MockHttp().Json(Data(Fixture("legacy_invoice"))).Json(Data(Fixture("legacy_invoice").With(("status", "void"))));
        var client = Client(http);

        await client.Invoices.SendAsync("w7c2h5j9d3kx");

        Assert.Equal(HttpMethod.Post, http.LastRequest.Method);
        Assert.Equal("/v1/invoices/w7c2h5j9d3kx/send", http.LastRequest.Path);

        var invoice = await client.Invoices.VoidAsync("w7c2h5j9d3kx");

        Assert.Equal(HttpMethod.Post, http.LastRequest.Method);
        Assert.Equal("/v1/invoices/w7c2h5j9d3kx/void", http.LastRequest.Path);
        Assert.True(invoice.IsVoid);
    }

    [Fact]
    public async Task InvoicesAreListedByStatusAndOverdueOnesOnTheirOwn()
    {
        var http = new MockHttp().Json(ListResponse([Fixture("legacy_invoice")])).Json(ListResponse([]));
        var client = Client(http);

        var page = await client.Invoices.ListAsync(new InvoiceListOptions { Status = InvoiceStatus.Open });

        Assert.Equal("status=open", http.LastRequest.Query);
        Assert.IsType<Invoice>(Assert.Single(page));

        var empty = await client.Invoices.ListAsync(new InvoiceListOptions { Overdue = true, Search = "grace@example.com" });

        Assert.Equal(new Dictionary<string, string> { ["overdue"] = "1", ["search"] = "grace@example.com" }, http.LastRequest.QueryParameters);
        Assert.True(empty.IsEmpty);
    }

    [Fact]
    public async Task APaymentLinkIsCreatedWithItsDatesSentAsTimestamps()
    {
        var http = new MockHttp().Json(Data(Fixture("payment_link")), 201);

        var link = await Client(http).PaymentLinks.CreateAsync(new PaymentLinkCreateOptions
        {
            Title = "Tip jar",
            PricingType = PricingType.Open,
            Currency = Currency.USD,
            SuggestedAmounts = [5.00m, 10.00m, 25.00m],
            AcceptedAssets = [Asset.BTC, "ETH"],
            CustomFields = [new CheckoutQuestionOptions { Label = "Message", Required = false }],
            ExpiresAt = new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero),
        });

        var request = http.LastRequest;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v1/payment-links", request.Path);
        Assert.Equal(
            """{"title":"Tip jar","pricing_type":"open","currency":"USD","suggested_amounts":["5","10","25"],"accepted_assets":["BTC","ETH"],"custom_fields":[{"label":"Message","required":false}],"expires_at":"2026-12-31T23:59:59+00:00"}""",
            request.Body);
        Assert.Equal("p4n8r2t6y1ua", link.Id);
    }

    [Fact]
    public async Task TimesInAnotherOffsetAreSentAsTheSameMomentInUtc()
    {
        var http = new MockHttp().Json(Data(Fixture("payment_link")), 201).Json(Data(Fixture("coupon"))).Json(ListResponse([]));
        var client = Client(http);

        await client.PaymentLinks.CreateAsync(new PaymentLinkCreateOptions
        {
            Title = "Tip jar",
            PricingType = PricingType.Open,
            Currency = Currency.USD,
            ExpiresAt = new DateTimeOffset(2027, 1, 1, 1, 30, 0, TimeSpan.FromHours(3)),
        });

        Assert.Equal("2026-12-31T22:30:00+00:00", http.LastRequest.Json!["expires_at"]!.GetValue<string>());

        await client.Coupons.UpdateAsync("SPRING10", new CouponUpdateOptions { ExpiresAt = new DateTimeOffset(2026, 12, 31, 18, 59, 59, TimeSpan.FromHours(-5)) });

        Assert.Equal("""{"expires_at":"2026-12-31T23:59:59+00:00"}""", http.LastRequest.Body);

        var options = new ChargeListOptions { CreatedFrom = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.FromHours(5.5)) };
        options.AddExtraParam("since", new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.FromHours(-8)));
        await client.Charges.ListAsync(options);

        Assert.Equal(new Dictionary<string, string> { ["created_from"] = "2026-10-31T18:30:00+00:00", ["since"] = "2026-11-02T08:00:00+00:00" }, http.LastRequest.QueryParameters);
    }

    [Fact]
    public async Task TypedQuestionsAreSentWithTheirSettings()
    {
        var http = new MockHttp().Json(Data(Fixture("payment_link")), 201).Json(Data(Fixture("payment_link")));
        var client = Client(http);

        await client.PaymentLinks.CreateAsync(new PaymentLinkCreateOptions
        {
            Title = "Tip jar",
            PricingType = PricingType.Open,
            Currency = Currency.USD,
            CustomFields =
            [
                new CheckoutQuestionOptions { Label = "Plan", Type = QuestionType.Select, Required = true, Options = ["Monthly", "Yearly"] },
                new CheckoutQuestionOptions { Label = "Order number", Type = QuestionType.Text, Pattern = "ORD-[0-9]{6}", PatternHint = "Write it as ORD-123456." },
                new CheckoutQuestionOptions { Label = "Message" },
            ],
        });

        Assert.Equal(
            """[{"label":"Plan","type":"select","required":true,"options":["Monthly","Yearly"]},{"label":"Order number","type":"text","pattern":"ORD-[0-9]{6}","pattern_hint":"Write it as ORD-123456."},{"label":"Message"}]""",
            http.LastRequest.Json!["custom_fields"]!.ToJsonString());

        await client.PaymentLinks.UpdateAsync("p4n8r2t6y1ua", new PaymentLinkUpdateOptions
        {
            CustomFields = [new CheckoutQuestionOptions { Label = "Seats", Type = QuestionType.Number, Min = "1", Max = "20" }],
        });

        Assert.Equal("""{"custom_fields":[{"label":"Seats","type":"number","min":"1","max":"20"}]}""", http.LastRequest.Body);
    }

    [Fact]
    public async Task AQuestionSavedBeforeTypesReadsAsShortText()
    {
        var http = new MockHttp().Json(Data(Fixture("payment_link").With(("custom_fields", JsonNode.Parse("""[{"label":"Message","required":false}]""")))));

        var link = await Client(http).PaymentLinks.RetrieveAsync("p4n8r2t6y1ua");

        Assert.Equal([new CheckoutQuestion("Message", false)], link.CustomFields);
        Assert.Equal(QuestionType.Text, link.CustomFields[0].Type);
        Assert.Null(link.CustomFields[0].Options);
    }

    [Fact]
    public async Task APaymentLinkIsReadIntoTypedProperties()
    {
        var http = new MockHttp().Json(Data(Fixture("payment_link")));

        var link = await Client(http).PaymentLinks.RetrieveAsync("p4n8r2t6y1ua");

        Assert.Equal("/v1/payment-links/p4n8r2t6y1ua", http.LastRequest.Path);
        Assert.Equal("Tip jar", link.Title);
        Assert.Equal("Support the project.", link.Description);
        Assert.Equal(PricingType.Open, link.PricingType);
        Assert.False(link.HasFixedAmount);
        Assert.Null(link.Amount);
        Assert.Equal([5.00m, 10.00m, 25.00m], link.SuggestedAmounts);
        Assert.Equal(1.00m, link.MinAmount);
        Assert.Equal(500.00m, link.MaxAmount);
        Assert.Null(link.AcceptedAssets);
        Assert.True(link.IsActive);
        Assert.False(link.IsArchived);
        Assert.Equal("https://example.com/thanks", link.SuccessUrl);
        Assert.True(link.CollectName);
        Assert.False(link.RequireEmail);
        Assert.True(link.CollectBillingDetails);
        Assert.Equal(2, link.CustomFields.Count);
        var message = link.CustomFields[0];
        Assert.Equal(("Message", QuestionType.Textarea, false), (message.Label, message.Type, message.Required));
        Assert.Equal("Say something nice", message.Placeholder);
        Assert.Null(message.Help);
        Assert.Null(message.Options);
        Assert.Null(message.Min);
        Assert.Equal("500", message.Max);
        Assert.Null(message.Pattern);
        Assert.Null(message.PatternHint);
        var plan = link.CustomFields[1];
        Assert.Equal(("Plan", QuestionType.Select, true), (plan.Label, plan.Type, plan.Required));
        Assert.Equal("You can change it later.", plan.Help);
        Assert.Equal(["Monthly", "Yearly"], plan.Options);
        Assert.Equal("Thank you!", link.SuccessMessage);
        Assert.Null(link.ExpiresAt);
        Assert.Equal(100, link.MaxPayments);
        Assert.True(link.AcceptingPayments);
        Assert.Equal(12, link.ViewsCount);
        Assert.Equal("https://velirapay.com/pay/p4n8r2t6y1ua", link.CheckoutUrl);
        Assert.Equal(Utc("2026-09-02T08:30:00Z"), link.UpdatedAt);
    }

    [Fact]
    public async Task APaymentLinkIsUpdatedWithNullSentAsIs()
    {
        var http = new MockHttp().Json(Data(Fixture("payment_link").With(("title", "Coffee"))));

        var link = await Client(http).PaymentLinks.UpdateAsync("p4n8r2t6y1ua", new PaymentLinkUpdateOptions { Title = "Coffee", AcceptedAssets = null });

        var request = http.LastRequest;
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/v1/payment-links/p4n8r2t6y1ua", request.Path);
        Assert.Equal("""{"title":"Coffee","accepted_assets":null}""", request.Body);
        Assert.Equal("Coffee", link.Title);
    }

    [Fact]
    public async Task APaymentLinkIsArchivedAndRestored()
    {
        var http = new MockHttp().Json(Data(Fixture("payment_link").With(("status", "archived")))).Json(Data(Fixture("payment_link")));
        var client = Client(http);

        var archived = await client.PaymentLinks.ArchiveAsync("p4n8r2t6y1ua");

        Assert.Equal(HttpMethod.Post, http.LastRequest.Method);
        Assert.Equal("/v1/payment-links/p4n8r2t6y1ua/archive", http.LastRequest.Path);
        Assert.True(archived.IsArchived);

        var restored = await client.PaymentLinks.RestoreAsync("p4n8r2t6y1ua");

        Assert.Equal(HttpMethod.Delete, http.LastRequest.Method);
        Assert.Equal("/v1/payment-links/p4n8r2t6y1ua/archive", http.LastRequest.Path);
        Assert.True(restored.IsActive);
    }

    [Fact]
    public async Task PaymentLinksAreListed()
    {
        var http = new MockHttp().Json(ListResponse([Fixture("payment_link")]));

        var page = await Client(http).PaymentLinks.ListAsync(new PaymentLinkListOptions { PerPage = 10 });

        Assert.Equal("per_page=10", http.LastRequest.Query);
        Assert.IsType<PaymentLink>(Assert.Single(page));
    }

    [Fact]
    public async Task ACouponIsCreatedWithItsExpirySentAsATimestamp()
    {
        var http = new MockHttp().Json(Data(Fixture("coupon")), 201);

        var coupon = await Client(http).Coupons.CreateAsync(new CouponCreateOptions
        {
            Code = "spring10",
            PercentOff = 10m,
            MaxRedemptions = 100,
            OncePerCustomer = true,
            PaymentLinks = ["p4n8r2t6y1ua"],
            ExpiresAt = new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero),
        }, new RequestOptions { IdempotencyKey = "spring-sale" });

        var request = http.LastRequest;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v1/coupons", request.Path);
        Assert.Equal("spring-sale", request.Header("Idempotency-Key"));
        Assert.Equal(
            """{"code":"spring10","percent_off":"10","max_redemptions":100,"once_per_customer":true,"payment_links":["p4n8r2t6y1ua"],"expires_at":"2026-12-31T23:59:59+00:00"}""",
            request.Body);
        Assert.Equal("SPRING10", coupon.Code);
    }

    [Fact]
    public async Task ACouponIsReadIntoTypedProperties()
    {
        var http = new MockHttp().Json(Data(Fixture("coupon")));

        var coupon = await Client(http).Coupons.RetrieveAsync("spring10");

        Assert.Equal("/v1/coupons/spring10", http.LastRequest.Path);
        Assert.Equal("SPRING10", coupon.Id);
        Assert.Equal("SPRING10", coupon.Code);
        Assert.True(coupon.IsPercentage);
        Assert.Equal(10.00m, coupon.PercentOff);
        Assert.Null(coupon.AmountOff);
        Assert.Null(coupon.Currency);
        Assert.Null(coupon.MinAmount);
        Assert.Equal(100, coupon.MaxRedemptions);
        Assert.Equal(4, coupon.TimesRedeemed);
        Assert.True(coupon.OncePerCustomer);
        Assert.Equal(["p4n8r2t6y1ua"], coupon.PaymentLinks);
        Assert.True(coupon.Active);
        Assert.Equal(Utc("2026-12-31T23:59:59Z"), coupon.ExpiresAt);
        Assert.Equal(Utc("2026-10-15T09:30:00Z"), coupon.UpdatedAt);
    }

    [Fact]
    public async Task AnAmountOffCouponNamesItsCurrency()
    {
        var http = new MockHttp().Json(Data(Fixture("coupon").With(("percent_off", null), ("amount_off", "5.00"), ("currency", "EUR"), ("min_amount", "20.00"))));

        var coupon = await Client(http).Coupons.RetrieveAsync("SPRING10");

        Assert.False(coupon.IsPercentage);
        Assert.Equal(5.00m, coupon.AmountOff);
        Assert.Equal("EUR", coupon.Currency);
        Assert.Equal(20.00m, coupon.MinAmount);
    }

    [Fact]
    public async Task ACouponsLimitsAreUpdated()
    {
        var http = new MockHttp().Json(Data(Fixture("coupon").With(("active", false), ("payment_links", new JsonArray()))));

        var coupon = await Client(http).Coupons.UpdateAsync("SPRING10", new CouponUpdateOptions { Active = false, PaymentLinks = [], ExpiresAt = null });

        var request = http.LastRequest;
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/v1/coupons/SPRING10", request.Path);
        Assert.Equal("""{"active":false,"payment_links":[],"expires_at":null}""", request.Body);
        Assert.False(coupon.Active);
        Assert.Empty(coupon.PaymentLinks);
    }

    [Fact]
    public async Task CouponsAreListed()
    {
        var http = new MockHttp().Json(ListResponse([Fixture("coupon")]));

        var page = await Client(http).Coupons.ListAsync(new CouponListOptions { PerPage = 10 });

        Assert.Equal("/v1/coupons", http.LastRequest.Path);
        Assert.Equal("per_page=10", http.LastRequest.Query);
        Assert.IsType<Coupon>(Assert.Single(page));
    }

    [Fact]
    public async Task ACouponIsDeleted()
    {
        var http = new MockHttp().Empty();

        await Client(http).Coupons.DeleteAsync("SPRING10");

        Assert.Equal(HttpMethod.Delete, http.LastRequest.Method);
        Assert.Equal("/v1/coupons/SPRING10", http.LastRequest.Path);
        Assert.Null(http.LastRequest.Body);
    }
}
