using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.Configuration.DTO.Extension;
using Xiletrade.Library.Models.Ninja.Contract;
using Xiletrade.Library.Models.Poe.Contract.Extension;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Models.Poe.Domain.Parser;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared;
using Xiletrade.Library.ViewModels.Main;

namespace Xiletrade.Library.Models.Ninja.Domain;

internal sealed record NinjaInfo : NinjaInfoBase
{
    private readonly string _lvlMin;
    private readonly string _qualMin;
    private readonly string[] _implicits; // viscera : english texts of the trade website

    internal string SubType { get; }
    internal bool Map { get; }
    internal bool Viscera { get; }

    internal NinjaInfo(DataManagerService dm, PoeNinjaService ninja, MainViewModel vm) : base(dm, ninja, vm)
    {
        var item = _vm.Item;
        var xItem = new XiletradeItem(_dm, _vm.Form);

        _lvlMin = (item.Flag.Gem.IsGem ? xItem.GemLevel : xItem.Lvl).Min.ToStr();
        _qualMin = xItem.Quality.Min.ToStr();

        League = _vm.Form.League[_vm.Form.LeagueIndex];
        Map = item.Flag.Map.IsMap;
        Viscera = item.Flag.Viscera;
        Name = GetName(xItem, item);
        _implicits = Viscera ? GetImplicitTexts(xItem) : [];

        var subLink = GetSubLink(xItem, item, out bool isForbidden);
        var itemLink = subLink.Split('/');
        if (itemLink.Length is not 3)
        {
            return;
        }
        Link = Strings.Url.PoeNinja + subLink;
        VerifiedLink = true;
        Type = GetNinjaType(item, isForbidden);
        SubType = itemLink[2];
        Url = Strings.Api.NinjaItem + League + "&type=" + Type;
    }

    private static string GetName(XiletradeItem xItem, ItemData item)
    {
        if (item.Flag.Rarity.Unique)
        {
            return item.NameEn;
        }
        if (item.Flag.Viscera)
        {
            // poe.ninja : one line by grade ("Greater Infested Torso")
            return item.VisceraGrade.Length > 0 ? item.VisceraGrade + " " + item.TypeEn : item.TypeEn;
        }
        if (!item.Flag.Map.IsMap)
        {
            return item.TypeEn;
        }

        var prefix = item.Flag.Map.Blight ? "Blighted "
            : item.Flag.Map.BlightRavaged ? "Blight-ravaged "
            : string.Empty;
        var guardianName = new MapInfluence(xItem).GuardianName;
        if (!string.IsNullOrEmpty(guardianName))
        {
            prefix = guardianName + " ";
        }

        return prefix + item.TypeEn;
    }

