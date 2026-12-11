using Microsoft.Extensions.Logging;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Web;
using Xiletrade.Library.Models.Application.Notification;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.Services;

/// <summary>
/// Service used to handle PoE OAuth token.
/// </summary>
public class TokenService : ITokenService
{
    private readonly IMessageAdapterService _message;
    private readonly DataManagerService _dm;
    private readonly TokenStorage _storage;
    private readonly Lock _gate = new();
    public OAuthToken CacheToken { get; private set; }
    public OAuthToken CustomToken { get; private set; }

    public TokenService(ILogger<TokenService> logger, IMessageAdapterService message, 
        DataManagerService dm)
        : this(logger, message, dm, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Common.GetAppName(), Common.GetHash(Environment.UserName)))
    {
    }

    internal TokenService(ILogger<TokenService> logger, IMessageAdapterService message,
        DataManagerService dm, string storageFolder)
    {
        _message = message;
        _dm = dm;
        _storage = new(storageFolder);
        // loaded with the service : the services depending on it (trade client of NetService : session cookie)
        // are created before the task bar refreshes the authentication state
        LoadTokens();

#if DEBUG
        logger.LogInformation("Service launched");
#endif
    }
    public void ClearTokens()
    {
        var changed = false;
        try
        {
            lock (_gate)
            {
                changed = DeleteStoredToken(useCustom: false);
                changed |= DeleteStoredToken(useCustom: true);
                _storage.DeleteEmptyFolder();
            }
        }
        finally
        {
            if (changed)
            {
                WeakReferenceMessenger.Default.Send(new TokensChangedMessage());
            }
        }
    }

    public bool DeleteToken(bool useCustom)
    {
        try
        {
            lock (_gate)
            {
                if (!DeleteStoredToken(useCustom))
                {
                    return false;
                }
                _storage.DeleteEmptyFolder();
            }
        }
        catch (Exception ex)
        {
            _message.Show(ex.GetFormated(), Resources.Resources.Editor062_TokenRemoval, MessageStatus.Error);
            return false;
        }
        WeakReferenceMessenger.Default.Send(new TokensChangedMessage());
        return true;
    }

    private bool DeleteStoredToken(bool useCustom)
    {
        var removedFromDisk = _storage.DeleteToken(useCustom);
        var token = useCustom ? CustomToken : CacheToken;
        if (useCustom)
        {
            CustomToken = null;
        }
        else
        {
            CacheToken = null;
        }
        return removedFromDisk || token is not null;
    }

    public void LoadTokens()
    {
        try
        {
            lock (_gate)
            {
                CacheToken = _storage.LoadToken(_dm);
                CustomToken = _storage.LoadToken(_dm, useCustom: true);
            }
        }
        catch (Exception ex)
        {
            _message.Show(ex.GetFormated(), Resources.Resources.Ui015_TokenLoadError, MessageStatus.Error);
        }
    }

    public bool TryInitToken(ReadOnlySpan<char> query, bool useCustom = false)
    {
        var token = useCustom ? GetTokenFromString(query) : GetTokenFromQuery(query);
        if (token is null)
        {
            return false;
        }
        try
        {
            lock (_gate)
            {
                _storage.SaveToken(_dm, token, useCustom);
                if (useCustom)
                {
                    CustomToken = token;
                }
                else
                {
                    CacheToken = token;
                }
            }
        }
        catch (Exception ex) 
        {
            _message.Show(ex.GetFormated(), Resources.Resources.Ui016_TokenSaveError, MessageStatus.Error);
            return false;
        }
        WeakReferenceMessenger.Default.Send(new TokensChangedMessage());
        return true;
    }

    public bool TryGetToken(out string token, bool useCustom = false)
    {
        // TODO add missing logic
        // An HTTP 401 error will occur when the token has expired or has been revoked.
        var tokenObject = useCustom ? CustomToken : CacheToken;
        if (tokenObject is not null)
        {
            token = tokenObject.AccessToken; 
            return true;
        }
        token = string.Empty;
        return false;
    }

    private static OAuthToken GetTokenFromQuery(ReadOnlySpan<char> query)
    {
        var queryParams = HttpUtility.ParseQueryString(query.ToString());
        if (queryParams.Count > 1
            && query.Contain("access_token") && query.Contain("expires_in"))
        {
            var token = queryParams["access_token"];
            if (string.IsNullOrEmpty(token))
            {
                return null;
            }
            const int fallbackLifetimeInSeconds = 2592000;
            var hasKnownExpiry = int.TryParse(queryParams["expires_in"], NumberStyles.None,
                CultureInfo.InvariantCulture, out var expiresInSeconds);
            return new()
            {
                AccessToken = token,
                ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(hasKnownExpiry ? expiresInSeconds : fallbackLifetimeInSeconds),
                HasKnownExpiry = hasKnownExpiry
            };
        }
        return null;
    }

    private static OAuthToken GetTokenFromString(ReadOnlySpan<char> valString)
    {
        if (!RegexUtil.MD5().IsMatch(valString))
        {
            return null;
        }
        return new(valString, 2592000);
    }

    private sealed class TokenStorage(string appFolder)
    {
        private readonly string _tokenPath = Path.Combine(appFolder, Common.GetHash(Environment.UserName));
        private readonly string _customTokenPath = Path.Combine(appFolder, Common.GetHash(Environment.UserName + Environment.MachineName));
        private readonly string _keyPath = Path.Combine(appFolder, Common.GetHash(Environment.MachineName));

        private string GetPath(bool useCustom) => useCustom ? _customTokenPath : _tokenPath;

        internal OAuthToken LoadToken(DataManagerService dm, bool useCustom = false)
        {
            var path = GetPath(useCustom);
            if (!File.Exists(path)) return null;

            var key = GetOrCreateKey();
            var allBytes = File.ReadAllBytes(path);

            using var aes = Aes.Create();
            aes.Key = key;
            aes.IV = allBytes[..16];

            using var decryptor = aes.CreateDecryptor();
            var cipherBytes = allBytes[16..];
            var plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);

            var token = dm.Json.Deserialize<OAuthToken>(plainBytes);
            if (token is not null && token.IsExpired())
            {
                DeleteToken(useCustom);
                DeleteEmptyFolder();
                return null;
            }
            return token;
        }

        internal void SaveToken(DataManagerService dm, OAuthToken token, bool useCustom)
        {
            Directory.CreateDirectory(appFolder);
            var plainBytes = dm.Json.SerializeToUtf8<OAuthToken>(token);

            using var aes = Aes.Create();
            aes.Key = GetOrCreateKey();
            aes.GenerateIV();

            using var encryptor = aes.CreateEncryptor();
            var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

            var path = GetPath(useCustom);
            var tempPath = path + ".tmp";
            try
            {
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
                {
                    stream.Write(aes.IV);
                    stream.Write(cipherBytes);
                }
                File.Move(tempPath, path, overwrite: true);
            }
            finally
            {
                File.Delete(tempPath);
            }
        }

        internal bool DeleteToken(bool useCustom)
        {
            if (!Directory.Exists(appFolder))
            {
                return false;
            }
            var path = GetPath(useCustom);
            var existed = File.Exists(path);
            File.Delete(path);
            return existed;
        }

        internal void DeleteEmptyFolder()
        {
            if (File.Exists(_tokenPath) || File.Exists(_customTokenPath) || !Directory.Exists(appFolder))
            {
                return;
            }
            try
            {
                Directory.Delete(appFolder, recursive: true);
            }
            catch (IOException)
            {
                // Cleanup can be retried after both token files have been removed.
            }
            catch (UnauthorizedAccessException)
            {
                // Cleanup can be retried after both token files have been removed.
            }
        }

        private byte[] GetOrCreateKey()
        {
            if (File.Exists(_keyPath))
                return File.ReadAllBytes(_keyPath);

            var key = RandomNumberGenerator.GetBytes(32);
            File.WriteAllBytes(_keyPath, key);
            return key;
        }
    }
}
