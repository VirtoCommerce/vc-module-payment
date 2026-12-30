using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using VirtoCommerce.PaymentModule.Core.Model;
using VirtoCommerce.PaymentModule.Core.Model.Search;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.PaymentModule.Core.Services;
using VirtoCommerce.PaymentModule.Data.Services;
using VirtoCommerce.PaymentModule.Model.Requests;
using Xunit;

namespace VirtoCommerce.Payment.Tests.StoredCredentials;

public class StoredPaymentMethodManagerTests
{
    private const string StoreId = "store-1";
    private const string CustomerId = "customer-1";
    private const string MethodCode = "TestStoredCard";
    private const string PlainMethodCode = "TestPlain";

    private readonly List<StoredPaymentMethod> _cards = [];
    private readonly List<StoredPaymentMethod> _saved = [];
    private readonly List<IStoredPaymentMethodUsageProvider> _usageProviders = [];
    private readonly List<IStoredPaymentRequirementProvider> _requirementProviders = [];
    private readonly TestStoredCardPaymentMethod _connector = new(MethodCode);
    private readonly Mock<IStoredPaymentMethodService> _storedPaymentMethodService = new();
    private readonly Mock<IStoredPaymentMethodSearchService> _storedPaymentMethodSearchService = new();
    private readonly Mock<IPaymentMethodsSearchService> _paymentMethodsSearchService = new();

    public StoredPaymentMethodManagerTests()
    {
        _storedPaymentMethodService
            .Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((IList<string> ids, string _, bool _) => _cards.Where(x => ids.Contains(x.Id)).ToList());
        _storedPaymentMethodService
            .Setup(x => x.SaveChangesAsync(It.IsAny<IList<StoredPaymentMethod>>()))
            .Callback<IList<StoredPaymentMethod>>(_saved.AddRange)
            .Returns(Task.CompletedTask);
        _storedPaymentMethodSearchService
            .Setup(x => x.SearchAsync(It.IsAny<StoredPaymentMethodSearchCriteria>(), It.IsAny<bool>()))
            .ReturnsAsync((StoredPaymentMethodSearchCriteria criteria, bool _) => new StoredPaymentMethodSearchResult
            {
                Results = _cards.Where(x => x.CustomerId == criteria.CustomerId && x.StoreId == criteria.StoreId).ToList(),
            });
        _paymentMethodsSearchService
            .Setup(x => x.SearchAsync(It.IsAny<PaymentMethodsSearchCriteria>(), It.IsAny<bool>()))
            .ReturnsAsync((PaymentMethodsSearchCriteria criteria, bool _) => new PaymentMethodsSearchResult
            {
                Results = criteria.Codes.Contains(MethodCode) ? [_connector] : criteria.Codes.Contains(PlainMethodCode) ? [new TestPaymentMethod(PlainMethodCode)] : [],
            });
    }

    private StoredPaymentMethodManager Manager => new(
        _storedPaymentMethodService.Object,
        _storedPaymentMethodSearchService.Object,
        _paymentMethodsSearchService.Object,
        _usageProviders,
        _requirementProviders);

    private static StoredPaymentContext Context => new()
    {
        StoreId = StoreId,
        CustomerId = CustomerId,
        PaymentMethodCode = MethodCode,
        OrderId = "order-1",
        PaymentId = "payment-1",
    };

    private StoredPaymentMethod Card(string id, string customerId = CustomerId, string status = StoredPaymentMethodStatus.Active, bool isDefault = false, string token = null, string organizationId = null)
    {
        var card = TestStoredCardPaymentMethod.ProviderCard(token ?? $"token-{id}");
        card.Id = id;
        card.StoreId = StoreId;
        card.CustomerId = customerId;
        card.PaymentMethodCode = MethodCode;
        card.Status = status;
        card.IsDefault = isDefault;
        card.OrganizationId = organizationId;
        card.CreatedDate = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        _cards.Add(card);
        return card;
    }

    private static PostProcessPaymentRequest PaymentRequest(params (string Key, string Value)[] parameters)
    {
        var values = new NameValueCollection();
        foreach (var (key, value) in parameters)
        {
            values[key] = value;
        }

        return new PostProcessPaymentRequest { Parameters = values };
    }

