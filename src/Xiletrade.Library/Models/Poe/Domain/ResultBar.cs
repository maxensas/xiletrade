using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared;

namespace Xiletrade.Library.Models.Poe.Domain;

internal enum ResultBarSate
{
    Init, Fetched, NoResult, NoData, BadLeague, Exception, Unimplemented
}

internal sealed class ResultBar
{
    private Dictionary<string, int> _currency = new();

    internal ResultBarSate State { get; private set; } = ResultBarSate.Init;
    internal bool IsFetched { get { return State is ResultBarSate.Fetched && Min?.Amount > 0; } }
    internal bool IsMany { get { return State is ResultBarSate.Fetched && Min?.Amount > 0 && Max?.Amount > 0; } }
    internal bool IsEmpty { get { return State is ResultBarSate.NoResult or ResultBarSate.NoData 
                or ResultBarSate.BadLeague or ResultBarSate.Exception or ResultBarSate.Unimplemented; } }

    internal string FirstLine { get; private set; }
    internal string SecondLine { get; private set; }
    /// <summary>Prices with the most sales (quick tab), displayed with their currency image : SecondLine empty then.</summary>
    internal List<ResultBarPrice> Prices { get; private set; } = [];
    /// <summary>Min and max in different currencies : both images and the labels min / max (else "7 → 9 [image]").</summary>
    internal bool IsMultiCurrency { get; private set; }
    internal PricingCurrency Min { get; private set; }
    internal PricingCurrency Max { get; private set; }

    internal ResultBar(bool emptyLine = false, ResultBarSate state = ResultBarSate.Init)
    {
        if (state is ResultBarSate.Unimplemented)
        {
            SetNoImplementation();
            return;
        }
        if (state is ResultBarSate.NoResult)
        {
            SetNoResult();
            return;
        }
        if (state is ResultBarSate.NoData)
        {
            SetErrorNoData();
            return;
        }
        if (state is ResultBarSate.BadLeague)
        {
            SetErrorBadLeague();
            return;
        }
        SecondLine = string.Empty;
        if (emptyLine)
        {
            FirstLine = string.Empty;
            return;
        }
        FirstLine = Resources.Resources.Main007_PriceWaiting;
    }

    internal ResultBar(Exception ex, bool abort)
    {
        if (ex is TaskCanceledException or OperationCanceledException || abort)
        {
            SetCancelException(); // will not show and directly display next search
            return;
        }
        if (ex is ThreadAbortException)
        {
            SetThreadException();
            return;
        }
        if (ex is FetchLimitException limitException)
        {
            SetFetchLimitException(limitException);
            return;
        }
        if (ex is HttpRequestException httpException)
        {
            SetHttpException(httpException);
            return;
        }
        if (ex is TimeoutException timeoutException)
        {
            SetTimeoutException(timeoutException);
        }
        if (ex is JsonException jsonException)
        {
            SetJsonException(jsonException);
        }
    }

    internal ResultBar(DataManagerService dm, Dictionary<string, int> currency, bool isQuickTab)
    {
        FirstLine = Resources.Resources.Main007_PriceWaiting;
        SecondLine = string.Empty;
        Fetch(dm, currency, isQuickTab);
    }

    internal void Update(DataManagerService dm, ResultBar newResults)
    {
        if (!IsFetched || !newResults.IsFetched)
        {
            return;
        }
        Fetch(dm, newResults._currency);
    }

    private void Fetch(DataManagerService dm, Dictionary<string, int> currency, bool isQuickTab = false)
    {
        if (currency.Count is 0) // Only first time : && Global.StatsFetchDetail[4] < total
        {
            return;
        }

        var myList = GetCurrencyList(currency);
        string first = myList[0].Key;
        string last = myList[^1].Key; // myList.Count - 1

        myList.Sort(
            delegate (KeyValuePair<string, int> firstPair,
            KeyValuePair<string, int> nextPair)
            {
                return -1 * firstPair.Value.CompareTo(nextPair.Value);
            }
        );

        KeyValuePair<string, int> firstKey = myList[^1]; // myList.Count - 1
        if (myList.Count > 1 && (firstKey.Value is 1 || firstKey.Value is 2 && first == firstKey.Key))
        {
            int idx = myList.Count - 2;

            if (firstKey.Value is 1 || myList[idx].Value is 1)
                idx = (int)Math.Truncate((double)myList.Count / 2);

            firstKey = myList[idx];
        }
        bool isMany = first != last;
        string concatPrice = isMany ? first + " (" + Resources.Resources.Main022_ResultsMin + ")"
            + Strings.LF + last + " (" + Resources.Resources.Main023_ResultsMax + ")"
            : first + Strings.LF + Resources.Resources.Main141_ResultsSingle; // single price 
        var curMin = first.Split(' ');
        if (curMin.Length is 2 && double.TryParse(curMin[0], out double min))
        {
            Min = new(dm, curMin[1], min);
        }
        if (isMany)
        {
            var curMax = last.Split(' ');
            if (curMax.Length is 2 && double.TryParse(curMax[0], out double max))
            {
                Max = new(dm, curMax[1], max);
            }
        }
        FirstLine = RegexUtil.LetterTimelessPattern().Replace(concatPrice, @"$3`$2");
        SecondLine = string.Empty;

        // order of the list : most sales first (left to right)
        int records = 0;
        Prices = [];
        for (int i = 0; i < myList.Count; i++)
        {
            if (myList[i].Value >= 2 && Prices.Count < 3)
            {
                Prices.Add(new(dm, myList[i].Key, myList[i].Value));
            }
            records += myList[i].Value;
        }
        IsMultiCurrency = Max is not null && Max.Label != (Min?.Label ?? string.Empty);
        if (Prices.Count is 0 && records < 10) SecondLine = isQuickTab ? Resources.Resources.Main012_PriceFew
                : Resources.Resources.Main012_PriceFew.Split('\n')[0];

        State = ResultBarSate.Fetched;
    }

