using System;
using System.Globalization;
using System.Text;
using Xiletrade.Library.Models.Poe.Domain.Parser;
using Xiletrade.Library.Models.Poe.Domain.Parser.Flag;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.Models.Poe.Domain;

internal sealed record ItemDamage
{
    private readonly Lang _lang;

    internal double Total { get; }
    internal string TotalMin { get; } = string.Empty;
    internal string TotalString { get; } = string.Empty;
    internal string PysicalMin { get; } = string.Empty;
    internal string ElementalMin { get; } = string.Empty;
    internal string Tip { get; } = string.Empty;

    internal ItemDamage(ItemFlag flag, ItemRule rule,TotalStats stats, ItemOption options, Lang lang)
    {
        if (!rule.Parseable || !flag.Weapon.IsWeapon || flag.Tag.Unidentified)
        {
            return;
        }
        
        _lang = lang;        
        
        double qualityDPS = options.Quality.ToDoubleDefault();
        double physicalDPS = DamageToDPS(options.PhysicalDamage);
        double elementalDPS = DamageToDPS(options.ElementalDamage) + DamageToDPS(options.ColdDamage)
            + DamageToDPS(options.FireDamage) + DamageToDPS(options.LightningDamage);
        double chaosDPS = DamageToDPS(options.ChaosDamage);
        string aps = options.AttacksPerSecond;
        double attacksPerSecond = aps.ToDoubleDefault();

        physicalDPS = physicalDPS / 2 * attacksPerSecond;
        if (qualityDPS < 20 && !flag.Tag.Corrupted)
        {
            double physInc = stats.TotalPhysicalIncrease;
            double physMulti = (physInc + qualityDPS + 100) / 100;
            double basePhys = physicalDPS / physMulti;
            physicalDPS = basePhys * ((physInc + 120) / 100);
        }
        elementalDPS = elementalDPS / 2 * attacksPerSecond;
        chaosDPS = chaosDPS / 2 * attacksPerSecond;

        // remove values after decimal to avoid difference with POE's rounded values while calculating dps weapons
        physicalDPS = Math.Truncate(physicalDPS);
        elementalDPS = Math.Truncate(elementalDPS);
        chaosDPS = Math.Truncate(chaosDPS);
        Total = physicalDPS + elementalDPS + chaosDPS;
        TotalString = Math.Round(Total, 0).ToString() + " DPS";

        StringBuilder sbToolTip = new();

        // Allready rounded : example 0.46 => 0.5
        TotalMin = Total.ToStr();

        if (Math.Round(physicalDPS, 2) > 0)
        {
            string qual = qualityDPS > 20 || flag.Tag.Corrupted ? qualityDPS.ToString() : "20";
            sbToolTip.Append("PHYS. Q").Append(qual).Append(" : ").Append(Math.Round(physicalDPS, 0)).Append(" dps");

            PysicalMin = Math.Round(physicalDPS, 0).ToStr();
        }
        if (Math.Round(elementalDPS, 2) > 0)
        {
            if (sbToolTip.ToString().Length > 0) sbToolTip.AppendLine();
            sbToolTip.Append("ELEMENTAL : ").Append(Math.Round(elementalDPS, 0)).Append(" dps");

            ElementalMin = Math.Round(elementalDPS, 0).ToStr();
        }
        if (Math.Round(chaosDPS, 2) > 0)
        {
            if (sbToolTip.ToString().Length > 0) sbToolTip.AppendLine();
            sbToolTip.Append("CHAOS : ").Append(Math.Round(chaosDPS, 0)).Append(" dps");
        }
        Tip = sbToolTip.ToString();
    }

    /// <summary>
    /// Sum of min + max of each damage range : one range ("12-20 (cold)") or several merged ("21-37 (fire), 4-164 (lightning)").
    /// </summary>
    private double DamageToDPS(string damage)
    {
        if (_lang is Lang.Taiwanese)
        {
            damage = damage.Replace('到', '-');
        }

        double dps = 0;
        foreach (var range in RegexUtil.DamageRangePattern().EnumerateMatches(damage))
        {
            var value = damage.AsSpan(range.Index, range.Length);
            int dash = value.IndexOf('-');
            if (double.TryParse(value[..dash], _rangeStyle, CultureInfo.InvariantCulture, out double min)
                && double.TryParse(value[(dash + 1)..], _rangeStyle, CultureInfo.InvariantCulture, out double max))
            {
                dps += min + max;
            }
        }
        return dps;
    }

    // ',' thousands separator ("1,034"), spaces around '-'
    private const NumberStyles _rangeStyle = NumberStyles.AllowThousands | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
}
