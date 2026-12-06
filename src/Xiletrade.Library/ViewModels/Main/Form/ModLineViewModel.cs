using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using Xiletrade.Library.Models.Poe.Contract.Extension;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Models.Poe.Domain.Parser;
using Xiletrade.Library.Models.Poe.Domain.Parser.Flag;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Collection;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.ViewModels.Main.Form;

public sealed partial class ModLineViewModel : ViewModelBase
{
    [ObservableProperty]
    private AsyncObservableCollection<AffixFilterEntrie> affix = new();

    [ObservableProperty]
    private int affixIndex;

    [ObservableProperty]
    private int level;

    [ObservableProperty]
    private bool affixEnable = true;

    [ObservableProperty]
    private bool affixCanBeEnabled = true;

    [ObservableProperty]
    private AsyncObservableCollection<ToolTipItem> tagTip = new();

    [ObservableProperty]
    private bool tagVisible;

    [ObservableProperty]
    private string mod;

    [ObservableProperty]
    private string modTooltip;

    [ObservableProperty]
    private bool modVisible;

    [ObservableProperty]
    private string modBis;

    [ObservableProperty]
    private string modBisTooltip;

    [ObservableProperty]
    private bool modBisVisible;

    [ObservableProperty]
    private string modKind;

    [ObservableProperty]
    private string current;

    [ObservableProperty]
    private double currentSlide;

    [ObservableProperty]
    private string tier;

    [ObservableProperty]
    private string tierKind;

    [ObservableProperty]
    private string tierTag;

    [ObservableProperty]
    private double tierMin;

    [ObservableProperty]
    private double tierMax;

    [ObservableProperty]
    private AsyncObservableCollection<ToolTipItem> tierTip = new();

    [ObservableProperty]
    private string min;

    [ObservableProperty]
    private string max;

    [ObservableProperty]
    private double slideValue;

    [ObservableProperty]
    private bool isSlideReversed;

    [ObservableProperty]
    private int optionIndex;

    [ObservableProperty]
    private AsyncObservableCollection<string> option = new();

    [ObservableProperty]
    private AsyncObservableCollection<int> optionID = new();

    [ObservableProperty]
    private bool optionVisible;

    [ObservableProperty]
    private ItemFilter itemFilter;

    [ObservableProperty]
    private bool selected;

    [ObservableProperty]
    private bool preferMinMax;

    [ObservableProperty]
    private bool crafted;

    [ObservableProperty]
    private bool fractured;

    [ObservableProperty]
    private bool desecrated;

    [ObservableProperty]
    private bool mutated;

    [ObservableProperty]
    private bool corruption;

    [ObservableProperty]
    private bool enhance;

    [ObservableProperty]
    private bool vestigial;

    /// <summary>True when the mod has a min value : it can be displayed with the slider.</summary>
    internal bool IsSlidable { get; }

    /// <summary>Max value assigned by default.</summary>
    internal string DefaultMax { get; }

    /// <summary>True when the mod is filled by default with a max value only (negative value or max default position) : slider disabled.</summary>
    internal bool IsDefaultMax { get; }

    [RelayCommand]
    private void ToggleChecked(object commandParameter)
    {
        Selected = !Selected;
    }

    internal ModLineViewModel(DataManagerService dm, ItemData item, ModLine modLine, bool showMinMax)
    {
        if (modLine.AffixList?.Count > 0)
        {
            var enableSwitch = true;
            foreach (var af in modLine.AffixList)
            {
                affix.Add(af);
                if (af.IsExplicitUnique && enableSwitch)
                {
                    enableSwitch = false;
                }
            }
            affixEnable = enableSwitch;
        }
        selected = GetModSelection(dm, item, modLine, affix);
        if (selected)
        {
            if (item.Flag.Rarity.Unique)
            {
                affixCanBeEnabled = false;
            }
            else
            {
                affixEnable = true;
            }
        }
        itemFilter = modLine.ItemFilter;
        itemFilter.Disabled = !selected;
        affixIndex = modLine.AffixIndex;

        if (modLine.OptionList?.Count > 0)
        {
            foreach (var opt in modLine.OptionList)
            {
                option.Add(opt);
            }
        }
        if (modLine.OptionIdList?.Count > 0)
        {
            foreach (var id in modLine.OptionIdList)
            {
                optionID.Add(id);
            }
        }

        optionIndex = modLine.OptionIndex;
        optionVisible = optionIndex > -1;
        level = modLine.Level;
        mod = modLine.Mod.Replace(Strings.LF, " ");
        modTooltip = modLine.Mod;
        current = modLine.Current;
        tierKind = modLine.TierAffixKind;
        tier = modLine.Tier;
        tierMin = modLine.TierMin;
        tierMax = modLine.TierMax;
        tierTag = modLine.TierTag;
        if (modLine.TierList?.Count > 0)
        {
            foreach (var tip in modLine.TierList)
            {
                tierTip.Add(tip);
            }
        }
        if (modLine.TagList?.Count > 0)
        {
            tagVisible = true;
            foreach (var tag in modLine.TagList)
            {
                tagTip.Add(tag);
            }
        }

        var showModBis = modLine.ModBis?.Length > 0;
        modBisVisible = showModBis;
        modVisible = !showModBis;
        if (showModBis)
        {
            modBis = modLine.ModBis.Replace(Strings.LF, " ");
            modBisTooltip = modLine.ModBis;
        }
        min = modLine.Min;
        max = modLine.Max;

        IsSlidable = min.Length > 0;
        DefaultMax = max;
        IsDefaultMax = !IsSlidable && max.Length > 0;
        preferMinMax = !IsSlidable || showMinMax;
        slideValue = item.Flag.Viscera ? modLine.CurrentVal : min.ToDoubleEmptyField();
        currentSlide = modLine.CurrentVal;
        modKind = modLine.ModKind;
        crafted = modLine.ExplicitCrafted;
        fractured = modLine.ExplicitFractured;
        desecrated = modLine.ExplicitDesecrated;
        mutated = modLine.ExplicitMutated;
        corruption = modLine.Corruption;
        enhance = modLine.Enhance;
        vestigial = modLine.Vestigial;
    }

