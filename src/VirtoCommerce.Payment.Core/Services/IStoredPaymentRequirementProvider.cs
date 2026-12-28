using System.Threading.Tasks;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;

namespace VirtoCommerce.PaymentModule.Core.Services
{
    /// <summary>
    /// Tells whether paying an order must save the card, wherever the payment comes from: the checkout, the order's
    /// payment page in another browser tab, or the API. Register an implementation in a module that charges saved cards
    /// later (e.g. subscriptions); <see cref="IStoredPaymentMethodManager.GetRequirementAsync"/> asks every registered provider.
    /// </summary>
    public interface IStoredPaymentRequirementProvider
    {
        Task<StoredPaymentRequirement> GetRequirementAsync(StoredPaymentContext context);
    }
}
