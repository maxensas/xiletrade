using System.Threading.Tasks;
using MsBox.Avalonia;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Enums;
using MsBox.Avalonia.Models;

namespace Xiletrade.Updater.Localization;

internal static class UpdaterDialog
{
    internal static async Task ShowAsync(string title, string message, Icon icon)
    {
        var box = MessageBoxManager.GetMessageBoxCustom(new MessageBoxCustomParams
        {
            ContentTitle = title,
            ContentMessage = message,
            Icon = icon,
            ButtonDefinitions = [new ButtonDefinition { Name = UpdaterLocalization.Current.Get("Ok"), IsDefault = true, IsCancel = true }]
        });
        await box.ShowAsync();
    }
}