    private string GetSubLink(XiletradeItem xItem, ItemData item, out bool isForbidden)
    {
        bool useBase = false, useName = false, useLvl = false, useInfluence = false;
        var tab = string.Empty;
        var type = string.Empty;
        var itemBaseType = item.TypeEn.Replace(" ", "-").Replace("'", string.Empty)
            .Replace("(", string.Empty).Replace(")", string.Empty).ToLowerInvariant();
        var itemName = GetFormatedNinjaName(xItem, item);
        
        isForbidden = item.Flag.Rarity.Unique && itemName is "forbidden-flame" or "forbidden-flesh";

        var leagueKind = _dm.League.Result[0].Id.ToLowerInvariant();
        var ninjaLeague = "standard/";

        var leagueSelect = _dm.League.Result.FirstOrDefault(x => x.Text == League);
        if (leagueSelect is not null)
        {
            var leagueUrl = _ninja.GetLeagueUrl(leagueSelect.Text);
            if (leagueUrl.Length > 0)
            {
                leagueKind = leagueUrl;
                ninjaLeague = leagueUrl + "/";
            }
        }

        if (item.Flag.Wombgift)
        {
            tab = "wombgifts";
            useBase = true;
            useLvl = true;
        }
        if (item.Flag.Invitation)
        {
            tab = "invitations";
            useBase = true;
        }
        if (item.Flag.Vial)
        {
            tab = "vials";
            useBase = true;
        }
        if (item.Flag.Tag.CapturedBeast)
        {
            tab = "beasts";
            useBase = true;
        }
        if (item.Flag.Map.Fragment)
        {
            tab = "fragments";
            useBase = true;
        }
        if (item.Flag.Area.Chronicle)
        {
            tab = "temples";
            useName = true;
        }
        if (item.Flag.Gem.IsGem)
        {
            tab = "skill-gems";
            useBase = true;
        }
        if (item.Flag.Map.IsMap)
        {
            var prefix = item.Flag.Rarity.Unique ? "unique-"
                : item.Flag.Map.BlightRavaged ? "blight-ravaged-" 
                : item.Flag.Map.Blight ? "blighted-" : string.Empty;
            tab = prefix + "maps/";
        }
        if (item.Flag.Slot.Flask)
        {
            if (item.Flag.Rarity.Unique)
            {
                tab = "unique-flasks";
                useName = true;
            }
            else
            {
                tab = "base-types";
            }
        }
        if (item.Flag.Jewel.IsJewel)
        {
            if (item.Flag.Rarity.Unique)
            {
                tab = isForbidden ? "forbidden-jewels" : "unique-jewels";
                useBase = !isForbidden;
                useName = true;
            }
            else if (item.Flag.Jewel.Cluster)
            {
                tab = "cluster-jewels";
                //itemBaseType
                useBase = false;
                useName = true;
                useLvl = true;
            }
            else
            {
                tab = "base-types";
                useBase = true;
                useLvl = true;
            }
        }
        if (item.Flag.Weapon.IsWeapon)
        {
            useBase = true;
            if (item.Flag.Rarity.Unique)
            {
                tab = "unique-weapons";
                useName = true;
            }
            else
            {
                tab = "base-types";
                useLvl = true;
                useInfluence = true;
            }
        }
        if (item.Flag.Armour.IsArmour)
        {
            useBase = true;
            if (item.Flag.Rarity.Unique)
            {
                tab = "unique-armours";
                useName = true;
            }
            else
            {
                tab = "base-types";
                useLvl = true;
                useInfluence = true;
            }
        }
        if (item.Flag.Jewellery.IsJewellery)
        {
            useBase = true;
            if (item.Flag.Rarity.Unique)
            {
                tab = "unique-accessories";
                useName = true;
            }
            else
            {
                tab = "base-types";
                useLvl = true;
                useInfluence = true;
            }
        }
        if (item.Flag.SanctumRelic)
        {
            tab = "unique-relics";
            itemName += "-relic";
            useName = true;
        }
        if (item.Flag.Slot.Tincture)
        {
            tab = "unique-tinctures";
            useName = true;
        }
        if (item.Flag.Viscera)
        {
            // one line by base and implicits : its id is added to the link when found (see GetNinjaValueAsync)
            tab = "viscera/";
            useBase = false;
            useName = false;
            useLvl = false;
            useInfluence = false;
        }

        if (!item.Flag.Map.IsMap)
        {
            if (!(!useName && !useBase))
            {
                tab += "/";
            }

            if (useName && useBase)
                tab += itemName + "-" + itemBaseType;
            else if (useName && !useBase)
                tab += itemName;
            else if (!useName && useBase)
                tab += itemBaseType;

            if (useLvl)
            {
                int lvlTemp = 1;
                if (int.TryParse(_lvlMin, CultureInfo.InvariantCulture, out int lvl))
                {
                    lvlTemp = lvl;
                }
                if (!item.Flag.Jewel.Cluster && !item.Flag.Wombgift)
                {
                    tab += lvlTemp <= 82 ? "-82"
                        : lvlTemp == 83 ? "-83"
                        : lvlTemp == 84 ? "-84"
                        : lvlTemp == 85 ? "-85"
                        : lvlTemp >= 86 ? "-86"
                        : string.Empty;
                }
                if (item.Flag.Jewel.Cluster)
                {
                    tab += lvlTemp >= 84 ? "-84"
                        : lvlTemp >= 75 ? "-75"
                        : lvlTemp >= 68 ? "-68"
                        : lvlTemp >= 50 ? "-50"
                        : "-1";
                }
                if (item.Flag.Wombgift)
                {
                    tab += lvlTemp >= 84 ? "-84"
                        : lvlTemp >= 75 ? "-75"
                        : lvlTemp >= 68 ? "-68"
                        : lvlTemp >= 40 ? "-40"
                        : lvlTemp >= 1 ? "-1"
                        : string.Empty;
                }
            }

            if (item.Flag.Slot.Tincture)
            {
                tab += "-tincture";
            }

            if (useInfluence && xItem.IsInfluenced)
            {
                var influences = new[]
                { 
                    (xItem.InfShaper, nameof(Resources.Resources.Main037_Shaper)),
                    (xItem.InfElder, nameof(Resources.Resources.Main038_Elder)),
                    (xItem.InfCrusader, nameof(Resources.Resources.Main039_Crusader)),
                    (xItem.InfRedeemer, nameof(Resources.Resources.Main040_Redeemer)),
                    (xItem.InfHunter, nameof(Resources.Resources.Main041_Hunter)),
                    (xItem.InfWarlord, nameof(Resources.Resources.Main042_Warlord))
                };

                var rm = Resources.Resources.ResourceManager;
                var cult = CultureInfo.InvariantCulture;
                foreach ((var influence, var txt) in influences)
                {
                    if (influence)
                    {
                        tab += "-" + rm.GetString(txt, cult).ToLowerInvariant();
                    }
                }
            }

            if (item.Flag.Gem.IsGem)
            {
                string addC = string.Empty;
                int lvlTemp = 1;
                if (_lvlMin.Length > 0 && int.TryParse(_lvlMin, CultureInfo.InvariantCulture, out int val))
                {
                    lvlTemp = val;
                }
                bool awakened = itemName.Contain("awakened");
                bool bigSup = itemName.Contain("empower-support") || itemName.Contain("enlighten-support") || itemName.Contain("enhance-support");
                if (lvlTemp is 6 && awakened)
                {
                    tab += "-6";
                    addC = "c";
                }
                else if (lvlTemp is 4 && bigSup)
                {
                    tab += "-4";
                    addC = "c";
                }
                else if (lvlTemp < 20)
                {
                    tab += "-1";
                }
                else if (lvlTemp is 20)
                    tab += "-20";
                else if (lvlTemp is 21)
                {
                    tab += "-21";
                    addC = "c";
                }

                if (!bigSup)
                {
                    if (int.TryParse(_qualMin, NumberStyles.Any, CultureInfo.InvariantCulture, out int qualTemp))
                    {
                        if (qualTemp >= 20 && qualTemp < 23)
                            tab += "-20";
                        else if (qualTemp is 23)
                        {
                            tab += "-23";
                            addC = "c";
                        }
                    }
                }

                if (addC.Length is 0 && itemName.Contain("vaal"))
                {
                    addC = "c";
                }
                tab += addC;

            }

            if (isForbidden && xItem.ItemFilters.Count is 1)
            {
                var txt = _dm.Config.Options.Language is 0 ? xItem.ItemFilters[0].Text 
                    : _dm.FilterEn.GetFilterDataEntry(xItem.ItemFilters[0].Id)?.Text;
                if (!string.IsNullOrEmpty(txt))
                {
                    var kind = ExtractForbiddenKind(txt);
                    if (!string.IsNullOrEmpty(kind))
                    {
                        tab += "-" + kind.ToLowerInvariant().Replace(" ", "-");
                    }
                }
            }
        }

        return ninjaLeague + tab;
    }

