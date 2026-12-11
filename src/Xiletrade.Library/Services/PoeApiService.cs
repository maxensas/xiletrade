using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.LiveSearch;
using Xiletrade.Library.Models.Application.Notification;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Models.Poe.Contract.Extension;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;
using Xiletrade.Library.ViewModels.Main.Result;

namespace Xiletrade.Library.Services;

/// <summary>Service used to handle behaviours when querying PoE trade APIs.</summary>
/// <remarks>
/// Responsible for updating ResultViewModel based on API's results.
/// While live searches are running, a price check which would exceed a fetch limit is refused (<see cref="FetchLimitException"/>,
/// displayed in the result bar) : the live searches stop at <see cref="LiveSearchService.MaxFetchUsage"/> of each window,
/// the price checks can use the rest but one request.
/// </remarks>
public sealed class PoeApiService
{
    // results of a fetch request
    private const int FetchPageSize = 10;
    // fetch requests kept free by a price check while live searches are running
    private const int FetchMargin = 1;

    private readonly ILogger<PoeApiService> _logger;
    private readonly DataManagerService _dm;
    private readonly INetService _net;
    private readonly IMessageAdapterService _message;
    private readonly INotificationService _notif;

    // told by the live search service (weak messenger)
    private volatile bool _isLiveRunning;

    // Lazzy initialization of the service.
    // No dependency on the view models : the state of the form is given by the callers (used by the live searches too).
    public PoeApiService(ILogger<PoeApiService> logger, DataManagerService dm, 
        IMessageAdapterService message, INetService net, INotificationService notif)
    {
        _notif = notif;
        _logger = logger;
        _dm = dm;
        _net = net;
        _message = message;

        WeakReferenceMessenger.Default.Register<PoeApiService, LiveSearchStateMessage>(this,
            static (api, state) => api._isLiveRunning = state.IsRunning);

#if DEBUG
        logger.LogInformation("Service launched");
#endif
    }

    /// <param name="quickSelected">Quick tab of the form selected (result bar).</param>
    /// <param name="checkLimit">Fetch limits checked while live searches are running (already done by a price check).</param>
    internal async Task<ResultBar> FetchResult(ResultViewModel rVm, int maxFetch, string market, bool hideSameUser,
        bool quickSelected, CancellationToken token, bool checkLimit = true)
    {
        CurrencyFetch currencys = new();
        try
        {
            int beginFetch = rVm.Data.StatDetail.Begin;
            var dataToFetch = rVm.Data.ResultData;
            int resultCount = dataToFetch.Result.Length;
            if (dataToFetch.Result.Length > 0)
            {
                var pages = GetFetchPages(dataToFetch, beginFetch, maxFetch, FetchPageSize);
                if (pages.Count > 0)
                {
                    if (checkLimit)
                    {
                        CheckFetchLimit(pages.Count);
                    }
                    beginFetch = await FetchPagesAsync(rVm, pages, beginFetch, hideSameUser, currencys, token);
                }
            }

            rVm.Data.StatDetail.Begin = beginFetch;
            rVm.Data.StatDetail.ResultCount = resultCount;
            rVm.Data.StatDetail.Unpriced += currencys.Unpriced;
            rVm.Data.StatDetail.Total += currencys.Total;

            if (dataToFetch.Total is 0 || currencys.ListCur.Count is 0)
            {
                return new(state: ResultBarSate.NoResult); // useSecondLine: false
            }
        }
        catch (Exception ex)
        {
            if (ex is TaskCanceledException or OperationCanceledException)
            {
                return new(ex, abort: true);
            }
            bool abort = ex.Message.ToLowerInvariant().Contain("thread");
            if (abort || ex is ThreadAbortException
                or HttpRequestException or TimeoutException or JsonException or FetchLimitException)
            {
                return new(ex, abort);
            }
            _message.Show(ex.GetFormated(), Resources.Resources.Main017_Results + ": " + Resources.Resources.Error008_XFetch, MessageStatus.Error);
            return new(state: ResultBarSate.NoResult); // added
        }
        return new(_dm, currencys.ListCur, quickSelected);
    }

