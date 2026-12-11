using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.Notification;
using Xiletrade.Library.Models.GitHub.Contract;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.Services;

public sealed class AutoUpdaterService : ObservableObject, IAutoUpdaterService
{
    private readonly ILogger<AutoUpdaterService> _logger;
    private readonly IViewManager _view;
    private readonly INotificationService _notifications;
    private readonly INetService _net;
    private Version _latestVersion;

    public Version InstalledVersion { get; } = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(1, 0);

    public Version LatestVersion
    {
        get => _latestVersion;
        private set => SetProperty(ref _latestVersion, value);
    }

    public AutoUpdaterService(ILogger<AutoUpdaterService> logger, IViewManager view,
        INotificationService notifications, INetService net)
    {
        _logger = logger;
        _view = view;
        _notifications = notifications;
        _net = net;

#if DEBUG
        logger.LogInformation("Service launched");
#endif
    }

    private const string ASSETNAME = "Xiletrade_win-x64.7z";
    private const int DELETE_ATTEMPTS = 5;

    // Copy of the updater run during an update (see Xiletrade.Updater, Util/Relocation.cs).
    private static readonly string _updaterFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Xiletrade", "Updater");

    public async Task DeleteUpdaterFolderAsync()
    {
        // the updater exits just after launching the application : its files may still be locked for a moment
        for (int attempt = 0; attempt < DELETE_ATTEMPTS && Directory.Exists(_updaterFolder); attempt++)
        {
            try
            {
                Directory.Delete(_updaterFolder, true);
                DeleteIfEmpty(Path.GetDirectoryName(_updaterFolder));
                return;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            await Task.Delay(1000);
        }
    }

    // %LOCALAPPDATA%\Xiletrade is only removed when nothing else uses it
    private static void DeleteIfEmpty(string folder)
    {
        try
        {
            Directory.Delete(folder);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public async Task CheckForUpdateAsync(bool manualCheck = false)
    {
        try
        {
            var release = await GetAvailableUpdateAsync(manualCheck);
            if (release is not null)
            {
                _view.ShowUpdateView(release);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Checking for application updates failed");
            ShowCheckFailure(manualCheck);
        }
    }

    /// <summary>
    /// Gets the latest compatible update if a newer version is available.
    /// </summary>
    private async Task<GitHubRelease> GetAvailableUpdateAsync(bool manualCheck)
    {
        var release = await _net.GetFromJsonAsync<GitHubRelease>(Strings.Github.ApiLatestRelease, Client.GitHub);
        if (release is null)
        {
            ShowCheckFailure(manualCheck);
            return null;
        }

        bool findAsset = false;
        foreach (var rel in release.Assets)
        {
            if (rel.Name is ASSETNAME)
            {
                findAsset = true;
                break;
            }
        }

        if (!findAsset)
        {
            ShowCheckFailure(manualCheck);
            return null;
        }
        
        var latestVersionStr = release.TagName.StartsWith('v') ? release.TagName[1..] : release.TagName;
        if (Version.TryParse(latestVersionStr, out var latestVersion))
        {
            LatestVersion = latestVersion;
            if (latestVersion > InstalledVersion)
            {
                return release;
            }
            if (manualCheck)
            {
                _notifications.Show(new ToastNotification(Resources.Resources.Update008_TitleNoUpdate,
                    Resources.Resources.Update005_NoUpdate));
            }
            return null;
        }

        ShowCheckFailure(manualCheck);
        return null;
    }

    private void ShowCheckFailure(bool manualCheck)
    {
        if (manualCheck)
        {
            _notifications.Show(new ToastNotification(Resources.Resources.Update009_TitleError,
                Resources.Resources.Update006_Error, NotificationStatus.Error));
        }
    }
}
