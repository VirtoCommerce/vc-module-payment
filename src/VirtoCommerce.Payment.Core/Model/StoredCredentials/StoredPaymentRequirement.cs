namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials
{
    /// <summary>
    /// Whether a payment must leave a saved card behind, e.g. because a subscription of the order will charge that card
    /// later. A required payment saves the card even when the storefront didn't ask to, and only payment methods that can
    /// save a card (<see cref="ISupportStoredCredentialFlow"/>) can take it.
    /// </summary>
    public class StoredPaymentRequirement
    {
        public bool IsRequired { get; set; }

        /// <summary>The consent record that covers saving and charging the card, e.g. accepted subscription terms.</summary>
        public string ConsentId { get; set; }

        /// <summary>Why the card must be saved, for the customer, e.g. "A subscription in this order will charge this card."</summary>
        public string Description { get; set; }

        public static StoredPaymentRequirement NotRequired { get; } = new();

        public static StoredPaymentRequirement Required(string consentId, string description) =>
            new() { IsRequired = true, ConsentId = consentId, Description = description };
    }
}
