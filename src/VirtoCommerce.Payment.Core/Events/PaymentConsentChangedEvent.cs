using System.Collections.Generic;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.Platform.Core.Events;

namespace VirtoCommerce.PaymentModule.Core.Events;

public class PaymentConsentChangedEvent : GenericChangedEntryEvent<PaymentConsent>
{
    public PaymentConsentChangedEvent(IEnumerable<GenericChangedEntry<PaymentConsent>> changedEntries)
        : base(changedEntries)
    {
    }
}
