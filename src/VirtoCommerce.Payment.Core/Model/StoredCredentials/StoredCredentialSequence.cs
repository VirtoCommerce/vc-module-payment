namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

public enum StoredCredentialSequence
{
    /// <summary>The first transaction that stores the credential (customer-initiated).</summary>
    First,
    /// <summary>A later transaction that uses the stored credential.</summary>
    Subsequent,
}
