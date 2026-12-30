using System.Threading.Tasks;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.PaymentModule.Model.Requests;

namespace VirtoCommerce.PaymentModule.Core.Services;

/// <summary>
/// The rules for customers' saved cards, in one place: which card may pay, how a card a provider saved is recorded,
/// one default card per customer and store, and when a card can be removed. Payment methods (connectors) only talk to
/// the provider and never read or write saved cards; x-order, x-cart and other modules call this manager instead.
/// </summary>
public interface IStoredPaymentMethodManager
{
    /// <summary>
    /// Whether paying the order of <paramref name="context"/> must save the card: the first requirement any
    /// <see cref="IStoredPaymentRequirementProvider"/> reports, otherwise <see cref="StoredPaymentRequirement.NotRequired"/>.
    /// </summary>
    Task<StoredPaymentRequirement> GetRequirementAsync(StoredPaymentContext context);

    /// <summary>
    /// Reads the stored credential parameters of a payment (<see cref="StoredCredentialParameterNames"/>) into the typed
    /// fields of the request, and resolves the saved card to pay with. Fails when that card isn't the customer's, isn't
    /// active or expired, belongs to another payment method, or was saved for another organization than the payment's
    /// (a card saved outside any organization pays only outside any organization). When the order requires a saved card
    /// (<see cref="GetRequirementAsync"/>) and no saved card pays, the card is saved whatever the parameters say, with the
    /// requirement's consent; a payer who can't own a card (a guest) can't pay then.
    /// </summary>
    Task<StoredPaymentMethodOperationResult> PrepareAsync<TRequest>(TRequest request, StoredPaymentContext context)
        where TRequest : PaymentRequestBase, IStoredCredentialPaymentRequest;

    /// <summary>
    /// After a successful payment: records the card the provider saved among the customer's cards for the payment's
    /// organization (the same card saved again for that organization updates the existing record, the first card there
    /// becomes its default), or marks the saved card that paid as used.
    /// Returns the recorded card, or null when the payment neither saved nor used a card.
    /// </summary>
    Task<StoredPaymentMethod> SaveFromPaymentAsync(IStoredCredentialPaymentRequest request, IStoredCredentialPaymentResult result, StoredPaymentContext context);

    /// <summary>Records that a saved card was charged, and its network transaction ID if it had none.</summary>
    Task MarkUsedAsync(StoredPaymentMethod storedPaymentMethod, string networkTransactionId = null);

    /// <summary>
    /// Saves a card at the provider without a payment and records it among the customer's cards for the request's
    /// organization, or among their own cards when it has none.
    /// </summary>
    Task<StoredPaymentMethodOperationResult> AddAsync(AddStoredPaymentMethodRequest request);

    /// <summary>
    /// Removes a customer's card at the provider and revokes it, unless a <see cref="IStoredPaymentMethodUsageProvider"/>
    /// reports it in use. A removed default card passes the default to the most recent active card of the same
    /// organization. The card stays at the provider while the same card is saved for another organization.
    /// </summary>
    Task<StoredPaymentMethodOperationResult> RemoveAsync(string customerId, string storedPaymentMethodId);

    /// <summary>Makes an active card the customer's default for its store and organization.</summary>
    Task<StoredPaymentMethodOperationResult> SetDefaultAsync(string customerId, string storedPaymentMethodId);
}
