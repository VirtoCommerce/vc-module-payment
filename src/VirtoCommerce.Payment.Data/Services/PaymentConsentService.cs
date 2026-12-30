using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using VirtoCommerce.PaymentModule.Core.Events;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.PaymentModule.Core.Services;
using VirtoCommerce.PaymentModule.Data.Model;
using VirtoCommerce.PaymentModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Caching;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Data.GenericCrud;

namespace VirtoCommerce.PaymentModule.Data.Services;

public class PaymentConsentService : CrudService<PaymentConsent, PaymentConsentEntity, PaymentConsentChangingEvent, PaymentConsentChangedEvent>, IPaymentConsentService
{
    public PaymentConsentService(Func<IPaymentRepository> repositoryFactory, IPlatformMemoryCache platformMemoryCache, IEventPublisher eventPublisher)
        : base(repositoryFactory, platformMemoryCache, eventPublisher)
    {
    }

    protected override Task<IList<PaymentConsentEntity>> LoadEntities(IRepository repository, IList<string> ids, string responseGroup)
    {
        return ((IPaymentRepository)repository).GetPaymentConsentsByIdsAsync(ids, responseGroup);
    }
}