    internal async Task<ResultBar> RunPriceTask(ResultViewModel rVm, PricingInfo pricingInfo,
        ReadOnlyMemory<byte> json, string urlApi, bool quickSelected, CancellationToken token)
    {
        try
        {
            // before the search : the pages of results it will fetch
            CheckFetchLimit(Math.Max(1, (pricingInfo.MaximumFetch + FetchPageSize - 1) / FetchPageSize));

            var sResult = await _net.SendHTTPBytes(json, urlApi + pricingInfo.League, Client.Trade); // use cooldown

            token.ThrowIfCancellationRequested();
            if (sResult.Length > 0)
            {
                if (sResult.AsSpan().IndexOf("total\":false"u8) >= 0)
                {
                    return new(state: ResultBarSate.BadLeague);
                }
                if (sResult.AsSpan().IndexOf("total\":0"u8) >= 0)
                {
                    return new(state: ResultBarSate.NoResult);
                }

                if (pricingInfo.IsExchangeEntity)
                {
                    var bulkData = _dm.Json.Deserialize<BulkData>(sResult);
                    return pricingInfo.IsSimpleBulk ? FillBulkVm(rVm, bulkData, pricingInfo) : FillShopVm(rVm, bulkData);
                }
                rVm.Data.ResultData = _dm.Json.Deserialize<ResultData>(sResult);
                return await FetchResult(rVm, pricingInfo.MaximumFetch, pricingInfo.Market, pricingInfo.HideSameUser, quickSelected, token,
                    checkLimit: false);
            }
            return new(state: ResultBarSate.NoData);
        }
        catch (Exception ex)
        {
            if (ex is TaskCanceledException or OperationCanceledException)
            {
                return new(ex, abort: true);
            }
            if (ex is HttpRequestException or TimeoutException or JsonException or FetchLimitException)
            {
                return new(ex, false);
            }

            _message.Show(ex.GetFormated(), Resources.Resources.Error006_XUpdatePrice, MessageStatus.Error);
        }
        return new(emptyLine: true);
    }

    // live searches running : a price check is refused rather than sending a request which would exceed a fetch limit
    // (its penalty would stop the live searches too), the time to wait is displayed in the result bar
    private void CheckFetchLimit(int fetchCount)
    {
        if (!_isLiveRunning)
        {
            return;
        }
        var wait = _net.GetFetchWait(fetchCount + FetchMargin, 1);
        if (wait > TimeSpan.Zero)
        {
            throw new FetchLimitException(wait);
        }
    }

    /// <summary>
    /// Travel to the hideout of the seller of a listing (instant buyout), with the hideout token of its fetch.
    /// </summary>
    /// <remarks>
    /// Used by the results of a price check and by the live searches : the errors are displayed in a toast (in game,
    /// no message box to close), with the message of the trade api when it gives one (listing no longer available...).
    /// </remarks>
    /// <param name="referer">Page of the search of the listing (Strings.Api.GetSearchPage) : the token is checked with it.</param>
    /// <returns>False when the travel failed.</returns>
    internal async Task<bool> TravelToHideoutAsync(string hideoutToken, string referer)
    {
        if (string.IsNullOrEmpty(hideoutToken))
        {
            return TravelFailed(Resources.Resources.Error036_TravelNoToken);
        }

        try
        {
            await _net.SendHTTPBytes(CreateTokenJson(hideoutToken), Strings.Api.Whisper, Client.Trade, isXml: true, referer); // {"success":true}
            return true;
        }
        catch (HttpRequestException exception)
        {
            if (exception.StatusCode is System.Net.HttpStatusCode.ServiceUnavailable)
            {
                return true; // can be normal
            }
            // message of the trade api (json error read by the net service) : told as it is
            if (exception.InnerException is HttpRequestException)
            {
                return TravelFailed(exception.Message);
            }
            return TravelFailed(exception.StatusCode switch
            {
                System.Net.HttpStatusCode.BadRequest => Resources.Resources.Error037_TravelAccount,
                System.Net.HttpStatusCode.Forbidden => Resources.Resources.Error021_XErrorCode + exception.StatusCode,
                _ => Resources.Resources.Error038_TravelSession
            });
        }
        catch (Exception ex)
        {
            return TravelFailed(ex.Message);
        }
    }