    private static bool GetModSelection(DataManagerService dm, ItemData item, ModLine modLine, AsyncObservableCollection<AffixFilterEntrie> affix)
    {
        var flag = item.Flag;
        var firstAffix = affix[0];
        if (firstAffix is null || modLine.AffixIndex < 0
            || modLine.AffixIndex > affix.Count) return false;

        bool selected = false;
        var opt = dm.Config.Options;
        var selAffix = affix[modLine.AffixIndex];

        var englishMod = item.Lang is not Lang.English && dm.FilterEn.GetFilterDataEntry(firstAffix.ID) 
            is var enEntry && enEntry is not null ? enEntry.Text : modLine.Mod;

        bool condLife = opt.AutoSelectLife
            && !flag.Rarity.Unique && Strings.StatTotal.IsTotalStat(englishMod, Stat.Life)
            && !englishMod.ToLowerInvariant().Contain(Strings.Word.ToStrength);
        bool condEs = opt.AutoSelectGlobalEs
            && !flag.Rarity.Unique && Strings.StatTotal.IsTotalStat(englishMod, Stat.Es) && !flag.Armour.IsArmour;
        bool condRes = opt.AutoSelectRes && !selAffix.IsImplicitEnch
            && !flag.Rarity.Unique && Strings.StatTotal.IsTotalStat(englishMod, Stat.Resist);
        bool condAttr = opt.AutoSelectAttr && item.IsPoe2 && !selAffix.IsImplicitEnch
            && !flag.Rarity.Unique && Strings.StatPoe2.IsAttribute(englishMod);

        if (selAffix.IsImplicitRegular || selAffix.IsImplicitCorruption || selAffix.IsImplicitEnch)
        {
            bool condImpAuto = opt.AutoCheckImplicits && selAffix.IsImplicitRegular || flag.Tablet || flag.Viscera;
            bool condCorruptAuto = opt.AutoCheckCorruptions && selAffix.IsImplicitCorruption;
            bool condEnchAuto = opt.AutoCheckEnchants && selAffix.IsImplicitEnch;

            bool specialImp = Strings.StatPoe1.lSpecialImplicits.Contains(selAffix.ID)
                    || ((flag.Jewellery.Amulets || flag.Jewellery.Rings)
                    && Strings.StatPoe1.lMagnitudeImplicits.Contains(selAffix.ID));

            if ((condImpAuto || condCorruptAuto || condEnchAuto)
                && !condLife && !condEs && !condRes && !condAttr
                || specialImp || IsInfluenced(modLine.ItemFilter.Id))
            {
                selected = true;
            }
        }

        if (opt.AutoCheckUniques && flag.Rarity.Unique || opt.AutoCheckNonUniques && !flag.Rarity.Unique)
        {
            bool unselectLogbook = flag.Area.Logbook && !IsLogbookRareMod(modLine.ItemFilter.Id);
            bool unselectPoe2Face = item.IsPoe2 && modLine.ItemFilter.Id.Equal(Strings.StatPoe2.BossFaceBroken);
            bool isPoe1Crafted = !item.IsPoe2 && (modLine.ItemFilter.Id.Contain(Strings.StatPoe1.Generic.Crafted)
                || selAffix.IsExplicitCrafted && !opt.AutoCheckCrafted);
            if (unselectPoe2Face || isPoe1Crafted || unselectLogbook)
            {
                selected = false;
            }
            else if (!flag.Invitation && !flag.Map.IsMap && !flag.Map.Chart && !flag.Waystones
                && !isPoe1Crafted && !condLife && !condEs && !condRes && !condAttr)
            {
                bool isChronicleRare = flag.Area.Chronicle && IsChronicleRareRoom(firstAffix.ID);
                bool isTabletRare = flag.Area.MirroredTablet && IsTabletRoom(firstAffix.ID);
                bool unselectMod = item.IsPoe2 ? ShouldUnselectPoe2Mods(dm, flag, firstAffix.ID)
                    : ShouldUnselectPoe1DpsMods(dm, flag, firstAffix.ID);

                if (!selAffix.IsImplicitRegular && !selAffix.IsImplicitCorruption
                    && !selAffix.IsImplicitEnch && !selAffix.IsImplicitScourge
                    && !selAffix.IsImplicitAugment && !unselectMod
                    && (!flag.Area.Chronicle && !flag.Area.Ultimatum && !flag.Area.MirroredTablet
                    || isChronicleRare || isTabletRare))
                {
                    selected = true;
                }
                // temp: Maligaro fix until GGG add filter for shock duration
                if (unselectMod || flag.Rarity.Unique && flag.Jewellery.Belts && firstAffix.ID is Strings.StatPoe1.StunOnYou)
                {
                    selected = false;
                }
            }
        }
        if (!flag.Rarity.Unique && opt.AutoUnSelectBelowModLevel && modLine.Level > 0 && modLine.Level < opt.ModLevel)
        {
            selected = false;
        }
        if (flag.Contracts || flag.Blueprints || (flag.MercenaryWarrant && firstAffix.ID.StartWith("mercenary.support")))
        {
            selected = false;
        }
        // logbook : the expedition boss (implicit) is always selected
        if (flag.Area.Logbook && modLine.ItemFilter.Id.Contain(Strings.StatPoe1.Generic.LogbookBoss))
        {
            selected = true;
        }

        return selected;
    }

