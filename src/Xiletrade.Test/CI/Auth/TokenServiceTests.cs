using Microsoft.Extensions.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Moq;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using Xiletrade.Library.Models.Application.Notification;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Services;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;
using Xiletrade.Library.ViewModels.Editor;
using Xiletrade.Library.ViewModels.TaskBar;
using Xiletrade.Test.Configuration;

namespace Xiletrade.Test.CI.Auth;

public class TokenServiceTests : LibServiceConfiguration, IDisposable
{
    private const string OAuthValue = "test-token-123";
    private const string OAuthQuery = "access_token=" + OAuthValue + "&expires_in=3600";
    private const string SessionCookie = "0123456789abcdef0123456789abcdef";
    private static readonly byte[] LiveQuery = "{}"u8.ToArray();
    private static readonly byte[] LiveResult = """{"id":"test-search"}"""u8.ToArray();

    private readonly DirectoryInfo _storage = Directory.CreateTempSubdirectory("Xiletrade-TokenService-");
    private readonly Mock<INetService> _net = new();
    private readonly Mock<IUIService> _ui = new();
    private readonly ServiceProvider _provider;
    private readonly ITokenService _token;

    public TokenServiceTests()
    {
        _ui.Setup(ui => ui.Invoke(It.IsAny<Action>())).Callback<Action>(action => action());
        _provider = BuildProvider();
        _token = _provider.GetRequiredService<ITokenService>();
    }

    protected override void ReplaceSideEffects(IServiceCollection services)
    {
        base.ReplaceSideEffects(services);
        services.Replace(ServiceDescriptor.Singleton(_net.Object));
        services.Replace(ServiceDescriptor.Singleton(_ui.Object));
        services.Replace(ServiceDescriptor.Singleton(Mock.Of<IMessageAdapterService>()));
        services.Replace(ServiceDescriptor.Singleton<ITokenService>(provider => new TokenService(
            provider.GetRequiredService<ILogger<TokenService>>(),
            provider.GetRequiredService<IMessageAdapterService>(),
            provider.GetRequiredService<DataManagerService>(),
            _storage.FullName)));
    }

    [Fact]
    public void _01_Init_Token_With_Valid_Query_Returns_AccessToken()
    {
        // Arrange
        var earliestExpiry = DateTimeOffset.UtcNow.AddHours(1);

        // Act
        var success = _token.TryInitToken(OAuthQuery);
        var token = _token.CacheToken;

        // Assert
        Assert.True(success);
        Assert.NotNull(token);
        Assert.Equal(OAuthValue, token.AccessToken);
        Assert.False(token.IsExpired());
        Assert.True(token.HasKnownExpiry);
        Assert.InRange(token.ExpiresAt, earliestExpiry, DateTimeOffset.UtcNow.AddHours(1));

        _token.LoadTokens();
        Assert.True(_token.CacheToken.HasKnownExpiry);
        Assert.Equal(token.ExpiresAt, _token.CacheToken.ExpiresAt);
    }

