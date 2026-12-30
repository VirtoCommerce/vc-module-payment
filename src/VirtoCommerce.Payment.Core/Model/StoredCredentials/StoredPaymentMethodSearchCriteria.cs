using System.Collections.Generic;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

public class StoredPaymentMethodSearchCriteria : SearchCriteriaBase
{
    public string StoreId { get; set; }
    public string CustomerId { get; set; }
    public string OrganizationId { get; set; }

    /// <summary>Only the customer's own cards, saved outside any organization. Ignored when <see cref="OrganizationId"/> is set.</summary>
    public bool OrganizationIdIsEmpty { get; set; }

    public string PaymentMethodCode { get; set; }
    public IList<string> Statuses { get; set; }
    public string InitialOrderId { get; set; }
    public string InitialPaymentId { get; set; }
}
