using System.Runtime.CompilerServices;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Pets;
using GamesByMalcs.Melvor2.Components.PetsCompletion;
using GamesByMalcs.Melvor2.CustomControls;
using GamesByMalcs.Melvor2.Entities.Astrology;
using GamesByMalcs.Melvor2.Localization;
using GamesByMalcs.Melvor2.Modifiers;
using Godot;

namespace BetterAstrology;

internal static class Accessors
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Icon")]
    public static extern void SetPetIcon(Pet pet, Texture2D icon);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<Pets>k__BackingField")]
    public static extern ref PetsComponent? PetsOf(PetsCompletionBreakdownView view);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<PetsCompletion>k__BackingField")]
    public static extern ref PetsCompletionComponent? PetsCompletionOf(PetsCompletionBreakdownView view);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Modifiers")]
    public static extern ModifierSystem ModifiersOf(Game game);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Constellation")]
    public static extern ActiveAstrologyConstellation? ConstellationOf(SelectConstellationView view);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_SelectButton")]
    public static extern AnimatedButton SelectButtonOf(SelectConstellationView view);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Constellation")]
    public static extern ActiveAstrologyConstellation? ConstellationOf(CurrentConstellationView view);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_ConstellationInfoContainer")]
    public static extern VBoxContainer InfoContainerOf(CurrentConstellationView view);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_NextMinorNodeCost")]
    public static extern DoubleFormattedRichTextLabel NextMinorNodeCostOf(CurrentConstellationView view);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_CurrentKnowledge")]
    public static extern DoubleLabel CurrentKnowledgeOf(CurrentConstellationView view);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_CurrentKnowledge")]
    public static extern DoubleLabel CurrentKnowledgeOf(SelectConstellationView view);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_AvailableMinorNodeCount")]
    public static extern void SetAvailableMinorNodeCount(ActiveAstrologyConstellation constellation, int value);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_AvailableMajorNodeCount")]
    public static extern void SetAvailableMajorNodeCount(ActiveAstrologyConstellation constellation, int value);
}
