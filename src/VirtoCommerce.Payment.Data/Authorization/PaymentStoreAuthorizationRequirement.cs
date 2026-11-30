using VirtoCommerce.Platform.Security.Authorization;

namespace VirtoCommerce.PaymentModule.Data.Authorization
{
    /// <summary>
    /// Requires a payment permission, either granted globally or scoped to the store that owns the resource.
    /// </summary>
    public sealed class PaymentStoreAuthorizationRequirement : PermissionAuthorizationRequirement
    {
        public PaymentStoreAuthorizationRequirement(string permission)
            : base(permission)
        {
        }
    }
}
