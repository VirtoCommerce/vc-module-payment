using System.Collections.Generic;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.Platform.Core.Events;

namespace VirtoCommerce.PaymentModule.Core.Events;

public class StoredPaymentMethodChangingEvent : GenericChangedEntryEvent<StoredPaymentMethod>
{
    public StoredPaymentMethodChangingEvent(IEnumerable<GenericChangedEntry<StoredPaymentMethod>> changedEntries)
        : base(changedEntries)
    {
    }
}
