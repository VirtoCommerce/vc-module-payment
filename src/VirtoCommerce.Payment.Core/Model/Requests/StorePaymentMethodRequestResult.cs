using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

namespace VirtoCommerce.PaymentModule.Model.Requests;

public class StorePaymentMethodRequestResult : StoredCredentialResultBase
{
    /// <summary>The stored payment method built by the provider. Not yet persisted; the caller saves it.</summary>
    public StoredPaymentMethod StoredPaymentMethod { get; set; }

    /// <summary>
    /// True when the provider refused because the customer already has as many saved cards as it allows.
    /// Removing a saved card makes room for a new one.
    /// </summary>
    public bool IsCardLimitReached { get; set; }
}
