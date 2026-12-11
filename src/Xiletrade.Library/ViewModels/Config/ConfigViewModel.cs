using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Services;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;
using Xiletrade.Library.Views;

namespace Xiletrade.Library.ViewModels.Config;

[ViewModelCreation(ViewModelCreation.Container)]
public sealed partial class ConfigViewModel : ViewModelBase
{
    private readonly IMessageAdapterService _message;
    private readonly IViewManager _view;
    private readonly IKeyboardAdapterService _keyboard;
    private readonly DataManagerService _dm;
    private readonly IDataUpdaterService _updater;
    private readonly LocalizationService _localization;
    private readonly IInputService _input;
    private readonly PoeNinjaService _ninja;
    private readonly INetService _net;

    [ObservableProperty]
    private bool canSave = true;

    [ObservableProperty]
    private double viewScale = 1;

    [ObservableProperty]
    private GeneralViewModel general;

    [ObservableProperty]
    private CommonKeysViewModel commonKeys;

    [ObservableProperty]
    private AdditionalKeysViewModel additionalKeys;

    public IAutoUpdaterService AppUpdater { get; }

    // members
    internal ConfigData Config { get; set; }
    internal byte[] ConfigBackup { get; set; }

    public ConfigViewModel(IMessageAdapterService message, IViewManager view,
        IKeyboardAdapterService keyboard, DataManagerService dm,
        IDataUpdaterService updater, LocalizationService localization,
        IInputService input, PoeNinjaService ninja, INetService net, IAutoUpdaterService appUpdater)
    {
        _message = message;
        _view = view;
        _keyboard = keyboard;
        _dm = dm;
        _updater = updater;
        _localization = localization;
        _input = input;
        _ninja = ninja;
        _net = net;
        AppUpdater = appUpdater;

        ConfigBackup = _dm.LoadConfiguration(Strings.File.Config); //parentWindow
        Config = _dm.Json.Deserialize<ConfigData>(ConfigBackup);

        Initialize(true);
    }

    [RelayCommand]
    private Task CheckAppUpdate() => AppUpdater.CheckForUpdateAsync(manualCheck: true);

    [RelayCommand]
    private void SaveConfig()
    {
        int idxLangOld = Config.Options.Language;
        int idxGatewayOld = Config.Options.Gateway;
        int timeoutOld = Config.Options.TimeoutTradeApi;

        SaveConfigForm(completeWelcomeSetup: true);
        if (General.LanguageIndex != idxLangOld
            || General.GatewayIndex != idxGatewayOld)
        {
            _dm.TryInit();
        }
        // the session cookie belongs to the site of the gateway
        if (timeoutOld != Config.Options.TimeoutTradeApi || General.GatewayIndex != idxGatewayOld)
        {
            _net.InitTradeClient(Config.Options.TimeoutTradeApi);
        }
    }

    [RelayCommand]
    private void LoadDefaultConfig(object commandParameter)
    {
        var configDefault = _dm.LoadConfiguration(Strings.File.DefaultConfig);
        Config = _dm.Json.Deserialize<ConfigData>(configDefault);
        Initialize(false);

        var fullList = CommonKeys.GetListHotkey()
            .Concat(AdditionalKeys.GetListHotkey());
        foreach (var hk in fullList)
        {
            hk.IsInConflict = false;
        }
        CanSave = true;
    }

    [RelayCommand]
    private void CloseConfig(object commandParameter)
    {
        if (commandParameter is IViewBase view)
        {
            _localization.RefreshCurrentCulture();
            view.Close();
            return;
        }
    }

    [RelayCommand]
    private async Task UpdateFilters(object commandParameter)
    {
        bool allLang = commandParameter is string cmd && cmd is "all";
        General.BtnUpdateEnable = false;
        try
        {
            if (await _updater.UpdateAsync(General.LanguageIndex, allLanguages: allLang))
            {
                General.InitLeagueList();
            }
        }
        finally
        {
            General.BtnUpdateEnable = true;
        }
        Common.CollectGarbage();
    }

    [RelayCommand]
    private void OpenEditor(object commandParameter) => _view.ShowEditorView();