    private bool TravelFailed(string message)
    {
        _notif.Show(new ToastNotification(Resources.Resources.Error002_CannotTravel, message, NotificationStatus.Error, TimeSpan.FromSeconds(8)));
        return false;
    }

    // {"token":"<hideout token>"} written in UTF-8, without intermediate string
    private static byte[] CreateTokenJson(string hideoutToken)
    {
        ReadOnlySpan<byte> prefix = "{\"token\":\""u8;
        ReadOnlySpan<byte> suffix = "\"}"u8;
        var json = new byte[prefix.Length + Encoding.UTF8.GetByteCount(hideoutToken) + suffix.Length];
        prefix.CopyTo(json);
        var written = Encoding.UTF8.GetBytes(hideoutToken, json.AsSpan(prefix.Length));
        suffix.CopyTo(json.AsSpan(prefix.Length + written));
        return json;
    }

    // private

    private readonly record struct FetchPage(string Url, int Count);

    // The response of a fetch tells the requests still allowed : it is only trusted while it is recent.
    private const int RateLimitMaxAgeMs = 5_000;

    private static List<FetchPage> GetFetchPages(ResultData dataToFetch, int begin, int maxFetch, int pageSize)
    {
        var pages = new List<FetchPage>();
        int nbFetch = 0;
        while (nbFetch < maxFetch && begin < dataToFetch.Result.Length)
        {
            var data = new string[pageSize];
            int count = 0;
            while (count < pageSize && begin < dataToFetch.Result.Length)
            {
                data[count++] = dataToFetch.Result[begin++];
            }
            nbFetch += count;
            pages.Add(new(Strings.Api.Fetch + string.Join(",", data) + "?query=" + dataToFetch.Id, count));
        }
        return pages;
    }

    /// <summary>
    /// Fetches the pages of results and fills the view model, in the order of the pages.
    /// </summary>
    /// <remarks>
    /// The rate limit state comes from the response of the search request (read just before the fetch).
    /// The pages are requested together, as many as the limit allows.
    /// The pages that are not requested stay available through the 'fetch more' command.
    /// </remarks>
    /// <returns>The index of the first result which is not fetched.</returns>
    private async Task<int> FetchPagesAsync(ResultViewModel rVm, List<FetchPage> pages, int begin,
        bool hideSameUser, CurrencyFetch currencys, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        // the fetch policy is the most accurate when it is known, otherwise the state given by the search request is used
        var limit = _net.GetRateLimit(Strings.Net.TradeFetchRequestLimit);
        if (limit is null || !limit.IsFresh(RateLimitMaxAgeMs))
        {
            limit = _net.GetRateLimit(Strings.Net.TradeSearchRequestLimit);
        }
        if (limit is null || !limit.IsFresh(RateLimitMaxAgeMs))
        {
            // unknown limit : one page at a time
            foreach (var page in pages)
            {
                token.ThrowIfCancellationRequested();
                await FetchPageAsync(page.Url);
                begin += page.Count;
            }
            return begin;
        }

        int count = Math.Clamp(limit.Spare, 1, pages.Count);
        var requests = new Task<byte[]>[count];
        for (int i = 0; i < count; i++)
        {
            requests[i] = _net.SendHTTPBytes(pages[i].Url, Client.Trade); // use cooldown
        }
        try
        {
            for (int i = 0; i < count; i++)
            {
                token.ThrowIfCancellationRequested();
                Fill(await requests[i]);
                begin += pages[i].Count;
            }
        }
        finally
        {
            ObserveFaults(requests);
        }
        return begin;

        async Task FetchPageAsync(string url)
        {
            var sResult = await _net.SendHTTPBytes(url, Client.Trade); // use cooldown
#if DEBUG
            _logger.LogInformation("Recovered result from Fetch API..");
#endif
            Fill(sResult);
        }

        void Fill(ReadOnlySpan<byte> sResult)
        {
            if (sResult.Length > 0)
            {
                currencys.Add(FillDetailVm(rVm, hideSameUser, sResult, token));
#if DEBUG
                _logger.LogInformation("Data fetched into vm...");
#endif
            }
        }
    }