    private static bool ShouldUnselectPoe2Mods(DataManagerService dm, ItemFlag flag, string id)
    {
        var opt = dm.Config.Options;
        var idSplit = id.Split('.');
        if (idSplit.Length < 2) return false;

        return (opt.AutoSelectArEsEva && flag.Armour.IsArmour && Strings.StatPoe2.lDefenceMods.Contains(idSplit[1]))
            || (opt.AutoSelectDps && flag.Weapon.IsWeapon && Strings.StatPoe2.lWeaponMods.Contains(idSplit[1]));
    }

    // weapon : mods already counted in the dps unselected with the dps auto selection (same as PoE2)
    private static bool ShouldUnselectPoe1DpsMods(DataManagerService dm, ItemFlag flag, string id)
    {
        if (!dm.Config.Options.AutoSelectDps || !flag.Weapon.IsWeapon || !id.TryGetStatId(out var stat))
        {
            return false;
        }
        foreach (var mod in Strings.StatPoe1.Generic.WeaponDpsMods)
        {
            if (stat.SequenceEqual(mod))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsInfluenced(ReadOnlySpan<char> filterId)
    {
        return filterId.StartWith(Strings.StatPoe1.Option.MapOccupConq)
            || filterId.StartWith(Strings.StatPoe1.Option.MapOccupElder)
            || filterId.StartWith(Strings.StatPoe1.Option.AreaInflu)
            || filterId.StartWith(Strings.StatPoe1.AreaInfluOrigin);
    }

    private static bool IsLogbookRareMod(ReadOnlySpan<char> id)
    {
        return id.Contain(Strings.StatPoe1.Generic.LogbookBoss)
            || id.Contain(Strings.StatPoe1.Generic.LogbookArea)
            || id.Contain(Strings.StatPoe1.Generic.LogbookTwice);
    }

    private static bool IsChronicleRareRoom(ReadOnlySpan<char> id) =>
        id.Contain(Strings.StatPoe1.Temple.Room01) // Apex of Atzoatl
        || id.Contain(Strings.StatPoe1.Temple.Room11) // Doryani's Institute
        || id.Contain(Strings.StatPoe1.Temple.Room15) // Apex of Ascension
        || id.Contain(Strings.StatPoe1.Temple.Room17) // Locus of Corruption
        || id.Contain(Strings.StatPoe1.Temple.Room18); // Cradle of Creation

    private static bool IsTabletRoom(ReadOnlySpan<char> id) =>
        id.Contain(Strings.StatPoe1.Lake.Tablet01) // Paradise
        || id.Contain(Strings.StatPoe1.Lake.Tablet02) // Kalandra
        || id.Contain(Strings.StatPoe1.Lake.Tablet03) // the Sun
        || id.Contain(Strings.StatPoe1.Lake.Tablet04); // Angling
}
