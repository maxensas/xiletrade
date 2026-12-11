using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Models.Poe.Contract.Extension;
using Xiletrade.Library.Services;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Collection;
using Xiletrade.Library.Shared.Enum;
using Xiletrade.Library.ViewModels.TaskBar;

namespace Xiletrade.Library.ViewModels.Editor;

[ViewModelCreation(ViewModelCreation.Container)]
public sealed partial class EditorViewModel : ViewModelBase
{
    private readonly ITokenService _tokenService;
    private readonly IMessageAdapterService _message;
    private readonly DataManagerService _dm;
    private readonly TaskBarViewModel _taskBarVm;
    private readonly INotificationService _notif;
    private readonly INetService _net;

    [ObservableProperty]
    private AsyncObservableCollection<ConfigMods> dangerousMods = new();

    [ObservableProperty]
    private AsyncObservableCollection<ConfigMods> rareMods = new();

    [ObservableProperty]
    private AsyncObservableCollection<ModOption> parser = new();

    [ObservableProperty]
    private AsyncObservableCollection<EditorModViewModel> filter = new();

    [ObservableProperty]
    private AsyncObservableCollection<EditorModViewModel> duplicate = new();

    [ObservableProperty]
    private string configLocation;

    [ObservableProperty]
    private string parserLocation;

    [ObservableProperty]
    private string filterLocation;

    [ObservableProperty]
    private string searchField;

    [ObservableProperty]
    private double viewScale;

    [ObservableProperty]
    private string poeSessId;

    public EditorViewModel(ITokenService tokenService, IMessageAdapterService message,
        DataManagerService dm, TaskBarViewModel taskBarVm, INotificationService notif, INetService net)
    {
        _net = net;
        _dm = dm;
        _tokenService = tokenService;
        _message = message;
        _taskBarVm = taskBarVm;
        _notif = notif;

        viewScale = _dm.Config.Options.Scale;
        string dataPath = DataManagerService.DataDirectory;
        string langPath = System.IO.Path.Combine(dataPath, "Lang", Strings.Culture[_dm.Config.Options.Language]);

        configLocation = System.IO.Path.Combine(dataPath, Strings.File.Config);
        parserLocation = System.IO.Path.Combine(langPath, Strings.File.ParsingRules);
        filterLocation = System.IO.Path.Combine(langPath, Strings.File.Filters);

        InitVm(null);
    }

    [RelayCommand]
    private async Task SaveChanges(object commandParameter)
    {
        _dm.Parser.Mods = [.. Parser.Where(x => x.Replace is "equals" or "contains" && x.Old.Length > 0 && x.New.Length > 0)];
        var fileToSave = _dm.Json.SerializeToUtf8<ParserData>(_dm.Parser);
        await _dm.SaveFileAsync(fileToSave, ParserLocation);

        _dm.Config.DangerousMapMods = [.. DangerousMods.Where(x => x.Id.Length > 0 && x.Id.Contain("stat_"))];
        _dm.Config.RareItemMods = [.. RareMods.Where(x => x.Id.Length > 0 && x.Id.Contain("stat_"))];
        fileToSave = _dm.Json.SerializeToUtf8<ConfigData>(_dm.Config);
        await _dm.SaveFileAsync(fileToSave, ConfigLocation);
    }

    [RelayCommand]
    private void AddPoeId(object commandParameter)
    {
        if (string.IsNullOrEmpty(PoeSessId))
        {
            return; // nothing entered (#143)
        }
        if (RegexUtil.MD5().IsMatch(PoeSessId))
        {
            _tokenService.TryInitToken(PoeSessId, useCustom: true);
            _taskBarVm.RefreshAuthenticationState();

            var validity = _tokenService.CustomToken is not null;
            if (validity)
            {
                // the trade client takes the new session at once (cookie), no restart
                _net.InitTradeClient(_dm.Config.Options.TimeoutTradeApi);
                _message.Show(Resources.Resources.Editor056_TokenValid, Resources.Resources.Editor058_TokenValidation, MessageStatus.Information);
                return;
            }
        }
        _message.Show(Resources.Resources.Editor057_TokenInvalid, Resources.Resources.Editor058_TokenValidation, MessageStatus.Error);
        PoeSessId = string.Empty;
    }