    // A request which is not awaited anymore (cancellation, error on a previous page) must not leave an unobserved exception.
    private static void ObserveFaults(Task[] requests)
    {
        foreach (var request in requests)
        {
            if (request.IsFaulted)
            {
                _ = request.Exception;
            }
            else if (!request.IsCompleted)
            {
                _ = request.ContinueWith(static task => _ = task.Exception, TaskContinuationOptions.OnlyOnFaulted);
            }
        }
    }

    // TODO: move responsibility to a viewmodel dedicated to Quick and Detail
    private CurrencyFetch FillDetailVm(ResultViewModel rVm, bool hideSameUser, ReadOnlySpan<byte> sResult, CancellationToken token)
    {
        var cur = new CurrencyFetch();
        var isPoe2 = _dm.Config.Options.GameVersion is 1;
#if DEBUG
        var debug = Encoding.UTF8.GetString(sResult);
#endif
        var fetchData = _dm.Json.Deserialize<FetchData>(sResult, replace: true);
        for (int i = 0; i < fetchData.Result.Length; i++)
        {
            token.ThrowIfCancellationRequested();

            var info = fetchData.Result[i];
            if (info is null)
                break;

            if (info.Listing.Price is null)
            {
                cur.Unpriced++;
            }

            var cond = info.Listing.Price is not null && info.Listing.Price.Amount > 0;
            if (!cond)
            {
                continue;
            }

            string account = info.Listing.Account.Name;
            bool addedData = false;
            var age = GetAgeIndex(info.Listing.Indexed);
            string key = info.Listing.Price.Currency;
            string keyName = key;
            double amount = 0; // int val formating
            amount = info.Listing.Price.Amount;
            int tempFetch = rVm.Data.StatDetail.ResultLoaded;
            string curShort = keyName.ReplaceCurrencyChars();
            // need non-async
            bool addItem = true;
            if (hideSameUser && rVm.DetailList.Count >= 1)
            {
                var lbi = rVm.DetailList[^1]; // liPriceDetail.Items.Count - 1]
                if (lbi.Content.Contain(account))
                {
                    addItem = false;
                }
            }

            if (addItem)
            {
                var curInfo = _dm.GetCurrencyInfo(curShort, isPoe2);
                var saleInfo = new SaleInfo(amount, GetQuality(info), age.Count, age.Unit, account, info.Listing.HideoutToken);
                var saleItem = new SaleItem(_dm, info.Item);

                rVm.DetailList.Add(new(saleItem, saleInfo, curInfo, info.Listing.Account.Status));
                rVm.Data.StatDetail.ResultLoaded++;
            }
            else
            {
                int iLastInd = rVm.DetailList.Count - 1;
                if (iLastInd >= 0)
                {
                    var lbi = rVm.DetailList[^1]; // liPriceDetail.Items.Count - 1]
                    int itemCount = 0;
                    int idCount = lbi.Content.IndexOf(Resources.Resources.Main015_ListCount, StringComparison.Ordinal);
                    if (idCount > 0)
                    {
                        var idx = idCount + Resources.Resources.Main015_ListCount.Length;
                        var trimmed = lbi.Content.AsSpan(idx).Trim();
                        itemCount = int.Parse(trimmed[..trimmed.IndexOf(' ')], System.Globalization.CultureInfo.InvariantCulture);
                    }

                    itemCount = itemCount is 0 ? 2 : itemCount + 1;
                    rVm.DetailList.RemoveAt(iLastInd); // Remove last record from same user account found
                    var count = Resources.Resources.Main015_ListCount + ": " + itemCount;
                    var saleInfo = new SaleInfo(amount, count, age.Count, age.Unit, account, info.Listing.HideoutToken);
                    var curInfo = _dm.GetCurrencyInfo(curShort, isPoe2);
                    var saleItem = new SaleItem(_dm, info.Item);

                    rVm.DetailList.Add(new(saleItem, saleInfo, curInfo, info.Listing.Account.Status));
                }
            }
            key = amount + " " + key; // not using round
            if (tempFetch < rVm.Data.StatDetail.ResultLoaded) addedData = true;

            if (!hideSameUser || addedData && !token.IsCancellationRequested)
            {
                if (cur.ListCur.TryGetValue(key, out int value))
                    cur.ListCur[key] = ++value;
                else
                    cur.ListCur.Add(key, 1);
            }
            cur.Total++;
        }
        return cur;
    }

