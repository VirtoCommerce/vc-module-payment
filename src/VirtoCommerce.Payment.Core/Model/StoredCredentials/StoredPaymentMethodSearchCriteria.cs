using System.Collections.Generic;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

public class StoredPaymentMethodSearchCriteria : SearchCriteriaBase
{
    public string StoreId { get; set; }
    public string CustomerId { get; set; }
    public string OrganizationId { get; set; }
    public string PaymentMethodCode { get; set; }
    public IList<string> Statuses { get; set; }
    public string InitialOrderId { get; set; }
    public string InitialPaymentId { get; set; }
}
