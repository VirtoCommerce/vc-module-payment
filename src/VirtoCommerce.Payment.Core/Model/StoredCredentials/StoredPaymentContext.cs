namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials
{
    /// <summary>
    /// Who pays and for what, when a payment saves a card or pays with a saved one.
    /// </summary>
    public class StoredPaymentContext
    {
        public string StoreId { get; set; }

        /// <summary>
        /// The customer who pays, and so owns the card: a card is saved for this customer, and only this customer's cards
        /// can pay. Not necessarily the order's customer: a colleague may pay an order of the same organization.
        /// </summary>
        public string CustomerId { get; set; }

        public string OrganizationId { get; set; }

        /// <summary>The payment method (connector) code of the payment.</summary>
        public string PaymentMethodCode { get; set; }

        public string OrderId { get; set; }

        public string PaymentId { get; set; }
    }
}