    // TODO: move responsibility to a viewmodel dedicated to Bulk
    private ResultBar FillBulkVm(ResultViewModel rVm, BulkData data, PricingInfo pricingInfo)
    {
        try
        {
            Dictionary<string, int> currencys = new();

            int total = 0;
            int resultCount = data.Result.Count;
            if (data.Result.Count > 0)
            {
                foreach (var valData in data.Result.Values)
                {
                    if (valData.Listing.Offers.Length is 0)
                    {
                        continue;
                    }

                    string account = valData.Listing.Account.Name;

                    string buyerCurrency = valData.Listing.Offers[0].Exchange.Currency;
                    string buyerCurrencyWhisper = valData.Listing.Offers[0].Exchange.Whisper;
                    double buyerAmount = valData.Listing.Offers[0].Exchange.Amount;
                    string sellerCurrency = valData.Listing.Offers[0].Item.Currency;
                    string sellerCurrencyWhisper = valData.Listing.Offers[0].Item.Whisper;
                    double sellerAmount = valData.Listing.Offers[0].Item.Amount;
                    int sellerStock = valData.Listing.Offers[0].Item.Stock;
                    string whisper = valData.Listing.Whisper;
                    StringBuilder sbWhisper = new(whisper);

                    string varPos1 = "{0}", varPos2 = "{1}"; // to update for handling multiple offers
                    if (sellerCurrencyWhisper.Contain(varPos1))
                    {
                        sbWhisper.Replace(varPos1, sellerCurrencyWhisper);
                    }

                    if (buyerCurrencyWhisper.Contain(varPos1))
                    {
                        sbWhisper.Replace(varPos2, buyerCurrencyWhisper.Replace(varPos1, varPos2));
                    }

                    string charName = valData.Listing.Account.LastCharacterName;
                    string key = valData.Listing.Offers[0].Exchange.Currency;
                    double amount = 0;
                    amount = valData.Listing.Offers[0].Exchange.Amount;
                    string keyName = key;

                    sbWhisper.Append('/').Append(sellerAmount).Append('/').Append(sellerCurrency).Append('/').Append(buyerAmount).Append('/').Append(buyerCurrency).Append('/').Append(sellerStock).Append('/').Append(charName);
                    string content = string.Format(rVm.BulkFormat, sellerAmount, sellerCurrency.ReplaceCurrencyChars(), buyerAmount, buyerCurrency.ReplaceCurrencyChars(), sellerStock, charName); // account
                    string tag = string.Empty;
                    string tip = null;
                    if (rVm.Data.NinjaEq.ChaosGet > 0 && rVm.Data.NinjaEq.ChaosPay > 0)
                    {
                        double ratio = Math.Round(sellerAmount * rVm.Data.NinjaEq.ChaosGet / (buyerAmount * rVm.Data.NinjaEq.ChaosPay), 2);
                        tip = Resources.Resources.Main195_Ratio + " : " + ratio;
                        tag = Strings.Emoji.GetNinjaTag(ratio);
                    }
                    rVm.BulkList.Add(new(rVm.BulkList.Count, content, tip, tag, valData.Listing.Account.Status));
                    rVm.BulkOffers.Add(new(valData.Listing, valData.Listing.Offers[0]));

                    rVm.Data.StatBulk.ResultLoaded++;

                    string replace = @"$3`$2";

                    string cur0 = RegexUtil.LetterTimelessPattern().Replace(pricingInfo.ExchangeCurrency[0], replace);
                    string cur1 = RegexUtil.LetterTimelessPattern().Replace(pricingInfo.ExchangeCurrency[1], replace);

                    key = amount < 1 ? Math.Round(1 / amount, 1) + " " + cur1 : Math.Round(amount, 1) + " " + cur0;

                    if (currencys.TryGetValue(key, out int value))
                        currencys[key] = ++value;
                    else
                        currencys.Add(key, 1);

                    total++;
                }
            }

            rVm.Data.StatBulk.ResultCount = resultCount;
            if (data.Total is 0)
            {
                return new(state: ResultBarSate.NoResult);
            }
        }
        catch (Exception ex)
        {
            bool abort = ex.Message.ToLowerInvariant().Contain("thread");
            if (abort || ex.InnerException is ThreadAbortException or HttpRequestException or TimeoutException or JsonException)
            {
                return new(ex, abort);
            }
            _message.Show(ex.GetFormated(), Resources.Resources.Main032_cbTotalExchange + ": " + Resources.Resources.Error008_XFetch, MessageStatus.Error);
            return new(state: ResultBarSate.NoResult); // added
        }
        return new();
    }