    private static string ExtractForbiddenKind(ReadOnlySpan<char> text)
    {
        var start = "Allocates";
        var end = "if you have the matching";

        var startIndex = text.IdxOf(start);

        if (startIndex < 0)
            return string.Empty;

        startIndex += start.Length;

        var endIndex = text[startIndex..].IdxOf(end);

        if (endIndex < 0)
            return string.Empty;

        var result = text.Slice(startIndex, endIndex).Trim();

        return result.IsEmpty ? string.Empty : result.ToString();
    }

    private string GetFormatedNinjaName(XiletradeItem xItem, ItemData item)
    {
        var itemName = GetFormatedEnglishName(xItem, item);
        if (item.Flag.Rarity.Unique)
        {
            if (itemName is "voices" && xItem.ItemFilters.Count is 2)
            {
                var seekFilter = xItem.ItemFilters.FirstOrDefault(x => x.Id is "explicit.stat_1085446536");
                if (seekFilter?.Min > 1)
                {
                    itemName += "-" + seekFilter.Min + "-passives";
                }
                return itemName;
            }
            if (itemName is "vessel-of-vinktar" && xItem.ItemFilters.Count is 5)
            {
                string stat_attack = "explicit.stat_4292531291";
                string stat_spells = "explicit.stat_4108305628";
                string stat_conv = "explicit.stat_660386148";
                //string stat_pen = "explicit.stat_4164990693";
                List<string> stats = new() { stat_attack, stat_spells, stat_conv, /*stat_pen*/ };

                var seekFilter = xItem.ItemFilters.FirstOrDefault(x => stats.Contains(x.Id));
                if (seekFilter is not null)
                {
                    itemName += seekFilter.Id == stat_attack ? "-added-attacks"
                        : seekFilter.Id == stat_spells ? "-added-spells"
                        : seekFilter.Id == stat_conv ? "-conversion" : string.Empty;
                }
                return itemName;
            }
            if (itemName is "impresence" && xItem.ItemFilters.Count > 0)
            {
                string stat_chaos = "explicit.stat_3531280422";
                string stat_physical = "explicit.stat_960081730";
                string stat_fire = "explicit.stat_321077055";
                string stat_lightning = "explicit.stat_1334060246";
                string stat_cold = "explicit.stat_2387423236";
                List<string> stats = new() { stat_chaos, stat_physical, stat_fire, stat_lightning, stat_cold };

                var seekFilter = xItem.ItemFilters.FirstOrDefault(x => stats.Contains(x.Id));
                if (seekFilter is not null)
                {
                    itemName += seekFilter.Id == stat_chaos ? "-chaos"
                        : seekFilter.Id == stat_physical ? "-physical"
                        : seekFilter.Id == stat_fire ? "-fire"
                        : seekFilter.Id == stat_lightning ? "-lightning"
                        : seekFilter.Id == stat_cold ? "-cold"
                        : string.Empty;
                }
                return itemName;
            }
            if (itemName is "yriels-fostering" && xItem.ItemFilters.Count > 0)
            {
                string stat_chaos = "explicit.stat_2152491486";
                string stat_physical = "explicit.stat_242822230";
                string stat_speed = "explicit.stat_3597737983";
                List<string> stats = new() { stat_chaos, stat_physical, stat_speed };

                var seekFilter = xItem.ItemFilters.FirstOrDefault(x => stats.Contains(x.Id));
                if (seekFilter is not null)
                {
                    itemName += seekFilter.Id == stat_chaos ? "-poison"
                        : seekFilter.Id == stat_physical ? "-bleeding"
                        : seekFilter.Id == stat_speed ? "-maim"
                        : string.Empty;
                }
                return itemName;
            }
            if (itemName is "volkuurs-guidance" && xItem.ItemFilters.Count > 0)
            {
                string stat_cold = "explicit.stat_1917124426";
                string stat_lightning = "explicit.stat_1604984482";
                string stat_fire = "explicit.stat_1985969957";
                List<string> stats = new() { stat_cold, stat_lightning, stat_fire };

                var seekFilter = xItem.ItemFilters.FirstOrDefault(x => stats.Contains(x.Id));
                if (seekFilter is not null)
                {
                    itemName += seekFilter.Id == stat_cold ? "-cold"
                        : seekFilter.Id == stat_lightning ? "-lightning"
                        : seekFilter.Id == stat_fire ? "-fire"
                        : string.Empty;
                }
                return itemName;
            }
        }
        if (item.Flag.Area.Chronicle && xItem.ItemFilters.Count > 0) // chronicle-of-atzoatl
        {
            List<string> stats = new() { Strings.StatPoe1.Temple.Room17, Strings.StatPoe1.Temple.Room11 }; // dory, locus

            var seekStat = stats.FirstOrDefault(stat => xItem.ItemFilters.Any(x => x.Id.Contains(stat)));
            // poe ninja is not accurate for now : area level 84 is not handled, cradle+apex combo either
            if (seekStat is not null)
            {
                itemName = seekStat is Strings.StatPoe1.Temple.Room17 ? "locus-of-corruption-tier-3-temple"
                    : seekStat is Strings.StatPoe1.Temple.Room11 ? "doryanis-institute-tier-3-temple"
                    : seekStat is Strings.StatPoe1.Temple.Room18 ? "cradle-of-creation-tier-3-temple" // need apex open room to be relevent
                    : seekStat is Strings.StatPoe1.Temple.Room01 ? "apex-of-atzoatl-temple"
                    : string.Empty;
            }
            return itemName;
        }
        if (item.Flag.Jewel.Cluster)
        {
            int passives = 0;
            ItemFilter itemFilter = null;
            foreach (var filter in xItem.ItemFilters)
            {
                if (filter.Id.Contain(Strings.StatPoe1.Generic.PassiveSkill))
                {
                    passives = Convert.ToInt32(filter.Max);
                    continue;
                }
                if (filter.Id.StartWith(Strings.StatPoe1.Option.SmallClusterPassive))
                {
                    itemFilter = filter;
                }
            }
            if (itemFilter is not null)
            {
                var text = _dm.Config.Options.Language is 0 ? itemFilter.Text :
                    _dm.FilterEn.GetFilterDataEntry(itemFilter.Id)?.Text;
                if (!string.IsNullOrEmpty(text))
                {
                    itemName = new StringBuilder(text).Replace("Added Small Passive Skills grant: ", string.Empty)
                        .Replace("%", string.Empty).Replace(" ", "-").Replace('\n', '-')
                        .Append('-').Append(passives).Append("-passives")
                        .ToString().ToLowerInvariant();
                }
            }
        }
        return itemName;
    }

