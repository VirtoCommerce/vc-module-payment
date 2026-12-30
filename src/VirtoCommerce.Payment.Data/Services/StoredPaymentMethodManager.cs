using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.PaymentModule.Core.Model;
using VirtoCommerce.PaymentModule.Core.Model.Search;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.PaymentModule.Core.Services;
using VirtoCommerce.PaymentModule.Model.Requests;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.PaymentModule.Data.Services;

public class StoredPaymentMethodManager : IStoredPaymentMethodManager
{
    private const int MaxCardsPerCustomer = 100;

    private readonly IStoredPaymentMethodService _storedPaymentMethodService;
    private readonly IStoredPaymentMethodSearchService _storedPaymentMethodSearchService;
    private readonly IPaymentMethodsSearchService _paymentMethodsSearchService;
    private readonly IEnumerable<IStoredPaymentMethodUsageProvider> _usageProviders;
    private readonly IEnumerable<IStoredPaymentRequirementProvider> _requirementProviders;

    public StoredPaymentMethodManager(
        IStoredPaymentMethodService storedPaymentMethodService,
        IStoredPaymentMethodSearchService storedPaymentMethodSearchService,
        IPaymentMethodsSearchService paymentMethodsSearchService,
        IEnumerable<IStoredPaymentMethodUsageProvider> usageProviders,
        IEnumerable<IStoredPaymentRequirementProvider> requirementProviders)
    {
        _storedPaymentMethodService = storedPaymentMethodService;
        _storedPaymentMethodSearchService = storedPaymentMethodSearchService;
        _paymentMethodsSearchService = paymentMethodsSearchService;
        _usageProviders = usageProviders;
        _requirementProviders = requirementProviders ?? [];
    }

    protected virtual DateTime UtcNow => DateTime.UtcNow;

    public virtual Task<StoredPaymentRequirement> GetRequirementAsync(StoredPaymentContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return GetFirstRequirementAsync(context);
    }

    private async Task<StoredPaymentRequirement> GetFirstRequirementAsync(StoredPaymentContext context)
    {
        foreach (var provider in _requirementProviders)
        {
            var requirement = await provider.GetRequirementAsync(context);
            if (requirement?.IsRequired == true)
            {
                return requirement;
            }
        }

        return StoredPaymentRequirement.NotRequired;
    }

    public virtual async Task<StoredPaymentMethodOperationResult> PrepareAsync<TRequest>(TRequest request, StoredPaymentContext context)
        where TRequest : PaymentRequestBase, IStoredCredentialPaymentRequest
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var parameters = request.Parameters ?? new NameValueCollection();

        request.StoredCredentialCustomerId = context.CustomerId;

        // A payment method that can't save cards gets no card to save and can't pay with a saved one; an order that
        // must leave a saved card behind is refused by the caller.
        if (!await SupportsStoredCredentialsAsync(context))
        {
            return string.IsNullOrEmpty(parameters[StoredCredentialParameterNames.StoredPaymentMethodId])
                ? StoredPaymentMethodOperationResult.Success()
                : StoredPaymentMethodOperationResult.Fail("This payment method can't pay with a saved card. Choose another payment method.");
        }

        ApplyRequestedSaving(request, parameters, context);

