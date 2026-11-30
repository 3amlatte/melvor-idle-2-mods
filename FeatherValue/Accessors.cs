using System.Runtime.CompilerServices;
using GamesByMalcs.Melvor2.Data.Currencies;

namespace FeatherValue;

internal static class Accessors
{
    // CurrencyQuantity.Quantity has a private setter; UnsafeAccessor calls it directly.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Quantity")]
    public static extern void SetQuantity(CurrencyQuantity quantity, long value);
}