    private string GetFormatedEnglishName(XiletradeItem xItem, ItemData item)
    {
        var name = string.Empty;
        if (!string.IsNullOrEmpty(xItem.UniqueName))
        {
            name = _dm.Config.Options.Language is 0 ? xItem.UniqueName
                : _dm.Words.FindWordByName(xItem.UniqueName)?.NameEn;
        }
        if (string.IsNullOrEmpty(name))
        {
            name = item.NameEn.Length > 0 ? item.NameEn : item.TypeEn;
        }
        return new StringBuilder(name).Replace(" ", "-").Replace("'", string.Empty).Replace(",", string.Empty)
            .Replace("\"", string.Empty).Replace("ö", "o").ToString().ToLowerInvariant();
    }

    // english texts of the trade website of the implicit modifiers, selected or not
    private string[] GetImplicitTexts(XiletradeItem xItem)
    {
        var texts = new List<string>(4);
        foreach (var filter in xItem.ItemFilters)
        {
            if (!filter.Id.StartWith(Strings.Type.Implicit))
            {
                continue;
            }
            var text = _dm.FilterEn.GetFilterDataEntry(filter.Id)?.Text;
            if (!string.IsNullOrEmpty(text))
            {
                texts.Add(text);
            }
        }
        return [.. texts];
    }

