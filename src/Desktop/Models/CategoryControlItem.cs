using CommunityToolkit.Mvvm.ComponentModel;
using ForagerCraftingAccelerator.Core.IPC;

namespace ForagerCraftingAccelerator.Desktop.Models;

/// <summary>
/// UI item for an independent crafting category control.
/// IsEnabled reflects ONLY confirmed native state (reverts if IPC fails).
/// </summary>
public sealed partial class CategoryControlItem : ObservableObject
{
    public CraftCategory Category { get; }
    public string DisplayName { get; }

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private double _effectiveMultiplier = 1.0;

    [ObservableProperty]
    private bool _isConfirmedByNative;

    public CategoryControlItem(CraftCategory category, string displayName)
    {
        Category = category;
        DisplayName = displayName;
    }
}
