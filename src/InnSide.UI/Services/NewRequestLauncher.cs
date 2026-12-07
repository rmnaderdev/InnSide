using InnSide.Contracts.Requests;
using InnSide.UI.Components.Requests;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace InnSide.UI.Services;

/// <summary>
/// Opens New request from anywhere: a bottom sheet on phones, a centered dialog from 960px
/// (docs/DESIGN.md "New request"). Confirms with a snackbar that links to the new request.
/// </summary>
public sealed class NewRequestLauncher(
    IDialogService dialogs,
    IBrowserViewportService viewport,
    ISnackbar snackbar,
    NavigationManager navigation)
{
    public async Task OpenAsync()
    {
        var dialog = await dialogs.ShowSheetAsync<NewRequestDialog>(viewport, "New request");
        if (await dialog.Result is { Canceled: false, Data: RequestDetailDto created })
        {
            var request = created.Request;
            snackbar.Add($"{request.DisplayNumber} sent to {request.Department.Name}", Severity.Success, config =>
            {
                config.Action = "View";
                config.ActionColor = Color.Inherit;
                config.OnClick = _ =>
                {
                    navigation.NavigateTo(RequestText.Href(request));
                    return Task.CompletedTask;
                };
            });
        }
    }
}
