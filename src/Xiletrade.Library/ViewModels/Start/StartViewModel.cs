using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Xiletrade.Library.Models.Application.Configuration.Domain;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Collection;
using Xiletrade.Library.Shared.Enum;
using Xiletrade.Library.Views;

namespace Xiletrade.Library.ViewModels.Start;

[ViewModelCreation(ViewModelCreation.Container)]
public sealed partial class StartViewModel : ViewModelBase
{
    private readonly DataManagerService _dm;
    private readonly LocalizationService _localization;

    //property
    [ObservableProperty]
    private AsyncObservableCollection<Language> language;

    [ObservableProperty]
    private int languageIndex;
    
    partial void OnLanguageIndexChanged(int value) 
    {
        if (value < 0)
        {
            return;
        }

        Config.Options.Gateway = LanguageIndex;
        UpdateLanguage();
    }

    [ObservableProperty]
    private int gameIndex;
    
    partial void OnGameIndexChanged(int value) 
    {
        if (value < 0)
        {
            return;
        }

        Config.Options.GameVersion = GameIndex;
        UpdateConfig();
    }

    [ObservableProperty]
    private double viewScale;

    //member
    private ConfigData Config { get; set; }

    public StartViewModel(DataManagerService dm, LocalizationService localization)
    {
        _dm = dm;
        _localization = localization;

        viewScale = _dm.Config.Options.Scale;
        Config = _dm.Json.Deserialize<ConfigData>(_dm.Json.SerializeToUtf8<ConfigData>(_dm.Config));

        language = new()
        {
            new(Lang.English, "English"),
            new(Lang.Korean, "한국어"),
            new(Lang.French, "Français"),
            new(Lang.Spanish, "Castellano"),
            new(Lang.German, "Deutsch"),
            new(Lang.Portuguese, "Português"),
            new(Lang.Russian, "Русский"),
            new(Lang.Thai, "ภาษาไทย"),
            new(Lang.Taiwanese, "正體中文"),
            new(Lang.Chinese, "简体中文"),
            new(Lang.Japanese, "日本語")
        };
        languageIndex = Config.Options.Language;
        gameIndex = Config.Options.GameVersion;
    }

    [RelayCommand]
    private void CloseStart(object commandParameter)
    {
        if (commandParameter is IViewBase view && UpdateConfig(completeWelcomeSetup: true))
        {
            view.Close();
        }
    }

    private void UpdateLanguage()
    {
        Config.Options.Language = LanguageIndex;

        _localization.RefreshCurrentCulture(LanguageIndex);
        UpdateConfig();
    }

    private bool UpdateConfig(bool completeWelcomeSetup = false)
    {
        var configToSave = _dm.Json.SerializeToUtf8<ConfigData>(Config);
        if (!_dm.SaveConfiguration(configToSave, completeWelcomeSetup))
        {
            return false;
        }
        _dm.TryInit();
        return true;
    }
}
