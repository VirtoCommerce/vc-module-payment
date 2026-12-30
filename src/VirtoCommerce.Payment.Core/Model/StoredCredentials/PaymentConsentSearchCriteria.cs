using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

public class PaymentConsentSearchCriteria : SearchCriteriaBase
{
    public string StoreId { get; set; }
    public string CustomerId { get; set; }
    public string StoredPaymentMethodId { get; set; }
    public string Purpose { get; set; }
    public string RelatedObjectType { get; set; }
    public string RelatedObjectId { get; set; }
}
