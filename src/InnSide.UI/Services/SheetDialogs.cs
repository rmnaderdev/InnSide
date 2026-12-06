using MudBlazor;

namespace InnSide.UI.Services;

/// <summary>
/// Opens a form dialog the way the app's forms open (docs/DESIGN.md "New request"): a bottom sheet
/// on phones, a centered dialog from 960px. Give the dialog's <c>MudDialog</c> the
/// <c>innside-sheet</c> class and a <see cref="Components.SheetHeader"/>.
/// </summary>
public static class SheetDialogs
{
    public static async Task<IDialogReference> ShowSheetAsync<TDialog>(
        this IDialogService dialogs, IBrowserViewportService viewport, string title)
        where TDialog : Microsoft.AspNetCore.Components.IComponent
    {
        var desktop = await viewport.IsMediaQueryMatchAsync("(min-width: 960px)");
        var options = new DialogOptions
        {
            Position = desktop ? DialogPosition.Center : DialogPosition.BottomCenter,
            MaxWidth = MaxWidth.Small,
            FullWidth = true,
            NoHeader = true,
            CloseOnEscapeKey = true,
            BackdropClick = true,
        };

        return await dialogs.ShowAsync<TDialog>(title, options);
    }
}
