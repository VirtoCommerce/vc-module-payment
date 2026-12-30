using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Options;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.PaymentModule.Core.Services;
using VirtoCommerce.PaymentModule.Data.Model;
using VirtoCommerce.PaymentModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Caching;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.GenericCrud;
using VirtoCommerce.Platform.Data.GenericCrud;

namespace VirtoCommerce.PaymentModule.Data.Services;

public class PaymentConsentSearchService : SearchService<PaymentConsentSearchCriteria, PaymentConsentSearchResult, PaymentConsent, PaymentConsentEntity>, IPaymentConsentSearchService
{
    public PaymentConsentSearchService(Func<IPaymentRepository> repositoryFactory, IPlatformMemoryCache platformMemoryCache, IPaymentConsentService crudService, IOptions<CrudOptions> crudOptions)
        : base(repositoryFactory, platformMemoryCache, crudService, crudOptions)
    {
    }

    protected override IQueryable<PaymentConsentEntity> BuildQuery(IRepository repository, PaymentConsentSearchCriteria criteria)
    {
        var query = ((IPaymentRepository)repository).PaymentConsents;

        if (!string.IsNullOrEmpty(criteria.StoreId))
        {
            query = query.Where(x => x.StoreId == criteria.StoreId);
        }

        if (!string.IsNullOrEmpty(criteria.CustomerId))
        {
            query = query.Where(x => x.CustomerId == criteria.CustomerId);
        }

        if (!string.IsNullOrEmpty(criteria.StoredPaymentMethodId))
        {
            query = query.Where(x => x.StoredPaymentMethodId == criteria.StoredPaymentMethodId);
        }

        if (!string.IsNullOrEmpty(criteria.Purpose))
        {
            query = query.Where(x => x.Purpose == criteria.Purpose);
        }

        if (!string.IsNullOrEmpty(criteria.RelatedObjectType))
        {
            query = query.Where(x => x.ObjectType == criteria.RelatedObjectType);
        }

        if (!string.IsNullOrEmpty(criteria.RelatedObjectId))
        {
            query = query.Where(x => x.ObjectId == criteria.RelatedObjectId);
        }

        return query;
    }

    protected override IList<SortInfo> BuildSortExpression(PaymentConsentSearchCriteria criteria)
    {
        var sortInfos = criteria.SortInfos;

        if (sortInfos.IsNullOrEmpty())
        {
            sortInfos =
            [
                new SortInfo { SortColumn = nameof(PaymentConsentEntity.AcceptedDate), SortDirection = SortDirection.Descending },
                new SortInfo { SortColumn = nameof(PaymentConsentEntity.Id) },
            ];
        }

        return sortInfos;
    }
}