    [Fact]
    public void _02_Init_Token_With_Bad_Query_Returns_Null_Token()
    {
        // Arrange
        var query = "foo=bar";

        // Act
        _token.ClearTokens();
        var result = _token.TryInitToken(query);

        // Assert
        Assert.False(result);
        Assert.Null(_token.CacheToken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeleteToken_RemovesOnlyTheSelectedCredential(bool useCustom)
    {
        Assert.True(_token.TryInitToken(OAuthQuery));
        Assert.True(_token.TryInitToken(SessionCookie, useCustom: true));

        Assert.True(_token.DeleteToken(useCustom));
        Assert.False(_token.TryGetToken(out _, useCustom));
        Assert.True(_token.TryGetToken(out var retained, !useCustom));
        Assert.Equal(useCustom ? OAuthValue : SessionCookie, retained);

        _token.LoadTokens();
        Assert.False(_token.TryGetToken(out _, useCustom));
        Assert.True(_token.TryGetToken(out retained, !useCustom));
        Assert.Equal(useCustom ? OAuthValue : SessionCookie, retained);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeleteToken_ReturnsFalseForAnAbsentCredential(bool useCustom)
    {
        Assert.False(_token.DeleteToken(useCustom));
    }

    [Fact]
    public void TokensChanged_IsSentOncePerSuccessfulMutation()
    {
        var recipient = new List<(string OAuth, string Session)>();
        var messenger = WeakReferenceMessenger.Default;
        messenger.Register<List<(string OAuth, string Session)>, TokensChangedMessage>(recipient,
            (changes, _) => changes.Add((_token.CacheToken?.AccessToken, _token.CustomToken?.AccessToken)));

        try
        {
            _token.LoadTokens();
            _token.ClearTokens();
            Assert.False(_token.TryInitToken("foo=bar"));
            Assert.Empty(recipient);

            Assert.True(_token.TryInitToken(OAuthQuery));
            Assert.True(_token.TryInitToken(SessionCookie, useCustom: true));
            Assert.True(_token.DeleteToken(useCustom: true));
            Assert.False(_token.DeleteToken(useCustom: true));
            _token.ClearTokens();
            _token.ClearTokens();

            Assert.Equal([(OAuthValue, null), (OAuthValue, SessionCookie), (OAuthValue, null), (null, null)], recipient);
        }
        finally
        {
            messenger.UnregisterAll(recipient);
        }
    }

    [Fact]
    public void LegacyOAuthEntry_HasAnUnknownExpiry()
    {
        var json = _provider.GetRequiredService<DataManagerService>().Json;
        var token = json.Deserialize<OAuthToken>(
            """{"AccessToken":"legacy-token","ExpiresAt":"2040-01-01T00:00:00+00:00"}"""u8.ToArray());

        Assert.Equal("legacy-token", token.AccessToken);
        Assert.False(token.HasKnownExpiry);
    }

    [Fact]
    public async Task ProtocolReceipt_RefreshesEditorAndTaskbarOnTheUiThread()
    {
        var updates = new Queue<Action>();
        _ui.Setup(ui => ui.Invoke(It.IsAny<Action>())).Callback<Action>(updates.Enqueue);
        var editor = _provider.GetRequiredService<EditorViewModel>();
        var taskbar = _provider.GetRequiredService<TaskBarViewModel>();
        var handler = new ProtocolUrlHandler(_provider.GetRequiredService<IMessageAdapterService>(),
            _token, _net.Object, _provider.GetRequiredService<DataManagerService>());

        await Task.Run(() =>
        {
            handler.Handle("xiletrade://oauth?" + OAuthQuery);
            handler.Handle("xiletrade://session?id=" + SessionCookie);
        }, TestContext.Current.CancellationToken);

        Assert.False(editor.HasReceivedTokens);
        Assert.False(taskbar.Authenticated);
        while (updates.TryDequeue(out var refresh))
        {
            refresh();
        }

        Assert.True(editor.HasReceivedTokens);
        Assert.True(editor.HasOAuthToken);
        Assert.True(editor.HasSessionCookie);
        Assert.Equal("test…-123", editor.MaskedOAuthToken);
        Assert.Equal("0123…cdef", editor.MaskedSessionCookie);
        Assert.NotEmpty(editor.OAuthExpiryText);
        Assert.True(taskbar.Authenticated);
    }

    [Fact]
    public void Editor_MasksShortTokensAndUpdatesOnOAuthDeletion()
    {
        Assert.True(_token.TryInitToken("access_token=12345678&expires_in=3600"));
        var editor = _provider.GetRequiredService<EditorViewModel>();
        var taskbar = _provider.GetRequiredService<TaskBarViewModel>();

        Assert.Equal("••••", editor.MaskedOAuthToken);
        Assert.True(taskbar.Authenticated);

        editor.DeleteTokenCommand.Execute(false);

        Assert.False(editor.HasReceivedTokens);
        Assert.Empty(editor.MaskedOAuthToken);
        Assert.Empty(editor.OAuthExpiryText);
        Assert.False(taskbar.Authenticated);
        _net.Verify(net => net.InitTradeClient(It.IsAny<int>()), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Editor_SessionDeletionRebuildsTradeClientAndClosesLiveSearch(bool clearAll)
    {
        Assert.True(_token.TryInitToken(OAuthQuery));
        Assert.True(_token.TryInitToken(SessionCookie, useCustom: true));
        var editor = _provider.GetRequiredService<EditorViewModel>();
        var live = _provider.GetRequiredService<LiveSearchService>();
        var read = new TaskCompletionSource<ValueWebSocketReceiveResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var socket = new Mock<WebSocket>();
        socket.SetupGet(connection => connection.State).Returns(WebSocketState.Open);
        socket.Setup(connection => connection.ReceiveAsync(It.IsAny<Memory<byte>>(), It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<ValueWebSocketReceiveResult>(read.Task));
        socket.Setup(connection => connection.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, It.IsAny<CancellationToken>()))
            .Callback(() => read.TrySetResult(new(0, WebSocketMessageType.Close, endOfMessage: true)))
            .Returns(Task.CompletedTask);
        _net.Setup(net => net.ConnectTradeSocketAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(socket.Object);
        _net.Setup(net => net.SendHTTPBytes(It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<string>(), Client.Trade, false, null))
            .ReturnsAsync(LiveResult);
        _net.Setup(net => net.InitTradeClient(It.IsAny<int>()))
            .Callback(() => Assert.Null(_token.CustomToken));

        Assert.True(await live.StartAsync(LiveQuery, "Test", null, null));
        Assert.True(live.IsRunning);
        if (clearAll)
        {
            editor.RemovePoeIdCommand.Execute(null);
        }
        else
        {
            editor.DeleteTokenCommand.Execute(true);
        }

        Assert.False(editor.HasSessionCookie);
        Assert.Equal(!clearAll, editor.HasOAuthToken);
        Assert.False(live.IsRunning);
        _net.Verify(net => net.InitTradeClient(It.IsAny<int>()), Times.Once);
        socket.Verify(connection => connection.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task LiveSearch_DiscardsPendingResultAfterCookieDeletion()
    {
        Assert.True(_token.TryInitToken(SessionCookie, useCustom: true));
        var editor = _provider.GetRequiredService<EditorViewModel>();
        var live = _provider.GetRequiredService<LiveSearchService>();
        var response = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        _net.Setup(net => net.SendHTTPBytes(It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<string>(), Client.Trade, false, null))
            .Returns(response.Task);

        var start = live.StartAsync(LiveQuery, "Test", null, null);
        Assert.False(start.IsCompleted);
        editor.DeleteTokenCommand.Execute(true);
        response.SetResult(LiveResult);

        Assert.False(await start);
        Assert.False(live.IsRunning);
        _net.Verify(net => net.ConnectTradeSocketAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(0)]
    public async Task QueuedTradeRequest_UsesCookieContainerFromRebuiltClient(int newTimeout)
    {
        Assert.True(_token.TryInitToken(SessionCookie, useCustom: true));
        var cancellation = TestContext.Current.CancellationToken;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var net = new NetService(_provider.GetRequiredService<ILogger<NetService>>(),
            _token, _provider.GetRequiredService<DataManagerService>(),
            handler => new HttpClient(new HeldTradeHandler(handler, release.Task)));
        var originalClient = net.GetClient(Client.Trade);
        var requests = Enumerable.Range(0, 5)
            .Select(_ => net.SendHTTPBytes(Strings.Api.Trade, Client.Trade)).ToArray();

        try
        {
            var queuedRequest = net.SendHTTPBytes(Strings.Api.Trade, Client.Trade);
            Assert.False(queuedRequest.IsCompleted);

            Assert.True(_token.DeleteToken(useCustom: true));
            net.InitTradeClient(newTimeout);
            Assert.NotSame(originalClient, net.GetClient(Client.Trade));

            release.SetResult();
            Assert.Empty(await queuedRequest.WaitAsync(cancellation));
            foreach (var response in await Task.WhenAll(requests).WaitAsync(cancellation))
            {
                Assert.Equal("POESESSID=" + SessionCookie, Encoding.UTF8.GetString(response));
            }
        }
        finally
        {
            release.TrySetResult();
            net.GetClient(Client.Trade).Dispose();
            originalClient.Dispose();
        }
    }

    private sealed class HeldTradeHandler(SocketsHttpHandler transport, Task release) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await release.WaitAsync(cancellationToken);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent(transport.CookieContainer.GetCookieHeader(request.RequestUri))
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                transport.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public void Dispose()
    {
        _provider.Dispose();
        if (Directory.Exists(_storage.FullName))
        {
            Directory.Delete(_storage.FullName, recursive: true);
        }
    }
}