    // Preparing a payment

    [Fact]
    public async Task Prepare_ReadsSaveCardRequestAndConsent()
    {
        var request = PaymentRequest(
            (StoredCredentialParameterNames.StoreForFutureUse, "true"),
            (StoredCredentialParameterNames.ConsentId, "consent-1"));

        var result = await Manager.PrepareAsync(request, Context);

        result.IsSuccess.Should().BeTrue();
        request.StoreForFutureUse.Should().BeTrue();
        request.ConsentId.Should().Be("consent-1");
        request.StoredCredentialUsage.Should().Be(StoredCredentialUsage.Recurring, "a card saved with a consent pays recurring orders");
        request.StoredPaymentMethod.Should().BeNull();
        request.StoredCredentialCustomerId.Should().Be(CustomerId, "the payment method saves the card for the customer who pays");
    }

    [Fact]
    public async Task Prepare_SaveCardWithoutConsent_IsCardOnFile()
    {
        var request = PaymentRequest((StoredCredentialParameterNames.StoreForFutureUse, "true"));

        await Manager.PrepareAsync(request, Context);

        request.StoredCredentialUsage.Should().Be(StoredCredentialUsage.CardOnFile);
    }

    [Fact]
    public async Task Prepare_GuestPayment_NeverSavesTheCard()
    {
        var request = PaymentRequest((StoredCredentialParameterNames.StoreForFutureUse, "true"));
        var context = Context;
        context.CustomerId = null;

        await Manager.PrepareAsync(request, context);

        request.StoreForFutureUse.Should().BeFalse();
        request.StoredCredentialCustomerId.Should().BeNull();
    }

    [Fact]
    public async Task Prepare_MethodThatCannotSaveCards_SavesNoCard()
    {
        var request = PaymentRequest((StoredCredentialParameterNames.StoreForFutureUse, "true"));
        var context = Context;
        context.PaymentMethodCode = PlainMethodCode;

        var result = await Manager.PrepareAsync(request, context);

        result.IsSuccess.Should().BeTrue("the payment itself goes on");
        request.StoreForFutureUse.Should().BeFalse("the payment method has nowhere to save the card");
    }

    [Fact]
    public async Task Prepare_MethodThatCannotSaveCards_RefusesASavedCard()
    {
        Card("card-1");
        var request = PaymentRequest((StoredCredentialParameterNames.StoredPaymentMethodId, "card-1"));
        var context = Context;
        context.PaymentMethodCode = PlainMethodCode;

        var result = await Manager.PrepareAsync(request, context);

        result.IsSuccess.Should().BeFalse();
        request.StoredPaymentMethod.Should().BeNull();
    }

    [Fact]
    public async Task Prepare_SavedCard_IsResolvedOntoTheRequest()
    {
        var card = Card("card-1");
        var request = PaymentRequest((StoredCredentialParameterNames.StoredPaymentMethodId, "card-1"));

        var result = await Manager.PrepareAsync(request, Context);

        result.IsSuccess.Should().BeTrue();
        request.StoredPaymentMethod.Should().BeSameAs(card);
        request.StoreForFutureUse.Should().BeFalse("a saved card is not saved again");
    }

    [Theory]
    [InlineData("someone-else", StoredPaymentMethodStatus.Active, MethodCode)]
    [InlineData(CustomerId, StoredPaymentMethodStatus.Revoked, MethodCode)]
    [InlineData(CustomerId, StoredPaymentMethodStatus.NeedsUpdate, MethodCode)]
    [InlineData(CustomerId, StoredPaymentMethodStatus.Active, "OtherConnector")]
    public async Task Prepare_CardThatCannotPay_IsRefused(string owner, string status, string paymentMethodCode)
    {
        var card = Card("card-1", owner, status);
        card.PaymentMethodCode = paymentMethodCode;
        var request = PaymentRequest((StoredCredentialParameterNames.StoredPaymentMethodId, "card-1"));

        var result = await Manager.PrepareAsync(request, Context);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrEmpty();
        request.StoredPaymentMethod.Should().BeNull();
    }

