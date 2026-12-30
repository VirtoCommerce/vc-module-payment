using System;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

namespace VirtoCommerce.PaymentModule.Model.Requests;

/// <summary>
/// Common result of stored-credential operations, normalized across providers.
/// </summary>
public class StoredCredentialResultBase : PaymentRequestResultBase
{
    private ChargeOutcome? _outcome;

    /// <summary>
    /// The provider-independent outcome. When the payment method doesn't set it, it follows <see cref="PaymentRequestResultBase.IsSuccess"/>,
    /// so a failure is never reported as <see cref="ChargeOutcome.Succeeded"/>.
    /// </summary>
    public ChargeOutcome Outcome
    {
        get => _outcome ?? (IsSuccess ? ChargeOutcome.Succeeded : ChargeOutcome.ProviderError);
        set => _outcome = value;
    }

    /// <summary>Raw provider decline or error code. For logs only; never show to customers.</summary>
    public string RawCode { get; set; }

    /// <summary>Raw provider message. For logs only; never show to customers.</summary>
    public string RawMessage { get; set; }

    /// <summary>Network advice code (e.g. Mastercard Merchant Advice Code) when the provider returns it.</summary>
    public string AdviceCode { get; set; }

    /// <summary>For <see cref="ChargeOutcome.SoftDecline"/>: the earliest time a retry makes sense.</summary>
    public TimeSpan? RetryAfter { get; set; }

    /// <summary>For <see cref="ChargeOutcome.RequiresAction"/>: where the customer completes authentication.</summary>
    public string RecoveryUrl { get; set; }

    /// <summary>True when the provider will retry on its own (e.g. Adyen Auto Rescue); the platform must not retry.</summary>
    public bool IsProviderRetryScheduled { get; set; }
}
