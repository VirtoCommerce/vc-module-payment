using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VirtoCommerce.PaymentModule.Core.Model;
using VirtoCommerce.PaymentModule.Core.Model.Search;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Security.Authorization;
using VirtoCommerce.StoreModule.Core.Security;

namespace VirtoCommerce.PaymentModule.Data.Authorization
{
    /// <summary>
    /// Grants a payment permission when the user holds it globally, or when it is scoped
    /// (<see cref="StoreSelectedScope"/>) to the store of the requested resource.
    /// Supported resources: <see cref="PaymentMethod"/>, <see cref="PaymentMethodsSearchCriteria"/> and a store id (<see cref="string"/>).
    /// Any other resource, including null, is granted only to users with the global permission.
    /// </summary>
    public sealed class PaymentStoreAuthorizationHandler : PermissionAuthorizationHandlerBase<PaymentStoreAuthorizationRequirement>
    {
        private readonly MvcNewtonsoftJsonOptions _jsonOptions;

        public PaymentStoreAuthorizationHandler(IOptions<MvcNewtonsoftJsonOptions> jsonOptions)
        {
            _jsonOptions = jsonOptions.Value;
        }

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PaymentStoreAuthorizationRequirement requirement)
        {
            await base.HandleRequirementAsync(context, requirement);

            if (context.HasSucceeded)
            {
                return;
            }

            var storeId = context.Resource switch
            {
                PaymentMethod paymentMethod => paymentMethod.StoreId,
                PaymentMethodsSearchCriteria criteria => criteria.StoreId,
                string id => id,
                _ => null,
            };

            if (string.IsNullOrEmpty(storeId))
            {
                return;
            }

            // The same permission can come from several roles, each with its own store scopes.
            var allowedStoreIds = context.User
                .FindPermissions(requirement.Permission, _jsonOptions.SerializerSettings)
                .SelectMany(x => x.AssignedScopes ?? [])
                .OfType<StoreSelectedScope>()
                .Select(x => x.StoreId)
                .Where(x => !string.IsNullOrEmpty(x));

            if (allowedStoreIds.Any(x => x.EqualsIgnoreCase(storeId)))
            {
                context.Succeed(requirement);
            }
        }
    }
}
