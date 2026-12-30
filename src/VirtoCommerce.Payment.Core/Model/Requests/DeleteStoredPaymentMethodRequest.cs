using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

namespace VirtoCommerce.PaymentModule.Model.Requests;

public class DeleteStoredPaymentMethodRequest : PaymentRequestBase
{
    public StoredPaymentMethod StoredPaymentMethod { get; set; }
}
