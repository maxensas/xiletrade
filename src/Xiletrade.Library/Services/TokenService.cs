using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web;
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
    public OAuthToken CacheToken { get; private set; }
    public OAuthToken CustomToken { get; private set; }

    public TokenService(ILogger<TokenService> logger, IMessageAdapterService message, 
        DataManagerService dm)
    {
        _message = message;
        _dm = dm;
        // loaded with the service : the services depending on it (trade client of NetService : session cookie)
        // are created before the task bar refreshes the authentication state
        LoadTokens();

#if DEBUG
        logger.LogInformation("Service launched");
#endif
    }
    public void ClearTokens()
    {
        TokenStorage.DeleteTokens();
        CacheToken = null;
        CustomToken = null;
    }

    public void LoadTokens()
    {
        try
        {
            CacheToken = TokenStorage.LoadToken(_dm);
            CustomToken = TokenStorage.LoadToken(_dm, useCustom: true);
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
            TokenStorage.SaveToken(_dm, token, useCustom);
            if (useCustom)
            {
                CustomToken = token;
            }
            else
            {
                CacheToken = token;
            }
            return true;
        }
        catch (Exception ex) 
        {
            _message.Show(ex.GetFormated(), Resources.Resources.Ui016_TokenSaveError, MessageStatus.Error);
        }
        return false;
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
            if (int.TryParse(queryParams["expires_in"], out var expireInDays))
            {
                return new(token, expireInDays);
            }
            return new(token, 2592000);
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

    private static class TokenStorage
    {
        private static readonly string AppFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            , Common.GetAppName() , Common.GetHash(Environment.UserName));
        private static readonly string TokenPath = Path.Combine(AppFolder, Common.GetHash(Environment.UserName));
        private static readonly string CustomTokenPath = Path.Combine(AppFolder, Common.GetHash(Environment.UserName + Environment.MachineName));
        private static readonly string KeyPath = Path.Combine(AppFolder, Common.GetHash(Environment.MachineName));
        
        private static string GetPath(bool useCustom) => useCustom ? CustomTokenPath : TokenPath;

        internal static OAuthToken LoadToken(DataManagerService dm, bool useCustom = false)
        {
            try
            {
                var path = GetPath(useCustom);
                if (!File.Exists(path)) return null;

                var key = GetOrCreateKey();
                var allBytes = File.ReadAllBytes(path);

                using var aes = Aes.Create();
                aes.Key = key;
                aes.IV = allBytes[..16];

                var decryptor = aes.CreateDecryptor();
                var cipherBytes = allBytes[16..];
                var plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
                
                var token = dm.Json.Deserialize<OAuthToken>(plainBytes);
                if (token is not null && token.IsExpired())
                {
                    DeleteToken(useCustom);
                    return null;
                }
                return token;
            }
            catch (Exception)
            {
                throw;
            }
        }

        internal static void SaveToken(DataManagerService dm, OAuthToken token, bool useCustom = false)
        {
            try
            {
                EnsureAppFolder();

                var plainBytes = dm.Json.SerializeToUtf8<OAuthToken>(token);

                var key = GetOrCreateKey();
                using var aes = Aes.Create();
                aes.Key = key;
                aes.GenerateIV();

                var encryptor = aes.CreateEncryptor();
                var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

                var path = GetPath(useCustom);
                using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
                fs.Write(aes.IV, 0, aes.IV.Length);
                fs.Write(cipherBytes, 0, cipherBytes.Length);
            }
            catch (Exception)
            {
                throw;
            }
        }

        internal static void DeleteTokens()
        {
            if (Directory.Exists(AppFolder))
                Directory.Delete(AppFolder, recursive: true);
        }

        internal static void DeleteToken(bool isCustomToken = false)
        {
            if (!Directory.Exists(AppFolder))
            {
                return;
            }
            var cleanAll = File.Exists(GetPath(isCustomToken)) && !File.Exists(GetPath(!isCustomToken));
            if (cleanAll)
            {
                Directory.Delete(AppFolder, recursive: true);
                return;
            }

            var path = GetPath(isCustomToken);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static void EnsureAppFolder()
        {
            if (!Directory.Exists(AppFolder))
                Directory.CreateDirectory(AppFolder);
        }

        private static byte[] GetOrCreateKey()
        {
            if (File.Exists(KeyPath))
                return File.ReadAllBytes(KeyPath);

            using var rng = RandomNumberGenerator.Create();
            var key = new byte[32]; // 256 bits
            rng.GetBytes(key);

            File.WriteAllBytes(KeyPath, key);
            return key;
        }
    }
}