    // same implicit modifiers : each text of the variant ("text / text") is one of the item
    private bool IsSameVariant(ReadOnlySpan<char> variant)
    {
        if (variant.IsEmpty || _implicits.Length is 0)
        {
            return false;
        }
        int count = 0;
        foreach (var range in variant.Split(" / "))
        {
            var part = variant[range];
            bool found = false;
            foreach (var text in _implicits)
            {
                if (part.SequenceEqual(text))
                {
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                return false;
            }
            count++;
        }
        return count == _implicits.Length;
    }

    private static string GetNinjaType(ItemData item, bool isForbidden)
    {
        return isForbidden ? Strings.NinjaTypeOne.ForbiddenJewel
            : item.Flag.Viscera ? Strings.NinjaTypeOne.Viscera
            : item.Flag.Map.BlightRavaged ? Strings.NinjaTypeOne.BlightRavagedMap
            : item.Flag.Map.Blight ? Strings.NinjaTypeOne.BlightedMap
            : item.Flag.Map.IsMap && !item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.Map
            : item.Flag.Map.IsMap && item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.UniqueMap
            : item.Flag.Jewel.Cluster && !item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.ClusterJewel
            : item.Flag.Tag.CapturedBeast ? Strings.NinjaTypeOne.Beast
            : item.Flag.Area.Chronicle ? Strings.NinjaTypeOne.IncursionTemple
            : item.Flag.Jewel.IsJewel && item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.UniqueJewel
            : item.Flag.Slot.Flask && item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.UniqueFlask
            : item.Flag.Weapon.IsWeapon && item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.UniqueWeapon
            : item.Flag.Armour.IsArmour && item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.UniqueArmour
            : item.Flag.Jewellery.IsJewellery && item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.UniqueAccessory
            : item.Flag.SanctumRelic && item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.UniqueRelic
            : item.Flag.Slot.Tincture && item.Flag.Rarity.Unique ? Strings.NinjaTypeOne.UniqueTincture
            : item.Flag.Wombgift ? Strings.NinjaTypeOne.Wombgift
            : item.Flag.Gem.IsGem ? Strings.NinjaTypeOne.SkillGem
            : item.Flag.Invitation ? Strings.NinjaTypeOne.Invitation
            : item.Flag.Vial ? Strings.NinjaTypeOne.Vial
            : Strings.NinjaTypeOne.BaseType;
    }

    internal override async Task<NinjaValue> GetNinjaValueAsync()
    {
        var jsonItem = await _ninja.GetNinjaItem<NinjaItemContract>(this);
        if (jsonItem is null)
        {
            return null;
        }
        var firstLine = jsonItem.Lines?.FirstOrDefault();

        var line = jsonItem.Lines.FirstOrDefault(x => Map ? x.Name.SequenceEqual(Name)
            : Viscera ? x.Name.SequenceEqual(Name) && IsSameVariant(x.Variant)
            : x.Id == SubType);
        return line is null ? null : new()
        {
            Id = line.Id,
            Name = line.Name,
            ChaosPrice = line.ChaosPrice,
            ExaltPrice = line.ExaltPrice,
            DivinePrice = line.DivinePrice
        };
    }
}
