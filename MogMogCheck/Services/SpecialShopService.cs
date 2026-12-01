using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using HaselCommon.Extensions;
using HaselCommon.Services;
using HaselCommon.Utils;
using Lumina.Excel.Sheets;
using Microsoft.Extensions.Logging;
using MogMogCheck.Config;
using MogMogCheck.Records;
using MogMogCheck.Tables;

namespace MogMogCheck.Services;

[RegisterSingleton, AutoConstruct]
public partial class SpecialShopService : IDisposable
{
    private readonly ILogger<SpecialShopService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly ExcelService _excelService;
    private readonly PluginConfig _pluginConfig;
    private readonly IFramework _framework;
    private uint? _seasonTarget;

    public bool HasData { get; private set; }
    public uint ShopId { get; private set; }
    public ItemHandle CurrencyItem1 { get; private set; }
    public ItemHandle CurrencyItem2 { get; private set; }
    public IReadOnlyList<ShopItem> ShopItems { get; private set; } = [];

    [AutoPostConstruct]
    private void Initialize()
    {
        _framework.Update += Update;
    }

    public void Dispose()
    {
        _framework.Update -= Update;
    }

    private unsafe void Update(IFramework framework)
    {
        var manager = CSBonusManager.Instance();
        if (manager == null || !manager->EventInfo.IsOpenShop)
        {
            Reset();
            return;
        }

        if (_seasonTarget != null && _seasonTarget == manager->EventInfo.SeasonTarget)
            return;

        if (!_excelService.TryGetSubrows<CustomTalkNestHandlers>(720897, out var talkNestHandlers))
            return;

        // game_script/custom/005/CtsEtcVoyagerMoogle_00566.luab
        ShopId = manager->EventInfo.SeasonTarget switch
        {
            0 => talkNestHandlers[5].NestHandler.RowId,
            1 => talkNestHandlers[1].NestHandler.RowId,
            _ => 0
        };

        if (ShopId == 0)
            return;

        if (!_excelService.TryGetRow<CSBonusSeason>(manager->EventInfo.Season, out var seasonRow) ||
            !_excelService.TryGetRow<SpecialShop>(ShopId, out var currentShop))
        {
            Reset();
            return;
        }

        _seasonTarget = manager->EventInfo.SeasonTarget;
        CurrencyItem1 = seasonRow.Item.RowId;
        CurrencyItem2 = seasonRow.Unknown13;

        ShopItems = currentShop.Item
            .Select(item =>
            {
                var receiveItems = item.ReceiveItems
                    .Where(ri => ri.ReceiveCount > 0 && ri.Item.RowId != 0 && ri.Item.IsValid)
                    .Select(ri => new ItemAmount(ri.Item, ri.ReceiveCount))
                    .ToArray();

                if (receiveItems.Length == 0)
                    return default;

                var giveItems = item.ItemCosts
                    .Where(gi => gi.ItemCost.RowId != 0 && gi.ItemCost.IsValid)
                    .Select(gi => new ItemAmount(gi.ItemCost, gi.CurrencyCost))
                    .ToArray();

                if (giveItems.Length == 0)
                    return default;

                return new ShopItem(item.Order, receiveItems, giveItems, item.Quest); // while I support multiple items here, it's not supported in the table
            })
            .Where(item => item != default)
            .OrderBy(item => item.Index)
            .ToArray();

        _logger.LogDebug("Update: SeasonTarget {seasonTarget}, Shop Id {shopId}", _seasonTarget, currentShop.RowId);

        if (_serviceProvider.TryGetService<ShopItemTable>(out var shopItemTable))
            shopItemTable.SetReloadPending();

        HasData = true;
    }

    private void Reset()
    {
        if (!HasData)
            return;

        HasData = false;

        _seasonTarget = null;
        ShopId = 0;
        CurrencyItem1 = 0;
        CurrencyItem2 = 0;
        ShopItems = [];
    }
}