    // TODO: move responsibility to a viewmodel dedicated to Shop
    private ResultBar FillShopVm(ResultViewModel rVm, BulkData data)
    {
        try
        {
            int total = 0;
            int resultCount = data.Result.Count;
            if (data.Result.Count > 0)
            {
                foreach (var valData in data.Result.Values)
                {
                    if (valData.Listing.Offers.Length is 0)
                    {
                        continue;
                    }

                    //string account = valData.Listing.Account.Name;
                    var itemList = new List<ResultListItemViewModel>();
                    var whisperList = new List<Tuple<FetchDataListing, OfferInfo>>();
                    foreach (var offer in valData.Listing.Offers)
                    {
                        string buyerCurrency = offer.Exchange.Currency;
                        string buyerCurrencyWhisper = offer.Exchange.Whisper;
                        double buyerAmount = offer.Exchange.Amount;
                        string sellerCurrency = offer.Item.Currency;
                        string sellerCurrencyWhisper = offer.Item.Whisper;
                        double sellerAmount = offer.Item.Amount;
                        int sellerStock = offer.Item.Stock;
                        string key = offer.Exchange.Currency;
                        double amount = 0;
                        amount = offer.Exchange.Amount;
                        string keyName = key;
                        string ageIndex = string.Empty;
                        string charName = valData.Listing.Account.LastCharacterName;
                        StringBuilder sbWhisper = new(valData.Listing.Whisper);

                        string varPos1 = "{0}", varPos2 = "{1}"; // to update for handling multiple offers
                        if (sellerCurrencyWhisper.Contain(varPos1))
                        {
                            sbWhisper.Replace(varPos1, sellerCurrencyWhisper);
                        }
                        if (buyerCurrencyWhisper.Contain(varPos1))
                        {
                            sbWhisper.Replace(varPos2, buyerCurrencyWhisper.Replace(varPos1, varPos2));
                        }
                        sbWhisper.Append('/').Append(sellerAmount).Append('/').Append(sellerCurrency).Append('/').Append(buyerAmount).Append('/').Append(buyerCurrency).Append('/').Append(sellerStock).Append('/').Append(charName);

                        string content = string.Format(rVm.ShopFormat, sellerStock, sellerCurrency.ReplaceCurrencyChars(), sellerAmount, buyerAmount, buyerCurrency.ReplaceCurrencyChars());
                        itemList.Add(new(content, valData.Listing.Account.Status));
                        whisperList.Add(new(valData.Listing, offer));

                        total++;
                    }

                    string cont = string.Format(rVm.ShopAccountFormat, valData.Listing.Account.LastCharacterName, valData.Listing.Account.Name);
                    rVm.ShopList.Add(new(rVm.ShopList.Count, cont, valData.Listing.Account.Status));
                    rVm.ShopOffers.Add(new(valData.Listing, null));

                    foreach (var item in itemList)
                    {
                        item.Index = rVm.ShopList.Count;
                        rVm.ShopList.Add(item);
                    }
                    foreach (var whisper in whisperList)
                    {
                        rVm.ShopOffers.Add(whisper);
                    }
                }
            }

            if (data.Total is 0)
            {
                return new(state: ResultBarSate.NoResult);
            }
        }
        catch (Exception ex)
        {
            bool abort = ex.Message.ToLowerInvariant().Contain("thread");
            if (abort || ex.InnerException is ThreadAbortException or HttpRequestException or TimeoutException)
            {
                return new(ex, abort);
            }
            _message.Show(ex.GetFormated(), Resources.Resources.Main206_tabItemShop + ": " + Resources.Resources.Error008_XFetch, MessageStatus.Error);
            return new(state: ResultBarSate.NoResult); // added
        }
        return new();
    }

