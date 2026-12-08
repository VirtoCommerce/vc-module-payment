using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirtoCommerce.PaymentModule.Core;
using VirtoCommerce.PaymentModule.Core.Exceptions;
using VirtoCommerce.PaymentModule.Core.Model;
using VirtoCommerce.PaymentModule.Core.Model.Search;
using VirtoCommerce.PaymentModule.Core.Services;
using VirtoCommerce.PaymentModule.Data.Authorization;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.PaymentModule.Web.Controllers.Api
{
    [Route("api/payment")]
    [Authorize]
    public class PaymentModuleController : Controller
    {
        private readonly IPaymentMethodsRegistrar _paymentMethodsRegistrar;
        private readonly IPaymentMethodsService _paymentMethodCrudService;
        private readonly IPaymentMethodsSearchService _paymentMethodsSearchService;
        private readonly IAuthorizationService _authorizationService;

        public PaymentModuleController(
            IPaymentMethodsRegistrar paymentMethodsRegistrar,
            IPaymentMethodsService paymentMethodsService,
            IPaymentMethodsSearchService paymentMethodsSearchService,
            IAuthorizationService authorizationService)
        {
            _paymentMethodsRegistrar = paymentMethodsRegistrar;
            _paymentMethodCrudService = paymentMethodsService;
            _paymentMethodsSearchService = paymentMethodsSearchService;
            _authorizationService = authorizationService;
        }

        [HttpGet]
        [Route("")]
        [Authorize(ModuleConstants.Security.Permissions.Read)]
        public async Task<ActionResult<PaymentMethod>> GetRegisteredPaymentMethods()
        {
            var result = await _paymentMethodsRegistrar.GetRegisteredPaymentMethods();
            return Ok(result);
        }

        /// <summary>
        /// Requires the global payment:read permission, or payment:read scoped to criteria.StoreId.
        /// </summary>
        [HttpPost]
        [Route("search")]
        public async Task<ActionResult<PaymentMethodsSearchResult>> SearchPaymentMethods([FromBody] PaymentMethodsSearchCriteria criteria)
        {
            if (!await IsAuthorizedAsync(criteria, ModuleConstants.Security.Permissions.Read))
            {
                return Forbid();
            }

            var result = await _paymentMethodsSearchService.SearchNoCloneAsync(criteria);
            return Ok(result);
        }

        /// <summary>
        /// Requires the global payment:read permission, or payment:read scoped to the store of the payment method.
        /// For an id that does not exist, a user with the global permission gets an empty result and a user with
        /// a store-scoped permission gets 403, so store-scoped users cannot probe which ids exist.
        /// </summary>
        [HttpGet]
        [Route("{id}")]
        public async Task<ActionResult<PaymentMethod>> GetPaymentMethodById(string id)
        {
            var result = await _paymentMethodCrudService.GetNoCloneAsync(id);

            if (!await IsAuthorizedAsync(result, ModuleConstants.Security.Permissions.Read))
            {
                return Forbid();
            }

            return Ok(result);
        }

        /// <summary>
        /// Requires the global payment:update permission, or payment:update scoped to the store of the payment method.
        /// When the payment method already exists, the user must also be authorized for its current store,
        /// so a method cannot be moved to (or taken over from) a store the user does not manage.
        /// Returns 400 when the id differs only in letter case from the id of a saved payment method.
        /// </summary>
        [HttpPut]
        [Route("")]
        public async Task<ActionResult<PaymentMethod>> UpdatePaymentMethod([FromBody] PaymentMethod paymentMethod)
        {
            if (paymentMethod == null)
            {
                return BadRequest();
            }

            if (!await IsAuthorizedAsync(paymentMethod, ModuleConstants.Security.Permissions.Update))
            {
                return Forbid();
            }

            if (!string.IsNullOrEmpty(paymentMethod.Id))
            {
                var existingPaymentMethod = await _paymentMethodCrudService.GetNoCloneAsync(paymentMethod.Id);

                if (existingPaymentMethod != null &&
                    !existingPaymentMethod.StoreId.EqualsIgnoreCase(paymentMethod.StoreId) &&
                    !await IsAuthorizedAsync(existingPaymentMethod, ModuleConstants.Security.Permissions.Update))
                {
                    return Forbid();
                }
            }

            try
            {
                await _paymentMethodCrudService.SaveChangesAsync([paymentMethod]);
            }
            catch (PaymentMethodIdConflictException ex)
            {
                return BadRequest(ex.Message);
            }

            return Ok(paymentMethod);
        }

        /// <summary>
        /// Checks a payment permission for a resource: a <see cref="PaymentMethod"/>, a <see cref="PaymentMethodsSearchCriteria"/>
        /// or a store id. Override to change how the endpoints of this controller are authorized.
        /// </summary>
        protected virtual async Task<bool> IsAuthorizedAsync(object resource, string permission)
        {
            var result = await _authorizationService.AuthorizeAsync(User, resource, new PaymentStoreAuthorizationRequirement(permission));
            return result.Succeeded;
        }
    }
}
