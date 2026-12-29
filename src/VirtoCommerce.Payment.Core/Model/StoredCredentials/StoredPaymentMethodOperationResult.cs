using System;
using System.Collections.Generic;

namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials
{
    /// <summary>
    /// The result of preparing, adding, removing or changing a saved card.
    /// </summary>
    public class StoredPaymentMethodOperationResult
    {
        public bool IsSuccess { get; set; }

        /// <summary>A message for the customer when the operation failed.</summary>
        public string ErrorMessage { get; set; }

        /// <summary>The provider's outcome when the operation reached the provider, e.g. RequiresAction for 3-D Secure.</summary>
        public ChargeOutcome? Outcome { get; set; }

        /// <summary>The provider's raw code, for logs and support. Never shown to customers.</summary>
        public string RawCode { get; set; }

        /// <summary>When the provider refused for now: the earliest time trying again makes sense.</summary>
        public TimeSpan? RetryAfter { get; set; }

        /// <summary>True when the customer already has as many saved cards as the provider allows: removing one makes room.</summary>
        public bool IsCardLimitReached { get; set; }

        /// <summary>
        /// For <see cref="ChargeOutcome.RequiresAction"/>: where the customer confirms the card with the bank (3-D Secure or
        /// a provider's page). No card is saved yet.
        /// </summary>
        public string RecoveryUrl { get; set; }

        /// <summary>
        /// For <see cref="ChargeOutcome.RequiresAction"/>: what the storefront needs to show the provider's own confirmation
        /// step in the page instead of redirecting, e.g. a client secret.
        /// </summary>
        public Dictionary<string, string> PublicParameters { get; set; }

        public StoredPaymentMethod StoredPaymentMethod { get; set; }

        public static StoredPaymentMethodOperationResult Success(StoredPaymentMethod storedPaymentMethod = null)
        {
            return new StoredPaymentMethodOperationResult { IsSuccess = true, StoredPaymentMethod = storedPaymentMethod };
        }

        public static StoredPaymentMethodOperationResult Fail(string errorMessage)
        {
            return new StoredPaymentMethodOperationResult { ErrorMessage = errorMessage };
        }
    }
}
