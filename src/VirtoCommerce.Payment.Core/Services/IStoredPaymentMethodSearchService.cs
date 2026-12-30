using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.Platform.Core.GenericCrud;

namespace VirtoCommerce.PaymentModule.Core.Services;

public interface IStoredPaymentMethodSearchService : ISearchService<StoredPaymentMethodSearchCriteria, StoredPaymentMethodSearchResult, StoredPaymentMethod>
{
}
