using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

namespace VirtoCommerce.PaymentModule.Model.Requests
{
    public class PostProcessPaymentRequestResult : PaymentRequestResultBase, IStoredCredentialPaymentResult
    {
        public string ReturnUrl { get; set; }

        /// <summary>
        /// The provider's outcome, when it reports one. <see cref="ChargeOutcome.RequiresAction"/> means the payment waits for
        /// the customer to confirm it with the bank (3-D Secure), at <see cref="RecoveryUrl"/> or in the page with
        /// <see cref="PaymentRequestResultBase.PublicParameters"/>.
        /// </summary>
        public ChargeOutcome? Outcome { get; set; }

        /// <summary>For <see cref="ChargeOutcome.RequiresAction"/>: where the customer confirms the payment with the bank.</summary>
        public string RecoveryUrl { get; set; }

        public string OrderId { get; set; }

        public string OuterId { get; set; }

        /// <inheritdoc />
        public StoredPaymentMethod StoredPaymentMethod { get; set; }
    }
}
