using System.Collections.Generic;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.Platform.Core.Events;

namespace VirtoCommerce.PaymentModule.Core.Events;

public class StoredPaymentMethodChangedEvent : GenericChangedEntryEvent<StoredPaymentMethod>
{
    public StoredPaymentMethodChangedEvent(IEnumerable<GenericChangedEntry<StoredPaymentMethod>> changedEntries)
        : base(changedEntries)
    {
    }
}
