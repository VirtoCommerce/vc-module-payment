using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

namespace VirtoCommerce.PaymentModule.Model.Requests;

/// <summary>
/// Charges a stored payment method from the server, without the customer present (merchant-initiated transaction).
/// </summary>
public class ProcessStoredPaymentRequest : PaymentRequestBase
{
    public StoredPaymentMethod StoredPaymentMethod { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; }

    /// <summary>Same key for retries of the same charge, so a replay never charges twice.</summary>
    public string IdempotencyKey { get; set; }

    public StoredCredentialUsage Usage { get; set; } = StoredCredentialUsage.Recurring;
    public StoredCredentialSequence Sequence { get; set; } = StoredCredentialSequence.Subsequent;
    public MerchantInitiatedReason Reason { get; set; } = MerchantInitiatedReason.Recurring;
    public StoredPaymentCaptureMode CaptureMode { get; set; } = StoredPaymentCaptureMode.AuthorizeOnly;
}
