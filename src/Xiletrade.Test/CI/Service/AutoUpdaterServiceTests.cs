using System.Net;
using System.Net.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xiletrade.Library.Models.Application.Notification;
using Xiletrade.Library.Models.GitHub.Contract;
using Xiletrade.Library.Services;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;
using Resources = Xiletrade.Library.Resources.Resources;

namespace Xiletrade.Test.CI.Service;

public class AutoUpdaterServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rate_Limited_Check_Only_Shows_A_Toast_When_Requested(bool manualCheck)
    {
        var net = new Mock<INetService>();
        net.Setup(service => service.GetFromJsonAsync<GitHubRelease>(Strings.Github.ApiLatestRelease, Client.GitHub))
            .ThrowsAsync(new HttpRequestException("Rate limit exceeded", null, HttpStatusCode.Forbidden));
        var notifications = new Mock<INotificationService>();
        var view = new Mock<IViewManager>();
        var updater = new AutoUpdaterService(NullLogger<AutoUpdaterService>.Instance,
            view.Object, notifications.Object, net.Object);

        await updater.CheckForUpdateAsync(manualCheck);

        net.Verify(service => service.GetFromJsonAsync<GitHubRelease>(Strings.Github.ApiLatestRelease, Client.GitHub),
            Times.Once);
        if (manualCheck)
        {
            notifications.Verify(service => service.Show(It.Is<ToastNotification>(toast =>
                toast.Title == Resources.Update009_TitleError && toast.Message == Resources.Update006_Error
                && toast.Status == NotificationStatus.Error)), Times.Once);
        }
        notifications.VerifyNoOtherCalls();
        view.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Up_To_Date_Check_Only_Shows_A_Toast_When_Requested(bool manualCheck)
    {
        var net = new Mock<INetService>();
        net.Setup(service => service.GetFromJsonAsync<GitHubRelease>(Strings.Github.ApiLatestRelease, Client.GitHub))
            .ReturnsAsync(new GitHubRelease
            {
                TagName = "v0.0.0",
                Assets = [new GitHubAsset { Name = "Xiletrade_win-x64.7z" }]
            });
        var notifications = new Mock<INotificationService>();
        var view = new Mock<IViewManager>();
        var updater = new AutoUpdaterService(NullLogger<AutoUpdaterService>.Instance,
            view.Object, notifications.Object, net.Object);

        await updater.CheckForUpdateAsync(manualCheck);

        net.Verify(service => service.GetFromJsonAsync<GitHubRelease>(Strings.Github.ApiLatestRelease, Client.GitHub),
            Times.Once);
        if (manualCheck)
        {
            notifications.Verify(service => service.Show(It.Is<ToastNotification>(toast =>
                toast.Title == Resources.Update008_TitleNoUpdate && toast.Message == Resources.Update005_NoUpdate
                && toast.Status == NotificationStatus.Information)), Times.Once);
        }
        notifications.VerifyNoOtherCalls();
        view.VerifyNoOtherCalls();
    }
}
