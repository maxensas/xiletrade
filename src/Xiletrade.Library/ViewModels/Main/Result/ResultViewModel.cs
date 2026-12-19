using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Services;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Collection;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.ViewModels.Main.Result;

[ViewModelCreation(ViewModelCreation.Container)]
public sealed partial class ResultViewModel(IMessageAdapterService message, INetService net, 
    PoeApiService poeApi, DataManagerService dm, MainViewModel vm ) : ViewModelBase
{
    private readonly IMessageAdapterService _message = message;
    private readonly INetService _net = net;
    private readonly PoeApiService _poeApi = poeApi;
    private readonly DataManagerService _dm = dm;
    private readonly MainViewModel _vm = vm;

    private const string InfoSeparator = "  ·  ";
    private int language = -1;
    private int _updateId; // last price update launched : the result of a previous one is ignored
    private ResultBarViewModel _fetchingBar; // bar of the price update in progress (quick, bulk or shop) : cancel button
    private string _bulkFormat;
    private string _shopFormat;
    private string _shopAccountFormat;
    internal string BulkFormat { get { InitFormat(); return _bulkFormat; } }
    internal string ShopFormat { get { InitFormat(); return _shopFormat; } }
    internal string ShopAccountFormat { get { InitFormat(); return _shopAccountFormat; } }

    [ObservableProperty]
    private AsyncObservableCollection<ResultListItemViewModel> detailList = new();

    [ObservableProperty]
    private AsyncObservableCollection<ResultListItemViewModel> bulkList = new();

    [ObservableProperty]
    private AsyncObservableCollection<Tuple<FetchDataListing, OfferInfo>> bulkOffers = new();

    [ObservableProperty]
    private AsyncObservableCollection<Tuple<FetchDataListing, OfferInfo>> shopOffers = new();

    [ObservableProperty]
    private AsyncObservableCollection<ResultListItemViewModel> shopList = new();

    [ObservableProperty]
    private ResultBarViewModel quick = new(price: string.Empty, total: string.Empty);

    [ObservableProperty]
    private ResultBarViewModel detail = new(price: string.Empty, total: string.Empty);

    [ObservableProperty]
    private ResultBarViewModel bulk = ResultBarViewModel.CreateSelectCurrencies();

    [ObservableProperty]
    private ResultBarViewModel shop = ResultBarViewModel.CreateSelectCurrencies();
    /*
    [ObservableProperty]
    private ResultBarViewModel custom = new(price: string.Empty, total: string.Empty);
    */
    [ObservableProperty]
    private ResultRateViewModel rate = new();

    [ObservableProperty]
    private ResultListIndexViewModel selectedIndex = new();

    [ObservableProperty]
    private bool fetchDetailIsEnabled;

    // model
    internal PricingData Data { get; private set; } = new();

    [RelayCommand]
    private async Task TravelToHideout(object commandParameter)
    {
        if (commandParameter is ResultListItemViewModel { Info: SaleInfo saleInfo } line)
        {
            // page of the search of the results : the hideout token is checked with it
            var searchId = Data.ResultData?.Id;
            var referer = string.IsNullOrEmpty(searchId) ? null : Strings.Api.GetSearchPage(_vm.Form.League[_vm.Form.LeagueIndex], searchId);
            if (await _poeApi.TravelToHideoutAsync(saleInfo.HideoutToken, referer))
            {
                line.IsVisited = true; // darker line : the travel was sent
            }
        }
    }

    // cancel button of the result bar : same cancellation as a new price check (requests to the trade website aborted)
    [RelayCommand]
    private async Task CancelPrice()
    {
        if (_vm.TaskManager.PriceTask is not { IsCompleted: false })
        {
            return; // price check already done
        }
        var bar = _fetchingBar ?? Quick;
        bar.IsFetching = false;
        bar.IsCancelled = true;
        await _vm.TaskManager.CancelPreviousTasksAsync();
    }

    [RelayCommand]
    private async Task Fetch(object commandParameter) // detail view
    {
        FetchDetailIsEnabled = false;
        Quick.IsFetchingMore = true;
        var market = _vm.Form.Market[_vm.Form.MarketIndex];
        var sameUser = _vm.Form.SameUser;
        var token = _vm.TaskManager.GetPriceToken();

        ResultBar result = null;
        try
        {
            result = await _poeApi.FetchResult(this, maxFetch: 20, market, sameUser, _vm.Form.Tab.QuickSelected, token); // maxFetch is set to 20 by default !
        }
        catch (InvalidOperationException ex)
        {
            result = new(emptyLine: true);
            _message.Show(ex.GetFormated(), Resources.Resources.Error019_XInvalid, MessageStatus.Error);
        }
        catch (Exception ex)
        {
            if (ex.InnerException is HttpRequestException exception)
            {
                result = new(exception, false);
            }
        }
        finally
        {
            Quick.IsFetchingMore = false;
        }
        RefreshResultBar(false, result);
    }

    // internal methods
    internal void InitData()
    {
        Data = new();
        Rate.ShowMin = false;
    }

    internal void ClearLists()
    {
        DetailList.Clear();
        BulkList.Clear();
        BulkOffers.Clear();
        ShopOffers.Clear();
        ShopList.Clear();
    }

    internal async void UpdateAsync(int minimumStock)
    {
        var updateId = ++_updateId;
        ResultBarViewModel bar = null;
        try
        {
            int maxFetch = 0;
            var entity = new List<string>[2];

            FetchDetailIsEnabled = false;

            if (_vm.Form.Tab.QuickSelected || _vm.Form.Tab.DetailSelected)
            {
                bar = Quick;
                Quick.RightString = Detail.RightString = Resources.Resources.Main006_PriceCheck;
                Quick.LeftString = Detail.LeftString = string.Empty;
                Quick.Prices = [];
                Quick.Total = Quick.Count = string.Empty;
                DetailList.Clear();

                maxFetch = (int)_dm.Config.Options.SearchFetchDetail;
            }
            else if (_vm.Form.Tab.BulkSelected)
            {
                bar = Bulk;
                Bulk.RightString = Bulk.LeftString = string.Empty;
                BulkList.Clear();
                BulkOffers.Clear();

                if (_vm.Form.ItemExchange.Bulk.Pay.CurrencyIndex > 0 
                    && _vm.Form.ItemExchange.Bulk.Get.CurrencyIndex > 0)
                {
                    entity[0] = new() { _vm.Form.ItemExchange.GetCurrencyTag(ExchangeType.Pay) };
                    entity[1] = new() { _vm.Form.ItemExchange.GetCurrencyTag(ExchangeType.Get) };
                    maxFetch = (int)_dm.Config.Options.SearchFetchBulk;
                }
            }
            else if (_vm.Form.Tab.ShopSelected)
            {
                bar = Shop;
                Shop.RightString = Shop.LeftString = string.Empty;
                ShopList.Clear();
                ShopOffers.Clear();

                var curGetList = from list in _vm.Form.ItemExchange.Shop.GetList select list.ToolTip;
                var curPayList = from list in _vm.Form.ItemExchange.Shop.PayList select list.ToolTip;
                if (!curGetList.Any() || !curPayList.Any())
                {
                    Shop.SetSelectCurrencies();
                    return;
                }
                entity[0] = [.. curPayList];
                entity[1] = [.. curGetList];
            }

            // waiting for the trade website : ResultFetching in the middle of the bar (spinner, label, cancel)
            if (bar is not null)
            {
                bar.IsCancelled = false;
                bar.IsFetching = true;
                _fetchingBar = bar;
            }

            var isTradeSearch = entity[0] is null;
            var tradeJson = isTradeSearch ? _vm.GetSerialized(_vm.Form.Market[_vm.Form.MarketIndex], useSaleType: true) : null;
            var isCurrency = _vm.Item is not null && _vm.Item.State.ExchangeCurrency; // quick or detail
            var isItemExchange = _vm.Form.Tab.BulkSelected || _vm.Form.Tab.ShopSelected;
            var usePoeApi = isItemExchange || !isCurrency;
            ResultBar resultBar = null;
            if (usePoeApi)
            {
                var league = _vm.Form.League[_vm.Form.LeagueIndex];
                var market = _vm.Form.Market[_vm.Form.MarketIndex];
                var priceInfo = isTradeSearch
                    ? new PricingInfo(tradeJson, league, market, maxFetch, _vm.Form.SameUser)
                    : new PricingInfo(entity, league, market, minimumStock, maxFetch, _vm.Form.SameUser, _vm.Form.Tab.BulkSelected);
                resultBar = await UpdateWithApi(priceInfo);
                if (updateId != _updateId)
                {
                    return; // a new price check is running
                }
            }
            RefreshResultBar(isItemExchange, resultBar ?? new(state: ResultBarSate.Unimplemented));
        }
        catch (Exception ex)
        {
            throw new Exception("Exception encountered : method UpdateItemPrices", ex);
        }
        finally
        {
            if (updateId == _updateId && bar is not null)
            {
                bar.IsFetching = false;
            }
        }
    }

    internal void RefreshResultBar(bool exchange, ResultBar result)
    {
        if (UpdateResultBar(exchange, result))
        {
            return;
        }

        if (Data.ResultBar is null)
        {
            Data.ResultBar = result;
        }
        else
        {
            Data.ResultBar.Update(_dm, result);
        }

        Rate.ShowMin = Data.ResultBar.IsFetched;
        if (Data.ResultBar.IsFetched)
        {
            Rate.MinAmount = Data.ResultBar.Min.Amount.ToString();
            Rate.MinCurrency = Data.ResultBar.Min.Label;
            Rate.MinImage = Data.ResultBar.Min.Uri;
        }

        Rate.ShowMax = Data.ResultBar.IsMany;
        Rate.ShowAllCurrencies = !Data.ResultBar.IsMany || Data.ResultBar.IsMultiCurrency;
        if (Data.ResultBar.IsMany)
        {
            Rate.MaxAmount = Data.ResultBar.Max.Amount.ToString();
            Rate.MaxCurrency = Data.ResultBar.Max.Label;
            Rate.MaxImage = Data.ResultBar.Max.Uri;
        }

        Quick.RightString = Detail.RightString = Data.ResultBar.FirstLine;
        // single price : written on the line under it, with the message of few results if there is one
        var secondLine = Data.ResultBar.SecondLine;
        Quick.LeftString = !Data.ResultBar.IsFetched || Data.ResultBar.IsMany ? secondLine
            : secondLine.Length > 0 ? Resources.Resources.Main141_ResultsSingle + InfoSeparator + secondLine
            : Resources.Resources.Main141_ResultsSingle;
        Quick.Prices = Data.ResultBar.IsMany ? Data.ResultBar.Prices : []; // single price : nothing to detail

        int removed = Data.StatDetail.Total - Data.StatDetail.ResultLoaded;
        int unpriced = Data.StatDetail.Unpriced;
        if (Data.StatDetail.Begin > 0)
        {
            // one line under the price (two when it is too long) : parts separated by InfoSeparator
            Detail.LeftString = Resources.Resources.Main017_Results + " : " + (Data.StatDetail.Begin - (removed + unpriced))
                + " " + Resources.Resources.Main018_ResultsDisplay + " / " + Data.StatDetail.Begin + " " + Resources.Resources.Main019_ResultsFetched;
            bool isRemoved = removed > 0;
            bool isUnpriced = unpriced > 0;
            if (isRemoved || isUnpriced)
            {
                Detail.LeftString += InfoSeparator + Resources.Resources.Main010_PriceProcessed + " : ";
                if (isRemoved)
                {
                    Detail.LeftString += removed + " " + Resources.Resources.Main025_ResultsAgregate;
                    if (isUnpriced) Detail.LeftString += ", ";
                }
                if (isUnpriced)
                {
                    Detail.LeftString += unpriced + " " + Resources.Resources.Main026_ResultsUnpriced;
                }
            }
            if (Data.StatDetail.Begin < Data.StatDetail.ResultCount)
            {
                FetchDetailIsEnabled = true;
            }
        }
        else
        {
            Detail.LeftString = string.Empty;
        }

        if (Data.ResultData is null)
        {
            Detail.LeftString = "ERROR : Can not retreive data from official website !"; // line under the price, as the other errors
        }
        else
        {
            Detail.LeftString += (Detail.LeftString.Length > 0 ? InfoSeparator : string.Empty) + Resources.Resources.Main027_ResultsTotal + " : " 
                + Data.StatDetail.ResultCount + " " + Resources.Resources.Main020_ResultsListed
                + " / " + Data.ResultData.Total + " " + Resources.Resources.Main021_ResultsMatch;
        }

        var count = Data.StatDetail.Total > 0 ? (Data.StatDetail.Begin - (removed + unpriced)).ToString() : string.Empty;
        Quick.Count = count;
        Quick.Total = count.Length > 0 ? Resources.Resources.Main011_PriceBase + " " + count + " "
            + Resources.Resources.Main017_Results.ToLowerInvariant() : string.Empty;
    }

    internal async Task<ResultBar> UpdateWithApi(PricingInfo pricingInfo)
    {
        string urlApi = string.Empty;
        ReadOnlyMemory<byte> json = default;
        try
        {
            if (pricingInfo.IsTradeEntity)
            {
                json = pricingInfo.TradeJson;
                urlApi = Strings.Api.Trade;
                Data.StatDetail = new();
            }
            else if (pricingInfo.IsExchangeEntity)
            {
                var change = new Models.Poe.Contract.Exchange();
                change.ExchangeData.Status.Option = pricingInfo.Market;
                change.ExchangeData.Minimum = pricingInfo.MinimumStock;
                change.Engine = "new";
                change.ExchangeData.Have = pricingInfo.ExchangeHave;
                change.ExchangeData.Want = pricingInfo.ExchangeWant;

                json = _dm.Json.SerializeToUtf8<Models.Poe.Contract.Exchange>(change);
                urlApi = Strings.Api.Exchange;
                Data.StatBulk = new();
            }
            if (json.IsEmpty)
            {
                return new ResultBar(state: ResultBarSate.NoData);
            }
            var token = _vm.TaskManager.GetPriceToken(initCts: true);
            _vm.TaskManager.PriceTask = _poeApi.RunPriceTask(_vm.Result, pricingInfo, json, urlApi, _vm.Form.Tab.QuickSelected, token);
            return await _vm.TaskManager.PriceTask;
        }
        catch (Exception ex)
        {
            _message.Show(ex.GetFormated(), Resources.Resources.Error005_XUpdateResult, MessageStatus.Error);
        }

        return new ResultBar(state: ResultBarSate.NoResult);
    }

    // private methods
    private void InitFormat()
    {
        if (_dm.Config.Options.Language != language)
        {
            //_bulkFormat = "{0,5} {1,-1} {2,5} {3}   " + Resources.Resources.Main014_ListStock + ": {4,-8} " + Resources.Resources.Main013_ListName + ": {5}";
            _bulkFormat = "{0,5} {1,-1} {2,5} {3}   " + Resources.Resources.Main014_ListStock + ": {4,-8} {5}";
            _shopFormat = Resources.Resources.Main014_ListStock + " : {0,-8} {1,20} {2,-4} ⇐ {3,4} {4}";
            _shopAccountFormat = Resources.Resources.Main206_tabItemShop + "  : {0} ({1})";
            language = _dm.Config.Options.Language;
        }
    }

    /// <summary>
    /// Update Result bar viewmodel
    /// </summary>
    /// <remarks>
    /// Return true to stop the update process
    /// </remarks>
    /// <param name="exchange"></param>
    /// <param name="result"></param>
    /// <returns></returns>
    private bool UpdateResultBar(bool exchange, ResultBar result)
    {
        if (result is null)
        {
            return true;
        }

        if (result.IsEmpty)
        {
            if (exchange)
            {
                if (_vm.Form.Tab.BulkSelected)
                {
                    Bulk.RightString = result.FirstLine;
                    Bulk.LeftString = result.SecondLine;
                }
                if (_vm.Form.Tab.ShopSelected)
                {
                    Shop.RightString = result.FirstLine;
                    Shop.LeftString = result.SecondLine;
                }
            }
            else
            {
                if (Data.StatDetail?.Total > 0)
                {
                    return false;
                }
                Quick.RightString = Detail.RightString = result.FirstLine;
                Quick.LeftString = Detail.LeftString = result.SecondLine;
                Quick.Prices = [];
                Quick.Total = Quick.Count = string.Empty;
            }

            return true;
        }

        if (exchange)
        {
            UpdateExchange();
            return true;
        }

        return false;
    }

    private void UpdateExchange()
    {
        if (_vm.Form.Tab.BulkSelected)
        {
            Bulk.RightString = Resources.Resources.Main002_PriceLoaded;
            Bulk.LeftString = Resources.Resources.Main017_Results + " : " + Data.StatBulk.ResultLoaded + " "
                + Resources.Resources.Main018_ResultsDisplay + " / " + Data.StatBulk.ResultCount + " "
                + Resources.Resources.Main020_ResultsListed
                + InfoSeparator + Resources.Resources.Main004_PriceRefresh;
            return;
        }
        if (_vm.Form.Tab.ShopSelected)
        {
            Shop.RightString = Resources.Resources.Main002_PriceLoaded;
            Shop.LeftString = Resources.Resources.Main004_PriceRefresh;
        }
    }
}
