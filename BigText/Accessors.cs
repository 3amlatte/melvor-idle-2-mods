using System.Runtime.CompilerServices;
using GamesByMalcs.Melvor2.Settings;
using Godot;

namespace BigText;

internal static class Accessors
{
    // The Display settings view keeps its controls private. Use the normal UI Scale
    // spin box as the anchor for the Big Text row.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_WindowScale")]
    public static extern SpinBox WindowScaleOf(DisplaySettingsView view);
}