    private List<KeyValuePair<string, int>> GetCurrencyList(Dictionary<string, int> currency)
    {
        if (_currency.Count is 0)
        {
            _currency = currency;
            return [.. _currency];
        }

        foreach (var oldEntry in _currency)
        {
            foreach (var newEntry in currency)
            {
                if (oldEntry.Key == newEntry.Key)
                {
                    _currency[oldEntry.Key] = oldEntry.Value + newEntry.Value;
                    currency.Remove(oldEntry.Key);
                }
            }
        }
        if (currency.Count > 0)
        {
            foreach (var entry in currency)
            {
                _currency.TryAdd(entry.Key, entry.Value);
            }
        }
        return [.. _currency];
    }

    private void SetNoResult()
    {
        FirstLine = Resources.Resources.Main008_PriceNoResult;
        SecondLine = string.Empty; // message alone, centered
        State = ResultBarSate.NoResult;
    }

    private void SetNoImplementation()
    {
        FirstLine = Resources.Resources.Main256_unmanagedMissing;
        SecondLine = Resources.Resources.Main257_unmanagedMissingFull;
        State = ResultBarSate.Unimplemented;
    }

    private void SetErrorBadLeague()
    {
        FirstLine = Resources.Resources.Main028_Error1;
        SecondLine = "ERROR " + Resources.Resources.Main029_Error1bis;
        State = ResultBarSate.BadLeague;
    }

    private void SetErrorNoData()
    {
        FirstLine = Resources.Resources.Main030_Error2;
        SecondLine = "ERROR " + Resources.Resources.Main031_Error2bis; //"ERROR contacting trade website.";
        State = ResultBarSate.NoData;
    }

    private void SetThreadException()
    {
        FirstLine = "Abort called";
        SecondLine = "Thread ERROR";
        State = ResultBarSate.Exception;
    }

    // fixed text (no timer) : a new price check gives the new time
    private void SetFetchLimitException(FetchLimitException exception)
    {
        FirstLine = exception.Message;
        SecondLine = string.Format(Resources.Resources.Main317_PriceCheckIn, Math.Ceiling(exception.Wait.TotalSeconds));
        State = ResultBarSate.Exception;
    }

    private void SetCancelException()
    {
        FirstLine = Resources.Resources.Main325_PriceCancelled;
        SecondLine = string.Empty;
        State = ResultBarSate.Exception;
    }

    private void SetHttpException(HttpRequestException exception)
    {
        string[] mess = exception.Message.Split(':');
        FirstLine = "Exception encountered";
        SecondLine = mess.Length > 1 ? "ERROR : Code " + mess[1].Trim() 
            : exception.Message.ReplaceFirst(". ", Strings.LF).ReplaceFirst("; ", Strings.LF);
        State = ResultBarSate.Exception;
    }

    private void SetTimeoutException(TimeoutException exception)
    {
        var maxLength = 24;
        FirstLine = "Request expired";
        SecondLine = exception.Message.Length > maxLength ? exception.Message.AsSpan(0, maxLength).ToString().Trim()
            + Strings.LF + exception.Message.AsSpan(maxLength, exception.Message.Length - maxLength).ToString().Trim() : exception.Message;
        State = ResultBarSate.Exception;
    }

    private void SetJsonException(JsonException exception)
    {
        var maxLength = 24;
        FirstLine = "Json error";
        SecondLine = exception.Message.Length > maxLength ? exception.Message.AsSpan(0, maxLength).ToString().Trim()
            + Strings.LF + exception.Message.AsSpan(maxLength, exception.Message.Length - maxLength).ToString().Trim() : exception.Message;
        State = ResultBarSate.Exception;
    }
}