        var storedPaymentMethodId = parameters[StoredCredentialParameterNames.StoredPaymentMethodId];
        return string.IsNullOrEmpty(storedPaymentMethodId)
            ? await PrepareNewCardAsync(request, parameters, context)
            : await PrepareSavedCardAsync(request, parameters, context, storedPaymentMethodId);
    }

    /// <summary>What the storefront asked for: save the card (only a signed-in customer can) and under which consent.</summary>
    private static void ApplyRequestedSaving(IStoredCredentialPaymentRequest request, NameValueCollection parameters, StoredPaymentContext context)
    {
        if (IsTrue(parameters[StoredCredentialParameterNames.StoreForFutureUse]) && !string.IsNullOrEmpty(context.CustomerId))
        {
            request.StoreForFutureUse = true;
        }

        var consentId = parameters[StoredCredentialParameterNames.ConsentId];
        if (!string.IsNullOrEmpty(consentId))
        {
            request.ConsentId = consentId;
        }
    }

    /// <summary>A payment with a new card: saved when the order needs it later, whatever the storefront sent.</summary>
    private async Task<StoredPaymentMethodOperationResult> PrepareNewCardAsync(IStoredCredentialPaymentRequest request, NameValueCollection parameters, StoredPaymentContext context)
    {
        // E.g. the order's payment page was opened in another browser tab that doesn't know about the subscription.
        var requirement = await GetRequirementAsync(context);
        if (requirement.IsRequired)
        {
            if (string.IsNullOrEmpty(context.CustomerId))
            {
                return StoredPaymentMethodOperationResult.Fail("Sign in to pay for this order: its card must be saved.");
            }

            request.StoreForFutureUse = true;
            if (string.IsNullOrEmpty(request.ConsentId))
            {
                request.ConsentId = requirement.ConsentId;
            }
        }

        request.StoredCredentialUsage = GetUsage(parameters[StoredCredentialParameterNames.StoredCredentialUsage], request.ConsentId, request.StoredCredentialUsage);
        return StoredPaymentMethodOperationResult.Success();
    }

    /// <summary>A payment with a saved card: only an active card of the customer who pays, for this store and payment method.</summary>
    private async Task<StoredPaymentMethodOperationResult> PrepareSavedCardAsync(IStoredCredentialPaymentRequest request, NameValueCollection parameters, StoredPaymentContext context, string storedPaymentMethodId)
    {
        request.StoredCredentialUsage = GetUsage(parameters[StoredCredentialParameterNames.StoredCredentialUsage], request.ConsentId, request.StoredCredentialUsage);

        var card = await _storedPaymentMethodService.GetByIdAsync(storedPaymentMethodId);
        if (!CanPay(card, context))
        {
            return StoredPaymentMethodOperationResult.Fail("This saved card can't be used. Choose another card.");
        }

        request.StoredPaymentMethod = card;
        request.StoreForFutureUse = false;

        return StoredPaymentMethodOperationResult.Success(card);
    }

    public virtual async Task<StoredPaymentMethod> SaveFromPaymentAsync(IStoredCredentialPaymentRequest request, IStoredCredentialPaymentResult result, StoredPaymentContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(context);

        if (!result.IsSuccess)
        {
            return null;
        }

        if (result.StoredPaymentMethod == null)
        {
            if (request.StoredPaymentMethod == null)
            {
                return null;
            }

            await MarkUsedAsync(request.StoredPaymentMethod);
            return request.StoredPaymentMethod;
        }

        var saved = result.StoredPaymentMethod;
        // The card joins the cards of the order's organization (or the customer's own ones outside any organization).
        var cards = GetWalletCards(await GetCustomerCardsAsync(context.CustomerId, context.StoreId), context.OrganizationId);
        // The card belongs to the payment method the customer paid with. A method that hands the payment on to another
        // (a vault in front of a gateway) gets the card back under the gateway's code, which it couldn't charge later.
        var paymentMethodCode = context.PaymentMethodCode ?? saved.PaymentMethodCode;

        var card = FindSameCard(cards, paymentMethodCode, saved);
        if (card != null)
        {
            card.Status = StoredPaymentMethodStatus.Active;
            card.LastUsedDate = UtcNow;
            card.ConsentId = request.ConsentId ?? saved.ConsentId ?? card.ConsentId;
            card.NetworkTransactionId ??= saved.NetworkTransactionId;
            card.ExpirationMonth = saved.ExpirationMonth ?? card.ExpirationMonth;
            card.ExpirationYear = saved.ExpirationYear ?? card.ExpirationYear;
        }
        else
        {
            card = saved;
            card.StoreId = context.StoreId;
            card.CustomerId = context.CustomerId;
            card.OrganizationId = GetOrganizationIdOrNull(context.OrganizationId);
            card.PaymentMethodCode = paymentMethodCode;
            card.InitialOrderId ??= context.OrderId;
            card.InitialPaymentId ??= context.PaymentId;
            card.ConsentId ??= request.ConsentId;
            card.Usage = request.StoredCredentialUsage;
            card.Status = StoredPaymentMethodStatus.Active;
            card.LastUsedDate = UtcNow;
            card.IsDefault = false;
        }

        var toSave = new List<StoredPaymentMethod> { card };
        if (!cards.Any(x => x != card && IsActive(x)))
        {
            toSave.AddRange(MakeDefault(card, cards));
        }

        await _storedPaymentMethodService.SaveChangesAsync(toSave);
        return card;
    }

    public virtual async Task MarkUsedAsync(StoredPaymentMethod storedPaymentMethod, string networkTransactionId = null)
    {
        ArgumentNullException.ThrowIfNull(storedPaymentMethod);

        storedPaymentMethod.LastUsedDate = UtcNow;
        if (string.IsNullOrEmpty(storedPaymentMethod.NetworkTransactionId) && !string.IsNullOrEmpty(networkTransactionId))
        {
            storedPaymentMethod.NetworkTransactionId = networkTransactionId;
        }

        // The caller loaded the card before the charge. Saving that copy would undo what changed since then,
        // e.g. bring back a card the customer has removed, so only the usage goes onto the current record.
        var current = await _storedPaymentMethodService.GetByIdAsync(storedPaymentMethod.Id);
        if (current == null)
        {
            return;
        }

        current.LastUsedDate = storedPaymentMethod.LastUsedDate;
        if (string.IsNullOrEmpty(current.NetworkTransactionId))
        {
            current.NetworkTransactionId = storedPaymentMethod.NetworkTransactionId;
        }

        await _storedPaymentMethodService.SaveChangesAsync([current]);
    }

    public virtual async Task<StoredPaymentMethodOperationResult> AddAsync(AddStoredPaymentMethodRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrEmpty(request.CustomerId))
        {
            return StoredPaymentMethodOperationResult.Fail("Sign in to save a card.");
        }

        var paymentMethod = await GetPaymentMethodAsync(request.StoreId, request.PaymentMethodCode, onlyActive: true);
        if (paymentMethod is not ISupportStoredCredentialFlow)
        {
            return StoredPaymentMethodOperationResult.Fail("This payment method can't save cards.");
        }

        // The provider keeps one customer profile per person, whatever organization the card is saved for.
        var customerCards = await GetCustomerCardsAsync(request.CustomerId, request.StoreId);
        var cards = GetWalletCards(customerCards, request.OrganizationId);

        var storeResult = await paymentMethod.StorePaymentMethodAsync(new StorePaymentMethodRequest
        {
            StoreId = request.StoreId,
            CustomerId = request.CustomerId,
            OrganizationId = request.OrganizationId,
            Usage = request.Usage,
            Verify = request.Verify,
            ConsentId = request.ConsentId,
            ProviderCustomerRef = GetProviderCustomerRef(customerCards, paymentMethod.Code),
            Parameters = request.Parameters ?? new NameValueCollection(),
        });

        if (storeResult == null || !storeResult.IsSuccess || storeResult.StoredPaymentMethod == null)
        {
            return new StoredPaymentMethodOperationResult
            {
                ErrorMessage = storeResult?.ErrorMessage ?? "The card could not be saved.",
                Outcome = storeResult?.Outcome,
                RawCode = storeResult?.RawCode,
                RetryAfter = storeResult?.RetryAfter,
                IsCardLimitReached = storeResult?.IsCardLimitReached == true,
                RecoveryUrl = storeResult?.RecoveryUrl,
                PublicParameters = storeResult?.PublicParameters,
            };
        }

        var saved = storeResult.StoredPaymentMethod;
        var card = FindSameCard(cards, paymentMethod.Code, saved);
        if (card != null)
        {
            card.Status = StoredPaymentMethodStatus.Active;
            card.ConsentId = request.ConsentId ?? card.ConsentId;
            card.ExpirationMonth = saved.ExpirationMonth ?? card.ExpirationMonth;
            card.ExpirationYear = saved.ExpirationYear ?? card.ExpirationYear;
        }
        else
        {
            card = saved;
            card.StoreId = request.StoreId;
            card.CustomerId = request.CustomerId;
            card.OrganizationId = GetOrganizationIdOrNull(request.OrganizationId);
            card.PaymentMethodCode = paymentMethod.Code;
            card.ConsentId ??= request.ConsentId;
            card.Status = StoredPaymentMethodStatus.Active;
        }

        var toSave = new List<StoredPaymentMethod> { card };
        if (request.SetDefault || !cards.Any(x => IsActive(x) && x.Id != card.Id))
        {
            toSave.AddRange(MakeDefault(card, cards));
        }

        await _storedPaymentMethodService.SaveChangesAsync(toSave);
        return StoredPaymentMethodOperationResult.Success(card);
    }

    public virtual async Task<StoredPaymentMethodOperationResult> RemoveAsync(string customerId, string storedPaymentMethodId)
    {
        var card = await GetOwnedCardAsync(customerId, storedPaymentMethodId);
        if (card == null)
        {
            return StoredPaymentMethodOperationResult.Fail("The card was not found.");
        }

        if (card.Status == StoredPaymentMethodStatus.Revoked)
        {
            return StoredPaymentMethodOperationResult.Success(card);
        }

        foreach (var provider in _usageProviders)
        {
            var usage = await provider.GetUsageAsync(card);
            if (usage?.IsInUse == true)
            {
                return StoredPaymentMethodOperationResult.Fail(usage.Description ?? "This card is in use and can't be removed.");
            }
        }

        var customerCards = await GetCustomerCardsAsync(card.CustomerId, card.StoreId);

        // The same card saved for another organization shares the provider's token: it stays at the provider.
        var isTokenShared = customerCards.Any(x => x.Id != card.Id && x.Status != StoredPaymentMethodStatus.Revoked && IsSameProviderCard(x, card));

        var paymentMethod = isTokenShared ? null : await GetPaymentMethodAsync(card.StoreId, card.PaymentMethodCode, onlyActive: false);
        if (paymentMethod is ISupportStoredCredentialFlow)
        {
            var deleteResult = await paymentMethod.DeleteStoredPaymentMethodAsync(new DeleteStoredPaymentMethodRequest
            {
                StoreId = card.StoreId,
                StoredPaymentMethod = card,
            });

            if (deleteResult?.IsSuccess == false)
            {
                return StoredPaymentMethodOperationResult.Fail(deleteResult.ErrorMessage ?? "The card could not be removed. Please try again.");
            }
        }

        var toSave = new List<StoredPaymentMethod> { card };
        if (card.IsDefault)
        {
            var next = GetWalletCards(customerCards, card.OrganizationId)
                .Where(x => x.Id != card.Id && IsActive(x))
                .OrderByDescending(x => x.LastUsedDate ?? x.CreatedDate)
                .FirstOrDefault();

            if (next != null)
            {
                next.IsDefault = true;
                toSave.Add(next);
            }
        }

        card.Status = StoredPaymentMethodStatus.Revoked;
        card.IsDefault = false;
        await _storedPaymentMethodService.SaveChangesAsync(toSave);

        return StoredPaymentMethodOperationResult.Success(card);
    }

    public virtual async Task<StoredPaymentMethodOperationResult> SetDefaultAsync(string customerId, string storedPaymentMethodId)
    {
        var card = await GetOwnedCardAsync(customerId, storedPaymentMethodId);
        if (card == null)
        {
            return StoredPaymentMethodOperationResult.Fail("The card was not found.");
        }

        if (!IsActive(card))
        {
            return StoredPaymentMethodOperationResult.Fail("Only an active card can be the default.");
        }

        var cards = GetWalletCards(await GetCustomerCardsAsync(card.CustomerId, card.StoreId), card.OrganizationId);
        var toSave = new List<StoredPaymentMethod> { card };
        toSave.AddRange(MakeDefault(card, cards));
        await _storedPaymentMethodService.SaveChangesAsync(toSave);

        return StoredPaymentMethodOperationResult.Success(card);
    }

    /// <summary>
    /// A card may pay when it is the customer's, active, not expired, and saved in the store, for the payment method and
    /// for the organization of the payment (a card saved outside any organization pays only outside any organization).
    /// </summary>
    protected virtual bool CanPay(StoredPaymentMethod card, StoredPaymentContext context)
    {
        return card != null
            && !string.IsNullOrEmpty(context.CustomerId)
            && card.CustomerId == context.CustomerId
            && IsActive(card)
            && (string.IsNullOrEmpty(context.StoreId) || card.StoreId == context.StoreId)
            && (string.IsNullOrEmpty(context.PaymentMethodCode) || card.PaymentMethodCode == context.PaymentMethodCode)
            && IsInWallet(card, context.OrganizationId);
    }

    /// <summary>
    /// Whether the card is one of the customer's cards for the organization: a customer keeps separate cards, and a separate
    /// default card, for each organization they buy for, and their own ones outside any organization (empty organization).
    /// </summary>
    protected virtual bool IsInWallet(StoredPaymentMethod card, string organizationId)
    {
        return string.Equals(GetOrganizationIdOrNull(card.OrganizationId), GetOrganizationIdOrNull(organizationId), StringComparison.Ordinal);
    }

    /// <summary>The customer's cards for the organization (see <see cref="IsInWallet"/>).</summary>
    protected virtual IList<StoredPaymentMethod> GetWalletCards(IEnumerable<StoredPaymentMethod> cards, string organizationId)
    {
        return cards.Where(x => IsInWallet(x, organizationId)).ToList();
    }

    /// <summary>
    /// The provider's customer reference on the customer's most recently changed card of this payment method, or null.
    /// </summary>
    protected virtual string GetProviderCustomerRef(IEnumerable<StoredPaymentMethod> cards, string paymentMethodCode)
    {
        return cards
            .Where(x => x.PaymentMethodCode == paymentMethodCode && !string.IsNullOrEmpty(x.ProviderCustomerRef))
            .OrderByDescending(x => x.ModifiedDate ?? x.CreatedDate)
            .Select(x => x.ProviderCustomerRef)
            .FirstOrDefault();
    }

    protected virtual async Task<IList<StoredPaymentMethod>> GetCustomerCardsAsync(string customerId, string storeId)
    {
        if (string.IsNullOrEmpty(customerId))
        {
            return [];
        }

        var criteria = AbstractTypeFactory<StoredPaymentMethodSearchCriteria>.TryCreateInstance();
        criteria.CustomerId = customerId;
        criteria.StoreId = storeId;
        criteria.Take = MaxCardsPerCustomer;

        return (await _storedPaymentMethodSearchService.SearchAsync(criteria)).Results;
    }

    /// <summary>Whether the payment method of the payment can save cards and pay with them.</summary>
    protected virtual async Task<bool> SupportsStoredCredentialsAsync(StoredPaymentContext context)
    {
        return await GetPaymentMethodAsync(context.StoreId, context.PaymentMethodCode, onlyActive: false) is ISupportStoredCredentialFlow;
    }

    protected virtual async Task<PaymentMethod> GetPaymentMethodAsync(string storeId, string paymentMethodCode, bool onlyActive)
    {
        if (string.IsNullOrEmpty(paymentMethodCode))
        {
            return null;
        }

        var criteria = AbstractTypeFactory<PaymentMethodsSearchCriteria>.TryCreateInstance();
        criteria.StoreId = storeId;
        criteria.Codes = [paymentMethodCode];
        criteria.IsActive = onlyActive ? true : null;
        criteria.Take = 1;

        return (await _paymentMethodsSearchService.SearchAsync(criteria)).Results.FirstOrDefault();
    }

    private async Task<StoredPaymentMethod> GetOwnedCardAsync(string customerId, string storedPaymentMethodId)
    {
        if (string.IsNullOrEmpty(customerId) || string.IsNullOrEmpty(storedPaymentMethodId))
        {
            return null;
        }

        var card = await _storedPaymentMethodService.GetByIdAsync(storedPaymentMethodId);
        return card?.CustomerId == customerId ? card : null;
    }

    private bool IsActive(StoredPaymentMethod card)
    {
        return card.Status == StoredPaymentMethodStatus.Active && !card.IsExpired(UtcNow);
    }

    /// <summary>The same card saved again: same payment method, provider customer reference and token.</summary>
    private static StoredPaymentMethod FindSameCard(IList<StoredPaymentMethod> cards, string paymentMethodCode, StoredPaymentMethod saved)
    {
        if (string.IsNullOrEmpty(saved.Token))
        {
            return null;
        }

        return cards.FirstOrDefault(x =>
            x.PaymentMethodCode == paymentMethodCode
            && x.Token == saved.Token
            && x.ProviderCustomerRef == saved.ProviderCustomerRef);
    }

    /// <summary>Two records of the same card at the provider: same payment method, provider customer reference and token.</summary>
    private static bool IsSameProviderCard(StoredPaymentMethod card, StoredPaymentMethod other)
    {
        return !string.IsNullOrEmpty(card.Token)
            && card.PaymentMethodCode == other.PaymentMethodCode
            && card.Token == other.Token
            && card.ProviderCustomerRef == other.ProviderCustomerRef;
    }

    private static string GetOrganizationIdOrNull(string organizationId) => string.IsNullOrEmpty(organizationId) ? null : organizationId;

    /// <summary>Makes the card the default and returns the other cards that stopped being the default.</summary>
    private static List<StoredPaymentMethod> MakeDefault(StoredPaymentMethod card, IList<StoredPaymentMethod> cards)
    {
        card.IsDefault = true;

        var others = cards.Where(x => x.IsDefault && x.Id != card.Id && x != card).ToList();
        foreach (var other in others)
        {
            other.IsDefault = false;
        }

        return others;
    }

    private static StoredCredentialUsage GetUsage(string value, string consentId, StoredCredentialUsage current)
    {
        if (Enum.TryParse<StoredCredentialUsage>(value, ignoreCase: true, out var usage))
        {
            return usage;
        }

        // A card saved with a consent record (e.g. subscription terms) pays recurring orders.
        return string.IsNullOrEmpty(consentId) ? current : StoredCredentialUsage.Recurring;
    }

    private static bool IsTrue(string value) => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
}
