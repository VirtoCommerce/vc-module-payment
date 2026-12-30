namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

/// <summary>
/// Provider-independent result of a stored-credential operation.
/// </summary>
public enum ChargeOutcome
{
    /// <summary>Authorized or captured.</summary>
    Succeeded,
    /// <summary>The issuer requires the customer to authenticate (3-D Secure). Never retried automatically.</summary>
    RequiresAction,
    /// <summary>Temporary decline (e.g. insufficient funds). Can be retried later.</summary>
    SoftDecline,
    /// <summary>Permanent decline (e.g. lost card, closed account). Never retried; a new payment method is needed.</summary>
    HardDecline,
    /// <summary>Network, timeout or configuration error. Safe to retry with the same idempotency key.</summary>
    ProviderError,
}