    [Fact]
    public async Task Prepare_ExpiredCard_IsRefused()
    {
        var card = Card("card-1");
        card.ExpirationYear = 2020;
        var request = PaymentRequest((StoredCredentialParameterNames.StoredPaymentMethodId, "card-1"));

        var result = await Manager.PrepareAsync(request, Context);

        result.IsSuccess.Should().BeFalse();
    }

    // A payment the order requires to save the card

    [Fact]
    public async Task Prepare_CardSavedInAnotherStore_IsRefused()
    {
        Card("card-1").StoreId = "store-2";
        var request = PaymentRequest((StoredCredentialParameterNames.StoredPaymentMethodId, "card-1"));

        var result = await Manager.PrepareAsync(request, Context);

        result.IsSuccess.Should().BeFalse();
        request.StoredPaymentMethod.Should().BeNull();
    }

    private void RequireCardSaving(string consentId = "subscription-consent")
    {
        var provider = new Mock<IStoredPaymentRequirementProvider>();
        provider
            .Setup(x => x.GetRequirementAsync(It.Is<StoredPaymentContext>(c => c.OrderId == "order-1")))
            .ReturnsAsync(StoredPaymentRequirement.Required(consentId, "A subscription will charge this card."));
        _requirementProviders.Add(provider.Object);
    }

    [Fact]
    public async Task GetRequirement_NoProviders_IsNotRequired()
    {
        var requirement = await Manager.GetRequirementAsync(Context);

        requirement.IsRequired.Should().BeFalse();
    }

    [Fact]
    public async Task GetRequirement_FirstProviderThatRequires_Wins()
    {
        var notRequired = new Mock<IStoredPaymentRequirementProvider>();
        notRequired.Setup(x => x.GetRequirementAsync(It.IsAny<StoredPaymentContext>())).ReturnsAsync(StoredPaymentRequirement.NotRequired);
        _requirementProviders.Add(notRequired.Object);
        RequireCardSaving("consent-a");

        var requirement = await Manager.GetRequirementAsync(Context);

        requirement.IsRequired.Should().BeTrue();
        requirement.ConsentId.Should().Be("consent-a");
    }

    [Fact]
    public async Task Prepare_RequiredByOrder_SavesTheCardEvenWhenTheStorefrontDidNotAsk()
    {
        RequireCardSaving();
        var request = PaymentRequest((StoredCredentialParameterNames.StoreForFutureUse, "false"));

        var result = await Manager.PrepareAsync(request, Context);

        result.IsSuccess.Should().BeTrue();
        request.StoreForFutureUse.Should().BeTrue("the order's subscription will charge the card later");
        request.ConsentId.Should().Be("subscription-consent");
        request.StoredCredentialUsage.Should().Be(StoredCredentialUsage.Recurring);
    }

    [Fact]
    public async Task Prepare_RequiredByOrder_KeepsTheConsentTheStorefrontSent()
    {
        RequireCardSaving();
        var request = PaymentRequest(
            (StoredCredentialParameterNames.StoreForFutureUse, "true"),
            (StoredCredentialParameterNames.ConsentId, "consent-from-checkout"));

        await Manager.PrepareAsync(request, Context);

        request.ConsentId.Should().Be("consent-from-checkout");
    }

    [Fact]
    public async Task Prepare_RequiredByOrder_GuestCannotPay()
    {
        RequireCardSaving();
        var request = PaymentRequest();
        var context = Context;
        context.CustomerId = null;

        var result = await Manager.PrepareAsync(request, context);

        result.IsSuccess.Should().BeFalse("a guest has no account to keep the card the order needs");
        request.StoreForFutureUse.Should().BeFalse();
    }

    [Fact]
    public async Task Prepare_RequiredByOrder_SavedCardPaysWithoutSavingAgain()
    {
        RequireCardSaving();
        var card = Card("card-1");
        var request = PaymentRequest((StoredCredentialParameterNames.StoredPaymentMethodId, "card-1"));

        var result = await Manager.PrepareAsync(request, Context);

        result.IsSuccess.Should().BeTrue();
        request.StoredPaymentMethod.Should().BeSameAs(card);
        request.StoreForFutureUse.Should().BeFalse();
    }

