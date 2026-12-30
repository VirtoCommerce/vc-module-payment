using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

namespace VirtoCommerce.PaymentModule.Model.Requests;

/// <summary>
/// Saves a payment method at the provider without charging it (or with a $0 / small verification),
/// e.g. for a free trial or a card added from the customer's account.
/// Provider-specific data (hosted-field tokens, nonces) is passed in <see cref="PaymentRequestBase.Parameters"/>.
/// </summary>
public class StorePaymentMethodRequest : PaymentRequestBase
{
    public string CustomerId { get; set; }
    public string OrganizationId { get; set; }
    public StoredCredentialUsage Usage { get; set; } = StoredCredentialUsage.Recurring;

    /// <summary>Run a $0 (or minimal) authorization to verify the card.</summary>
    public bool Verify { get; set; } = true;

    public string ConsentId { get; set; }

    /// <summary>
    /// The provider's customer reference (<see cref="StoredPaymentMethod.ProviderCustomerRef"/>) on the customer's most recent
    /// saved card of this payment method in this store; null when there is none. A provider can fall back to it when it cannot
    /// find the customer on its side.
    /// </summary>
    public string ProviderCustomerRef { get; set; }
}
