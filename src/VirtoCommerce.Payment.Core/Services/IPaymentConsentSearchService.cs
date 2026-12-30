using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.Platform.Core.GenericCrud;

namespace VirtoCommerce.PaymentModule.Core.Services;

public interface IPaymentConsentSearchService : ISearchService<PaymentConsentSearchCriteria, PaymentConsentSearchResult, PaymentConsent>
{
}