    // Recording a card after a payment

    [Fact]
    public async Task SaveFromPayment_NewCard_IsRecordedForTheCustomerAndOrder()
    {
        var request = new PostProcessPaymentRequest { StoreForFutureUse = true, ConsentId = "consent-1", StoredCredentialUsage = StoredCredentialUsage.Recurring };
        var result = new PostProcessPaymentRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard() };

        var card = await Manager.SaveFromPaymentAsync(request, result, Context);

        card.Should().NotBeNull();
        _saved.Should().ContainSingle().Which.Should().BeSameAs(card);
        card.CustomerId.Should().Be(CustomerId);
        card.StoreId.Should().Be(StoreId);
        card.PaymentMethodCode.Should().Be(MethodCode);
        card.InitialOrderId.Should().Be("order-1");
        card.InitialPaymentId.Should().Be("payment-1");
        card.ConsentId.Should().Be("consent-1");
        card.Usage.Should().Be(StoredCredentialUsage.Recurring);
        card.Status.Should().Be(StoredPaymentMethodStatus.Active);
        card.IsDefault.Should().BeTrue("it is the customer's first card");
        card.LastUsedDate.Should().NotBeNull();
    }

    [Fact]
    public async Task SaveFromPayment_CardReturnedUnderAnotherCode_BelongsToThePaymentMethodPaidWith()
    {
        // e.g. a vault method that forwards the payment to a gateway connector, which reports its own code
        var providerCard = TestStoredCardPaymentMethod.ProviderCard();
        providerCard.PaymentMethodCode = "GatewayPaymentMethod";
        var result = new PostProcessPaymentRequestResult { IsSuccess = true, StoredPaymentMethod = providerCard };

        var card = await Manager.SaveFromPaymentAsync(new PostProcessPaymentRequest { StoreForFutureUse = true }, result, Context);

        card.PaymentMethodCode.Should().Be(MethodCode);
    }

    [Fact]
    public async Task SaveFromPayment_SecondCard_IsNotTheDefault()
    {
        Card("card-1", isDefault: true);
        var result = new PostProcessPaymentRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-new") };

        var card = await Manager.SaveFromPaymentAsync(new PostProcessPaymentRequest(), result, Context);

        card.IsDefault.Should().BeFalse();
    }

    [Fact]
    public async Task SaveFromPayment_SameCardAgain_UpdatesTheExistingRecord()
    {
        var existing = Card("card-1", status: StoredPaymentMethodStatus.Revoked, token: "token-1");
        var result = new PostProcessPaymentRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-1") };

        var card = await Manager.SaveFromPaymentAsync(new PostProcessPaymentRequest { ConsentId = "consent-2" }, result, Context);

        card.Should().BeSameAs(existing);
        card.Status.Should().Be(StoredPaymentMethodStatus.Active);
        card.ConsentId.Should().Be("consent-2");
        card.LastUsedDate.Should().NotBeNull();
    }

    [Fact]
    public async Task SaveFromPayment_PaidWithSavedCard_MarksItUsed()
    {
        var card = Card("card-1");
        var request = new PostProcessPaymentRequest { StoredPaymentMethod = card };

        var recorded = await Manager.SaveFromPaymentAsync(request, new PostProcessPaymentRequestResult { IsSuccess = true }, Context);

        recorded.Should().BeSameAs(card);
        card.LastUsedDate.Should().NotBeNull();
        _saved.Should().ContainSingle();
    }

    [Fact]
    public async Task SaveFromPayment_FailedPayment_RecordsNothing()
    {
        var result = new PostProcessPaymentRequestResult { IsSuccess = false, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard() };

        var card = await Manager.SaveFromPaymentAsync(new PostProcessPaymentRequest { StoreForFutureUse = true }, result, Context);

        card.Should().BeNull();
        _saved.Should().BeEmpty();
    }

    [Fact]
    public async Task MarkUsed_KeepsTheFirstNetworkTransactionId()
    {
        var card = Card("card-1");

        await Manager.MarkUsedAsync(card, "later-ntid");

        card.NetworkTransactionId.Should().Be("ntid-1");
        card.LastUsedDate.Should().NotBeNull();
    }

    // Adding a card without a payment

    [Fact]
    public async Task Add_SavesTheCardTheConnectorStoredAsTheFirstDefault()
    {
        _connector.StoreResult = new StorePaymentMethodRequestResult { IsSuccess = true, Outcome = ChargeOutcome.Succeeded, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard() };
        var parameters = new NameValueCollection { ["dataValue"] = "nonce" };

        var result = await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = MethodCode, Parameters = parameters });

        result.IsSuccess.Should().BeTrue();
        var card = result.StoredPaymentMethod;
        card.CustomerId.Should().Be(CustomerId);
        card.PaymentMethodCode.Should().Be(MethodCode);
        card.IsDefault.Should().BeTrue();
        _saved.Should().Contain(card);
        _connector.StoreRequests.Should().ContainSingle().Which.Parameters["dataValue"].Should().Be("nonce");
        _connector.StoreRequests[0].Verify.Should().BeTrue();
    }

    [Fact]
    public async Task Add_WithSetDefault_MovesTheDefault()
    {
        var previous = Card("card-1", isDefault: true);
        _connector.StoreResult = new StorePaymentMethodRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-new") };

        var result = await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = MethodCode, SetDefault = true });

        result.StoredPaymentMethod.IsDefault.Should().BeTrue();
        previous.IsDefault.Should().BeFalse();
        _saved.Should().Contain(previous);
    }

    [Fact]
    public async Task Add_DeclinedByTheConnector_KeepsTheOutcomeAndSavesNothing()
    {
        _connector.StoreResult = new StorePaymentMethodRequestResult { IsSuccess = false, Outcome = ChargeOutcome.RequiresAction, ErrorMessage = "Confirm with your bank.", RawCode = "authentication_required" };

        var result = await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = MethodCode });

        result.IsSuccess.Should().BeFalse();
        result.Outcome.Should().Be(ChargeOutcome.RequiresAction);
        result.ErrorMessage.Should().Be("Confirm with your bank.");
        _saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Add_RefusedForNow_TellsWhenToTryAgain()
    {
        _connector.StoreResult = new StorePaymentMethodRequestResult { IsSuccess = false, Outcome = ChargeOutcome.ProviderError, RetryAfter = TimeSpan.FromMinutes(2), RawCode = "11" };

        var result = await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = MethodCode });

        result.IsSuccess.Should().BeFalse();
        result.RetryAfter.Should().Be(TimeSpan.FromMinutes(2));
        _saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Add_BankMustConfirmTheCard_PassesOnWhereToConfirmIt()
    {
        _connector.StoreResult = new StorePaymentMethodRequestResult
        {
            IsSuccess = false,
            Outcome = ChargeOutcome.RequiresAction,
            RecoveryUrl = "https://provider.example/3ds",
            PublicParameters = new Dictionary<string, string> { ["clientSecret"] = "secret-1" },
        };

        var result = await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = MethodCode });

        result.IsSuccess.Should().BeFalse();
        result.Outcome.Should().Be(ChargeOutcome.RequiresAction);
        result.RecoveryUrl.Should().Be("https://provider.example/3ds");
        result.PublicParameters.Should().ContainKey("clientSecret");
        _saved.Should().BeEmpty("nothing is saved until the bank confirms the card");
    }

    [Fact]
    public async Task Add_NoRoomForAnotherCard_SaysSo()
    {
        _connector.StoreResult = new StorePaymentMethodRequestResult { IsSuccess = false, Outcome = ChargeOutcome.ProviderError, IsCardLimitReached = true, RawCode = "E00042" };

        var result = await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = MethodCode });

        result.IsSuccess.Should().BeFalse();
        result.IsCardLimitReached.Should().BeTrue();
        _saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Add_CustomerWithSavedCards_PassesTheProviderCustomerOfTheLatestCard()
    {
        var older = Card("card-1");
        older.ProviderCustomerRef = "profile-old";
        var latest = Card("card-2", status: StoredPaymentMethodStatus.Revoked);
        latest.ProviderCustomerRef = "profile-latest";
        latest.ModifiedDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var otherMethod = Card("card-3");
        otherMethod.PaymentMethodCode = "OtherMethod";
        otherMethod.ProviderCustomerRef = "profile-other";
        otherMethod.ModifiedDate = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc);
        _connector.StoreResult = new StorePaymentMethodRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-new") };

        await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = MethodCode });

        _connector.StoreRequests.Should().ContainSingle().Which.ProviderCustomerRef.Should().Be("profile-latest");
    }

    [Fact]
    public async Task Add_CustomerWithoutSavedCards_PassesNoProviderCustomer()
    {
        _connector.StoreResult = new StorePaymentMethodRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-new") };

        await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = MethodCode });

        _connector.StoreRequests.Should().ContainSingle().Which.ProviderCustomerRef.Should().BeNull();
    }

    [Fact]
    public async Task Add_PaymentMethodThatCannotSaveCards_IsRefused()
    {
        var result = await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, PaymentMethodCode = "Unknown" });

        result.IsSuccess.Should().BeFalse();
        _connector.StoreRequests.Should().BeEmpty();
    }

    // Saving a card at checkout and the default card

    [Fact]
    public async Task SaveFromPayment_DefaultCardExpired_LeavesOneDefault()
    {
        var expired = Card("card-1", isDefault: true);
        expired.ExpirationYear = 2020;
        var result = new PostProcessPaymentRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-2") };

        var card = await Manager.SaveFromPaymentAsync(new PostProcessPaymentRequest(), result, Context);

        card.IsDefault.Should().BeTrue();
        expired.IsDefault.Should().BeFalse();
        _saved.Should().Contain(expired);
    }

    [Fact]
    public async Task SaveFromPayment_RevokedCardAgain_IsActiveDefaultWithTheNewExpiry()
    {
        var existing = Card("card-1", status: StoredPaymentMethodStatus.Revoked);
        existing.ExpirationYear = 2020;
        var result = new PostProcessPaymentRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-card-1") };

        var card = await Manager.SaveFromPaymentAsync(new PostProcessPaymentRequest(), result, Context);

        card.Should().BeSameAs(existing);
        card.Status.Should().Be(StoredPaymentMethodStatus.Active);
        card.ExpirationYear.Should().Be(2030);
        card.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task MarkUsed_CardChangedDuringTheCharge_KeepsTheChange()
    {
        var current = Card("card-1", status: StoredPaymentMethodStatus.Revoked);
        var loadedBeforeTheCharge = (StoredPaymentMethod)current.Clone();
        loadedBeforeTheCharge.Status = StoredPaymentMethodStatus.Active;
        loadedBeforeTheCharge.IsDefault = true;

        await Manager.MarkUsedAsync(loadedBeforeTheCharge);

        var saved = _saved.Should().ContainSingle().Subject;
        saved.Status.Should().Be(StoredPaymentMethodStatus.Revoked);
        saved.IsDefault.Should().BeFalse();
        saved.LastUsedDate.Should().NotBeNull();
    }

    [Theory]
    [InlineData(true, ChargeOutcome.Succeeded)]
    [InlineData(false, ChargeOutcome.ProviderError)]
    public void Outcome_NotSetByTheConnector_FollowsIsSuccess(bool isSuccess, ChargeOutcome expected)
    {
        new ProcessStoredPaymentRequestResult { IsSuccess = isSuccess }.Outcome.Should().Be(expected);
        new ProcessStoredPaymentRequestResult { IsSuccess = isSuccess, Outcome = ChargeOutcome.SoftDecline }.Outcome.Should().Be(ChargeOutcome.SoftDecline);
    }

    // Removing and the default card

    [Fact]
    public async Task Remove_DeletesAtTheProviderAndPassesTheDefaultOn()
    {
        var card = Card("card-1", isDefault: true);
        var other = Card("card-2");

        var result = await Manager.RemoveAsync(CustomerId, "card-1");

        result.IsSuccess.Should().BeTrue();
        _connector.DeleteRequests.Should().ContainSingle().Which.StoredPaymentMethod.Should().BeSameAs(card);
        card.Status.Should().Be(StoredPaymentMethodStatus.Revoked);
        card.IsDefault.Should().BeFalse();
        other.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task Remove_CardInUse_IsRefusedWithTheReason()
    {
        Card("card-1");
        var usage = new Mock<IStoredPaymentMethodUsageProvider>();
        usage.Setup(x => x.GetUsageAsync(It.IsAny<StoredPaymentMethod>())).ReturnsAsync(StoredPaymentMethodUsage.InUse("This card pays for 2 subscriptions."));
        _usageProviders.Add(usage.Object);

        var result = await Manager.RemoveAsync(CustomerId, "card-1");

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("This card pays for 2 subscriptions.");
        _connector.DeleteRequests.Should().BeEmpty();
        _saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Remove_ProviderFails_KeepsTheCard()
    {
        var card = Card("card-1");
        _connector.DeleteResult = new DeleteStoredPaymentMethodRequestResult { IsSuccess = false, ErrorMessage = "Provider unavailable." };

        var result = await Manager.RemoveAsync(CustomerId, "card-1");

        result.IsSuccess.Should().BeFalse();
        card.Status.Should().Be(StoredPaymentMethodStatus.Active);
        _saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Remove_SomeoneElsesCard_IsNotFound()
    {
        Card("card-1", customerId: "someone-else");

        var result = await Manager.RemoveAsync(CustomerId, "card-1");

        result.IsSuccess.Should().BeFalse();
        _connector.DeleteRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task SetDefault_LeavesOneDefault()
    {
        var previous = Card("card-1", isDefault: true);
        var card = Card("card-2");

        var result = await Manager.SetDefaultAsync(CustomerId, "card-2");

        result.IsSuccess.Should().BeTrue();
        card.IsDefault.Should().BeTrue();
        previous.IsDefault.Should().BeFalse();
    }

    [Fact]
    public async Task SetDefault_InactiveCard_IsRefused()
    {
        Card("card-1", status: StoredPaymentMethodStatus.Revoked);

        var result = await Manager.SetDefaultAsync(CustomerId, "card-1");

        result.IsSuccess.Should().BeFalse();
    }

    // Cards of each organization

    private const string OrganizationId = "organization-1";

    [Theory]
    [InlineData(OrganizationId, null)]
    [InlineData(null, OrganizationId)]
    [InlineData(OrganizationId, "organization-2")]
    public async Task Prepare_CardOfAnotherOrganization_IsRefused(string cardOrganizationId, string paymentOrganizationId)
    {
        Card("card-1", organizationId: cardOrganizationId);
        var request = PaymentRequest((StoredCredentialParameterNames.StoredPaymentMethodId, "card-1"));
        var context = Context;
        context.OrganizationId = paymentOrganizationId;

        var result = await Manager.PrepareAsync(request, context);

        result.IsSuccess.Should().BeFalse();
        request.StoredPaymentMethod.Should().BeNull();
    }

    [Theory]
    [InlineData(OrganizationId, OrganizationId)]
    [InlineData(null, "")]
    public async Task Prepare_CardOfTheSameOrganization_Pays(string cardOrganizationId, string paymentOrganizationId)
    {
        var card = Card("card-1", organizationId: cardOrganizationId);
        var request = PaymentRequest((StoredCredentialParameterNames.StoredPaymentMethodId, "card-1"));
        var context = Context;
        context.OrganizationId = paymentOrganizationId;

        var result = await Manager.PrepareAsync(request, context);

        result.IsSuccess.Should().BeTrue();
        request.StoredPaymentMethod.Should().BeSameAs(card);
    }

    [Fact]
    public async Task SaveFromPayment_FirstCardOfTheOrganization_IsItsDefault()
    {
        var ownCard = Card("card-1", isDefault: true);
        var request = new PostProcessPaymentRequest { StoreForFutureUse = true };
        var result = new PostProcessPaymentRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-2") };
        var context = Context;
        context.OrganizationId = OrganizationId;

        var card = await Manager.SaveFromPaymentAsync(request, result, context);

        card.OrganizationId.Should().Be(OrganizationId);
        card.IsDefault.Should().BeTrue("each organization has its own default card");
        ownCard.IsDefault.Should().BeTrue("the customer's own default card stays");
    }

    [Fact]
    public async Task SaveFromPayment_SameCardForAnotherOrganization_IsANewRecord()
    {
        var ownCard = Card("card-1", isDefault: true, token: "token-1");
        var request = new PostProcessPaymentRequest { StoreForFutureUse = true };
        var result = new PostProcessPaymentRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-1") };
        var context = Context;
        context.OrganizationId = OrganizationId;

        var card = await Manager.SaveFromPaymentAsync(request, result, context);

        card.Should().NotBeSameAs(ownCard);
        card.OrganizationId.Should().Be(OrganizationId);
        ownCard.OrganizationId.Should().BeNull();
    }

    [Fact]
    public async Task Add_ForAnOrganization_UsesTheCustomersProviderProfile()
    {
        var ownCard = Card("card-1", isDefault: true);
        ownCard.ProviderCustomerRef = "provider-customer-7";
        _connector.StoreResult = new StorePaymentMethodRequestResult { IsSuccess = true, StoredPaymentMethod = TestStoredCardPaymentMethod.ProviderCard("token-2", "provider-customer-7") };

        var result = await Manager.AddAsync(new AddStoredPaymentMethodRequest { StoreId = StoreId, CustomerId = CustomerId, OrganizationId = OrganizationId, PaymentMethodCode = MethodCode });

        _connector.StoreRequests.Should().ContainSingle().Which.ProviderCustomerRef.Should().Be("provider-customer-7", "the provider keeps one profile per person");
        result.StoredPaymentMethod.OrganizationId.Should().Be(OrganizationId);
        result.StoredPaymentMethod.IsDefault.Should().BeTrue();
        ownCard.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task SetDefault_ChangesTheDefaultOfTheCardsOrganizationOnly()
    {
        var ownDefault = Card("card-1", isDefault: true);
        var organizationDefault = Card("card-2", isDefault: true, organizationId: OrganizationId);
        var card = Card("card-3", organizationId: OrganizationId);

        await Manager.SetDefaultAsync(CustomerId, "card-3");

        card.IsDefault.Should().BeTrue();
        organizationDefault.IsDefault.Should().BeFalse();
        ownDefault.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task Remove_PassesTheDefaultOnWithinTheOrganization()
    {
        var ownCard = Card("card-1");
        var card = Card("card-2", isDefault: true, organizationId: OrganizationId);
        var next = Card("card-3", organizationId: OrganizationId);

        await Manager.RemoveAsync(CustomerId, "card-2");

        card.Status.Should().Be(StoredPaymentMethodStatus.Revoked);
        next.IsDefault.Should().BeTrue();
        ownCard.IsDefault.Should().BeFalse();
    }

    [Fact]
    public async Task Remove_CardAlsoSavedForAnotherOrganization_StaysAtTheProvider()
    {
        var ownCard = Card("card-1", token: "token-1");
        var card = Card("card-2", token: "token-1", organizationId: OrganizationId);

        var result = await Manager.RemoveAsync(CustomerId, "card-2");

        result.IsSuccess.Should().BeTrue();
        card.Status.Should().Be(StoredPaymentMethodStatus.Revoked);
        ownCard.Status.Should().Be(StoredPaymentMethodStatus.Active);
        _connector.DeleteRequests.Should().BeEmpty("the customer's own card still uses the token");
    }

    [Fact]
    public async Task Remove_LastRecordOfACard_DeletesItAtTheProvider()
    {
        Card("card-1", token: "token-1", status: StoredPaymentMethodStatus.Revoked);
        Card("card-2", token: "token-1", organizationId: OrganizationId);

        await Manager.RemoveAsync(CustomerId, "card-2");

        _connector.DeleteRequests.Should().ContainSingle();
    }
}
