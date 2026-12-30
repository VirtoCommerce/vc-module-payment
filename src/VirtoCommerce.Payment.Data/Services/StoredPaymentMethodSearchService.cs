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

public class StoredPaymentMethodSearchService : SearchService<StoredPaymentMethodSearchCriteria, StoredPaymentMethodSearchResult, StoredPaymentMethod, StoredPaymentMethodEntity>, IStoredPaymentMethodSearchService
{
    public StoredPaymentMethodSearchService(Func<IPaymentRepository> repositoryFactory, IPlatformMemoryCache platformMemoryCache, IStoredPaymentMethodService crudService, IOptions<CrudOptions> crudOptions)
        : base(repositoryFactory, platformMemoryCache, crudService, crudOptions)
    {
    }

    protected override IQueryable<StoredPaymentMethodEntity> BuildQuery(IRepository repository, StoredPaymentMethodSearchCriteria criteria)
    {
        var query = ((IPaymentRepository)repository).StoredPaymentMethods;

        if (!string.IsNullOrEmpty(criteria.StoreId))
        {
            query = query.Where(x => x.StoreId == criteria.StoreId);
        }

        if (!string.IsNullOrEmpty(criteria.CustomerId))
        {
            query = query.Where(x => x.CustomerId == criteria.CustomerId);
        }

        if (!string.IsNullOrEmpty(criteria.OrganizationId))
        {
            query = query.Where(x => x.OrganizationId == criteria.OrganizationId);
        }
        else if (criteria.OrganizationIdIsEmpty)
        {
            query = query.Where(x => x.OrganizationId == null || x.OrganizationId == string.Empty);
        }

        if (!string.IsNullOrEmpty(criteria.PaymentMethodCode))
        {
            query = query.Where(x => x.PaymentMethodCode == criteria.PaymentMethodCode);
        }

        if (!criteria.Statuses.IsNullOrEmpty())
        {
            query = query.Where(x => criteria.Statuses.Contains(x.Status));
        }

        if (!string.IsNullOrEmpty(criteria.InitialOrderId))
        {
            query = query.Where(x => x.InitialOrderId == criteria.InitialOrderId);
        }

        if (!string.IsNullOrEmpty(criteria.InitialPaymentId))
        {
            query = query.Where(x => x.InitialPaymentId == criteria.InitialPaymentId);
        }

        return query;
    }

    protected override IList<SortInfo> BuildSortExpression(StoredPaymentMethodSearchCriteria criteria)
    {
        var sortInfos = criteria.SortInfos;

        if (sortInfos.IsNullOrEmpty())
        {
            sortInfos =
            [
                new SortInfo { SortColumn = nameof(StoredPaymentMethodEntity.IsDefault), SortDirection = SortDirection.Descending },
                new SortInfo { SortColumn = nameof(StoredPaymentMethodEntity.CreatedDate), SortDirection = SortDirection.Descending },
                new SortInfo { SortColumn = nameof(StoredPaymentMethodEntity.Id) },
            ];
        }

        return sortInfos;
    }
}
