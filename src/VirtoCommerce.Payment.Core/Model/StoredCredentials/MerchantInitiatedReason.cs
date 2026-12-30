namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

public enum MerchantInitiatedReason
{
    Recurring,
    Unscheduled,
    Reauthorization,
    Resubmission,
    DelayedCharge,
}