    [RelayCommand]
    private void OpenChatCommandsList(object commandParameter)
    {
        string url = Strings.Url.PoeWiki + "Chat_console#Commands";
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception)
        {
            _message.Show(string.Format(Resources.Resources.Ui002_Website, "PoE Wiki"), Resources.Resources.Error025_XRedirection, MessageStatus.Warning);
        }
    }

    [RelayCommand]
    private void OpenGitHubIssue(object commandParameter)
    {
        string url = "https://github.com/maxensas/xiletrade/issues";
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception)
        {
            _message.Show(string.Format(Resources.Resources.Ui002_Website, "GitHub"), Resources.Resources.Error025_XRedirection, MessageStatus.Warning);
        }
    }

    [RelayCommand]
    private void OpenPaypal(object commandParameter)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = Strings.Url.PaypalDonate, UseShellExecute = true });
        }
        catch (Exception)
        {
            _message.Show(Resources.Resources.Main126_PaypalFail, Resources.Resources.Error004_XError, MessageStatus.Warning);
        }
    }

    [RelayCommand]
    private void OpenChromeExtension(object commandParameter)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = Strings.Url.ExtensionChrome, UseShellExecute = true });
        }
        catch (Exception)
        {
            _message.Show(string.Format(Resources.Resources.Ui002_Website, "Chrome Web Store"), Resources.Resources.Error025_XRedirection, MessageStatus.Warning);
        }
    }

    [RelayCommand]
    private void OpenFirefoxExtension(object commandParameter)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = Strings.Url.ExtensionFirefox, UseShellExecute = true });
        }
        catch (Exception)
        {
            _message.Show(string.Format(Resources.Resources.Ui002_Website, "Firefox Add-ons"), Resources.Resources.Error025_XRedirection, MessageStatus.Warning);
        }
    }

    [RelayCommand]
    private void OpenDiscord(object commandParameter)
    {
        string url = "https://discord.gg/AXP5VntYgA";
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception)
        {
            _message.Show(string.Format(Resources.Resources.Ui002_Website, "Discord.gg"), Resources.Resources.Error025_XRedirection, MessageStatus.Warning);
        }
    }

    [RelayCommand]
    private void OpenLiberapay(object commandParameter)
    {
        string url = "https://liberapay.com/Xiletrade/donate";
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception)
        {
            _message.Show(string.Format(Resources.Resources.Ui002_Website, "Liberapay"), Resources.Resources.Error025_XRedirection, MessageStatus.Warning);
        }
    }

    internal void Initialize(bool initIndexCollections)
    {
        General = new(_dm, _localization, this, Config.Options, initIndexCollections);
        ViewScale = Config.Options.Scale;
        InitShortcuts();
    }

    internal void SaveConfigForm(bool completeWelcomeSetup = false)
    {
        Config.Options.Language = General.LanguageIndex;
        Config.Options.Gateway = General.GatewayIndex;
        Config.Options.Scale = General.ViewScale;
        Config.Options.Opacity = General.OpacityLevel;
        Config.Options.Autoclose = General.AutoCloseMain;

        Thread.CurrentThread.CurrentUICulture = new CultureInfo(Strings.Culture[Config.Options.Language]);

        var gameSwitch = Config.Options.GameVersion != General.GameIndex;
        Config.Options.GameVersion = General.GameIndex;
        Config.Options.League = General.League[General.LeagueIndex];

        Config.Options.SearchBeforeDay = General.SearchDayLimit;
        Config.Options.SearchFetchDetail = General.MaxFetch;
        Config.Options.TimeoutTradeApi = General.TimeoutRequest;

        Config.Options.DisableStartupMessage = General.StartupMessage;
        Config.Options.HideSameOccurs = General.RegroupResults;
        Config.Options.AutoSelectCorrupt = General.CheckCorrupted;
        Config.Options.AutoSelectPseudo = General.CheckPseudoAffix;
        Config.Options.SearchByType = General.ByBaseType;
        Config.Options.CheckUpdates = General.AutoUpdate;
        Config.Options.CheckFilters = General.AutoFilter;

        Config.Options.AutoSelectLife = General.CheckTotalLife;
        Config.Options.AutoSelectGlobalEs = General.CheckGlobalEs;
        Config.Options.AutoSelectRes = General.CheckTotalResists;
        Config.Options.AutoSelectAttr = General.CheckTotalAttributes;
        Config.Options.AutoSelectArEsEva = General.CheckTotalArmourStats;
        Config.Options.AutoSelectDps = General.CheckTotalDps;
        Config.Options.AutoSelectMinTierValue = General.CheckMinTier;
        Config.Options.AutoSelectMinPercentValue = General.CheckMinPercentage;

        Config.Options.AutoUnSelectBelowModLevel = General.CheckModLevel;
        Config.Options.ModLevel = Math.Clamp(General.ModLevel, 1, 100);

        Config.Options.AutoCheckUniques = General.CheckExplicitsUniques;
        Config.Options.AutoCheckNonUniques = General.CheckExplicitsNonUniques;
        Config.Options.AutoCheckImplicits = General.CheckImplicits;
        Config.Options.AutoCheckEnchants = General.CheckEnchants;
        Config.Options.AutoCheckCrafted = General.CheckCrafted;
        Config.Options.AutoCheckCorruptions = General.CheckCorruptions;
        Config.Options.DevMode = General.DevMode;
        Config.Options.Autopaste = General.AutoWhisper;
        Config.Options.CtrlWheel = General.CtrlWheel;
        Config.Options.AsyncMarketDefault = General.AsyncMarketDefault;
        Config.Options.FastInputs = General.FastInputs;

        var listKv = GetListHotkey();
        var listKvValue = GetListHotkeyWithValue();
        var listKvChat = GetListHotkeyChat();

        foreach (var item in Config.Shortcuts)
        {
            if (item.Fonction is Strings.Feature.chatkey 
                && AdditionalKeys.ChatKey.Hotkey.Length > 0)
            {
                item.Keycode = VerifyKeycode(AdditionalKeys.ChatKey, item.Keycode);
                continue;
            }
            if (listKv.ContainsKey(item.Fonction))
            {
                var hkVm = listKv.GetValueOrDefault(item.Fonction);
                item.Modifier = GetModCode(hkVm.Hotkey);
                item.Keycode = VerifyKeycode(hkVm, item.Keycode);
                item.Enable = hkVm.IsEnable;
                continue;
            }
            if (listKvValue.ContainsKey(item.Fonction))
            {
                var hkVm = listKvValue.GetValueOrDefault(item.Fonction);
                item.Modifier = GetModCode(hkVm.Hotkey);
                item.Keycode = VerifyKeycode(hkVm, item.Keycode);
                item.Value = hkVm.Val;
                item.Enable = hkVm.IsEnable;
                continue;
            }
            if (listKvChat.ContainsKey(item.Fonction))
            {
                var hkVm = listKvChat.GetValueOrDefault(item.Fonction);
                item.Modifier = GetModCode(hkVm.Hotkey);
                item.Keycode = VerifyKeycode(hkVm, item.Keycode);
                item.Value = hkVm.ListIndex.ToString();
                item.Enable = hkVm.IsEnable;
            }
        }

        var configToSave = _dm.Json.SerializeToUtf8<ConfigData>(Config);

        _input.DisableHotkeys();
        _dm.SaveConfiguration(configToSave, completeWelcomeSetup);
        _input.EnableHotkeys();
        if (gameSwitch)
        {
            _ = _ninja.InitLeaguesAsync();
        }
    }

    internal void InitShortcuts()
    {
        CommonKeys = new(_keyboard, _message, this);
        AdditionalKeys = new(_keyboard, _message, this);

        var listKv = GetListHotkey();
        var listKvValue = GetListHotkeyWithValue();
        var listKvChat = GetListHotkeyChat();

        foreach (var item in Config.Shortcuts)
        {
            if (item.Fonction is Strings.Feature.chatkey)
            {
                AdditionalKeys.ChatKey.Hotkey = _keyboard.Converter.ConvertToInvariantString(item.Keycode);
                continue;
            }
            if (listKv.ContainsKey(item.Fonction))
            {
                UpdateHotkey(item, listKv.GetValueOrDefault(item.Fonction));
                continue;
            }
            if (listKvValue.ContainsKey(item.Fonction))
            {
                UpdateHotkey(item, listKvValue.GetValueOrDefault(item.Fonction), haveValue: true);
                continue;
            }
            if (listKvChat.ContainsKey(item.Fonction))
            {
                UpdateHotkey(item, listKvChat.GetValueOrDefault(item.Fonction), isChat: true);
            }
        }
    }

    private void UpdateHotkey(ConfigShortcut item, HotkeyViewModel hkVm, bool haveValue = false, bool isChat = false)
    {
        hkVm.IsEnable = item.Enable;
        if (item.Keycode > 0)
        {
            hkVm.Hotkey = GetModText(item.Modifier) + _keyboard.Converter.ConvertToInvariantString(item.Keycode);
            if (isChat)
            {
                hkVm.ListIndex = int.Parse(item.Value, CultureInfo.InvariantCulture);
                return;
            }
            if (haveValue)
            {
                hkVm.Val = item.Value;
                return;
            }
        }
    }

    private Dictionary<string, HotkeyViewModel> GetListHotkey()
    {
        Dictionary<string, HotkeyViewModel> listKv = new()
        {
            { Strings.Feature.run, CommonKeys.PriceCheck },
            { Strings.Feature.bulk, CommonKeys.OpenBulk },
            { Strings.Feature.config, CommonKeys.OpenConfig },
            { Strings.Feature.close, CommonKeys.CloseWindow },
            { Strings.Feature.syndicate, CommonKeys.OpenSyndicate },
            { Strings.Feature.incursion, CommonKeys.OpenIncursion },
            { Strings.Feature.tcp, CommonKeys.TcpLogout },
            { Strings.Feature.wiki, CommonKeys.OpenWiki },
            { Strings.Feature.ninja, CommonKeys.OpenNinja },
            { Strings.Feature.lab, CommonKeys.OpenPoeLab },
            { Strings.Feature.poedb, CommonKeys.OpenPoeDb },
            { Strings.Feature.coe, CommonKeys.OpenCoe },
            { Strings.Feature.regex, CommonKeys.OpenRegexManager },
            { Strings.Feature.hideout, AdditionalKeys.Hideout },
            { Strings.Feature.whispertrade, AdditionalKeys.PasteWhisper },
            { Strings.Feature.exitchar, AdditionalKeys.CharSelection },
            { Strings.Feature.invlast, AdditionalKeys.InviteLast },
            { Strings.Feature.tradelast, AdditionalKeys.TradeLast },
            { Strings.Feature.whoislast, AdditionalKeys.WhoisLast }
        };
        return listKv;
    }

    private Dictionary<string, HotkeyViewModel> GetListHotkeyWithValue()
    {
        Dictionary<string, HotkeyViewModel> listKvValue = new()
        {
            { Strings.Feature.link1, CommonKeys.OpenCustomFirst },
            { Strings.Feature.link2, CommonKeys.OpenCustomSecond },
            { Strings.Feature.replylast, AdditionalKeys.ReplyLast },
            { Strings.Feature.tradechan, AdditionalKeys.TradeChan },
            { Strings.Feature.globalchan, AdditionalKeys.GlobalChan },
            { Strings.Feature.invite, AdditionalKeys.PartyInvite },
            { Strings.Feature.kick, AdditionalKeys.PartyKick },
            { Strings.Feature.leave, AdditionalKeys.PartyLeave },
            { Strings.Feature.afk, AdditionalKeys.SetAfk },
            { Strings.Feature.autoreply, AdditionalKeys.SetAutoReply },
            { Strings.Feature.dnd, AdditionalKeys.SetDnd }
        };

        return listKvValue;
    }

    private Dictionary<string, HotkeyViewModel> GetListHotkeyChat()
    {
        Dictionary<string, HotkeyViewModel> listKvChat = new()
        {
            { Strings.Feature.chat1, AdditionalKeys.ChatCommandFirst },
            { Strings.Feature.chat2, AdditionalKeys.ChatCommandSecond },
            { Strings.Feature.chat3, AdditionalKeys.ChatCommandThird }
        };
        return listKvChat;
    }

    private int GetModCode(string modifier) => _keyboard.GetModifierCode(modifier);

    private string GetModText(int modifier) => _keyboard.GetModifierText(modifier);

    private int VerifyKeycode(HotkeyViewModel hotkey, int keycode)
    {
        string modRet = string.Empty;
        try
        {
            if (string.IsNullOrEmpty(hotkey.Hotkey)) return 0;

            string key;
            if (hotkey.Hotkey.Contain('+'))
            {
                var idx = hotkey.Hotkey.LastIndexOf('+') + 1;
                modRet = hotkey.Hotkey.AsSpan(0, idx).ToString();
                key = hotkey.Hotkey.AsSpan(idx, hotkey.Hotkey.Length - idx).ToString();
            }
            else
            {
                key = hotkey.Hotkey;
            }
            return (int)_keyboard.Converter.ConvertFromString(key);
        }
        catch
        {
            hotkey.Hotkey = modRet + _keyboard.Converter.ConvertToString(keycode);
        }
        return keycode;
    }
}
