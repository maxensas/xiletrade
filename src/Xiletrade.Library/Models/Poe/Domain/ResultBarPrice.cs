using System;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared;

namespace Xiletrade.Library.Models.Poe.Domain;

/// <summary>
/// Price of the line under the price of the result bar (quick tab) : amount, image of the currency and number of sales ("8 ×8").
/// </summary>
public sealed class ResultBarPrice
{
    public string Amount { get; }
    public string Currency { get; }
    public Uri Image { get; }
    public string Sales { get; }
    /// <summary>Full text : "8 exalted : 8 sales".</summary>
    public string ToolTip { get; }

    /// <param name="price">Amount and currency separated by a space ("1 chaos").</param>
    internal ResultBarPrice(DataManagerService dm, string price, int sales)
    {
        var separator = price.IndexOf(' ');
        var label = separator > 0 ? price[(separator + 1)..] : string.Empty;
        Amount = separator > 0 ? price[..separator] : price;
        Currency = RegexUtil.LetterTimelessPattern().Replace(label, @"$3`$2");
        Image = label.Length > 0 ? Common.GetCurrencyImageUri(dm, label) : null;
        Sales = "×" + sales;
        ToolTip = Amount + " " + Currency + " : " + sales + " " + Resources.Resources.Main024_ResultsSales;
    }
}
