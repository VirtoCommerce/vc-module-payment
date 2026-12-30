using System.Collections.Generic;
using VirtoCommerce.PaymentModule.Core.Model.StoredCredentials;
using VirtoCommerce.Platform.Core.Events;

namespace VirtoCommerce.PaymentModule.Core.Events;

public class PaymentConsentChangingEvent : GenericChangedEntryEvent<PaymentConsent>
{
    public PaymentConsentChangingEvent(IEnumerable<GenericChangedEntry<PaymentConsent>> changedEntries)
        : base(changedEntries)
    {
    }
}
