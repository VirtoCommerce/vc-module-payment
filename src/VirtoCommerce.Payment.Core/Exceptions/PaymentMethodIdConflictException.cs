using System;

namespace VirtoCommerce.PaymentModule.Core.Exceptions;

/// <summary>
/// Thrown when a payment method is saved with an id that differs only in letter case from the id of a saved payment method.
/// </summary>
public class PaymentMethodIdConflictException : InvalidOperationException
{
    public PaymentMethodIdConflictException()
    {
    }

    public PaymentMethodIdConflictException(string message)
        : base(message)
    {
    }

    public PaymentMethodIdConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
