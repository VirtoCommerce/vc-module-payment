namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

/// <summary>
/// How a stored credential is used, as defined by the card network stored credential framework.
/// </summary>
public enum StoredCredentialUsage
{
    /// <summary>Customer-initiated payments with a saved card (one-click checkout).</summary>
    CardOnFile,
    /// <summary>Merchant-initiated payments on a fixed schedule (subscriptions).</summary>
    Recurring,
    /// <summary>Merchant-initiated payments without a fixed schedule or amount.</summary>
    Unscheduled,
}