    // count and unit of the listing age : no concatenation then split
    private static (string Count, string Unit) GetAgeIndex(string indexTime)
    {
        DateTime indexTimeDate = DateTime.Parse(indexTime);
        TimeSpan intervalIndex = DateTime.Now - indexTimeDate;

        if (intervalIndex.Days > 0)
        {
            int daysCount = intervalIndex.Days;
            if (daysCount >= 365)
            {
                double yearCount = Math.Round((double)daysCount / 365, MidpointRounding.ToEven);
                return (yearCount.ToString(), LocalizedWordFormatter.Select((long)yearCount,
                    Resources.Resources.Main139_Year, Resources.Resources.Main140_Years));
            }
            if (daysCount >= 30)
            {
                double monthCount = Math.Round((double)daysCount / 30, MidpointRounding.ToEven);
                return (monthCount.ToString(), LocalizedWordFormatter.Select((long)monthCount,
                    Resources.Resources.Main137_Month, Resources.Resources.Main138_Months));
            }
            if (daysCount >= 1 && daysCount < 30)
            {
                return (daysCount.ToString(), LocalizedWordFormatter.Select(daysCount,
                    Resources.Resources.Main135_Day, Resources.Resources.Main136_Days));
            }
        }
        if (intervalIndex.Hours > 0)
        {
            int hoursCount = intervalIndex.Hours;
            return (hoursCount.ToString(), LocalizedWordFormatter.Select(hoursCount,
                Resources.Resources.Main133_Hour, Resources.Resources.Main134_Hours));
        }
        if (intervalIndex.Minutes > 0)
        {
            int minutesCount = intervalIndex.Minutes;
            return (minutesCount.ToString(), LocalizedWordFormatter.Select(minutesCount,
                Resources.Resources.Main131_Minute, Resources.Resources.Main132_Minutes));
        }
        if (intervalIndex.Seconds > 0)
        {
            int secondsCount = intervalIndex.Seconds;
            return (secondsCount.ToString(), LocalizedWordFormatter.Select(secondsCount,
                Resources.Resources.Main129_Second, Resources.Resources.Main130_Seconds));
        }
        return ("0", "error");
    }


    internal static string GetQuality(FetchDataInfo info)
    {
        var qual = info.Item.Properties?.FirstOrDefault(x => x.Name.Contain(Strings.ItemApi.Quality));
        if (qual?.Values[0] is not null)
        {
            // exactly one value expected : counted without MatchCollection
            string text = qual.Values[0].Item1;
            int count = 0;
            Range value = default;
            foreach (var match in RegexUtil.DecimalNoPlusDiezePattern().EnumerateMatches(text))
            {
                if (++count > 1)
                {
                    return string.Empty;
                }
                value = new(match.Index, match.Index + match.Length);
            }
            if (count is 1)
            {
                return text[value];
            }
        }
        return string.Empty;
    }
}