    [RelayCommand]
    private void RemovePoeId(object commandParameter)
    {
        var auth = _tokenService.CacheToken is not null ? "\n" + Resources.Resources.Editor059_OAuthRemoved : string.Empty;
        var poeid = _tokenService.CustomToken is not null ? "\n" + Resources.Resources.Editor060_CookieRemoved : string.Empty;
        _tokenService.ClearTokens();
        _net.InitTradeClient(_dm.Config.Options.TimeoutTradeApi); // session cookie removed
        
        _message.Show(string.Format(Resources.Resources.Editor061_AllTokensRemoved, auth, poeid)
            , Resources.Resources.Editor062_TokenRemoval, MessageStatus.Information);

        PoeSessId = string.Empty;
    }
    /*
    [RelayCommand]
    private async Task Test(object commandParameter)
    {
        var ms = _serviceProvider.GetRequiredService<IMessageAdapterService>();
        var mvm = _serviceProvider.GetRequiredService<TaskBarViewModel>();
        if (!mvm.Authenticated)
        {
            ms.Show("You are not authenticated", "Test command", MessageStatus.Information);
            return;
        }
        
        try
        {
            var service = _serviceProvider.GetRequiredService<NetService>();
            var idCur = "/" + GetPreviousHourUnixTimestamp();
            var sResult = await service.SendHTTPBytes(Strings.CurrencyExchangeApi + idCur, Client.Xiletrade);
            //var sResult = await service.SendHTTPBytes(Strings.ApiLeague, Client.Xiletrade);
            ms.Show(string.Format("Request sent with success \r\n\r\n Response lenght: {0}"
                , sResult.Length), "Test command", MessageStatus.Information);
        }
        catch (Exception ex)
        {
            ms.Show(ex.GetFormated(), "Test error", MessageStatus.Error);
        }
    }
    */
    private static long GetPreviousHourUnixTimestamp()
    {
        var nowLocal = DateTime.Now;

        var startOfCurrentHour = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day,
            nowLocal.Hour, 0, 0, nowLocal.Kind);

        var previousHour = startOfCurrentHour.AddHours(-1);
        var previousHourUtc = previousHour.ToUniversalTime();
        return new DateTimeOffset(previousHourUtc).ToUnixTimeSeconds();
    }

    [RelayCommand]
    private void InitVm(object commandParameter)
    {
        Parser.Clear();
        foreach (var modOption in _dm.Parser.Mods)
        {
            Parser.Add(new()
            {
                Id = modOption.Id,
                New = modOption.New,
                Old = modOption.Old,
                Replace = modOption.Replace,
                Stat = modOption.Stat
            });
        }
        SearchField = string.Empty;
        Filter.Clear();
        DangerousMods.Clear();

        foreach (var modOption in _dm.Config.DangerousMapMods)
        {
            DangerousMods.Add(new()
            {
                Id = modOption.Id,
                Text = modOption.Text
            });
        }

        RareMods.Clear();
        foreach (var modOption in _dm.Config.RareItemMods)
        {
            RareMods.Add(new()
            {
                Id = modOption.Id,
                Text = modOption.Text
            });
        }
    }

    [RelayCommand]
    private void SearchFilter(object commandParameter)
    {
        Filter.Clear();
        var search = SearchField.Length > 0;
        if (!search)
        {
            return;
        }
        var entrieMatches = _dm.Filter.EnumerateEntries(searchField: SearchField);
        if (entrieMatches is not null)
        {
            int nb = 0;
            foreach (var match in entrieMatches)
            {
                Filter.Add(new()
                {
                    Num = nb,
                    Id = match.ID,
                    Type = match.Type,
                    Text = match.Text
                });
                nb++;
            }
        }
    }

    [RelayCommand]
    private void ShowDuplicates(object commandParameter)
    {
        try
        {
            Duplicate.Clear();

            var groups = new Dictionary<string, List<FilterResultEntrie>>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in _dm.Filter.EnumerateEntries())
            {
                var key = $"{entry.Text}|{entry.Type}";
                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<FilterResultEntrie>();
                    groups[key] = list;
                }
                list.Add(entry);
            }

            int num = 0;
            var duplicates = Strings.StatPoe2.DicDuplicates;
            foreach (var group in groups.Values)
            {
                if (group.Count < 2)
                    continue;

                foreach (var entry in group)
                {
                    var constant = string.Empty;
                    foreach (var tuple in duplicates)
                    {
                        if (entry.ID.Contain(tuple.Key))
                        {
                            constant = tuple.Value;
                        } 
                    }
                    Duplicate.Add(new()
                    {
                        Num = num++,
                        Id = entry.ID,
                        Type = entry.Type,
                        Constant = constant,
                        Text = entry.Text
                    });
                }
            }
        }
        catch (Exception ex) 
        {
            _message.Show(ex.Message, Resources.Resources.Error004_XError, MessageStatus.Error);
        }
    }

    // Temp
    [RelayCommand]
    private void TestNotif(object commandParameter)
    {
        var msg = new Models.Application.Notification.ToastNotification(title: Resources.Resources.Editor002_TestNotification, message: Resources.Resources.Ui007_TestMessage);
        _notif.Show(msg);
    }
}
