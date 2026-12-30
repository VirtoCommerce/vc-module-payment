namespace VirtoCommerce.PaymentModule.Model.Requests;

public class ProcessStoredPaymentRequestResult : StoredCredentialResultBase
{
    public string TransactionId { get; set; }
    public string NetworkTransactionId { get; set; }
    public string AuthorizationCode { get; set; }
    public decimal? Amount { get; set; }
}
