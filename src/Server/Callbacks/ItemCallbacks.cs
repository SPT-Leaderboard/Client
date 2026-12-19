using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Utils;
using SPTLeaderboard.Server.Models.Requests;
using SPTLeaderboard.Server.Utils;

namespace SPTLeaderboard.Server.Callbacks;

[Injectable]
public class ItemCallbacks(HttpResponseUtil httpResponseUtil, ItemUtils itemUtils, Seasonal.SeasonalSaves saves)
{
    public ValueTask<string> HandleItemPrices(ItemPricesRequestData requestData, SPTarkov.Server.Core.Models.Common.MongoId sessionId)
    {
        if (!saves.IsSeasonal(sessionId))
            return ValueTask.FromResult(httpResponseUtil.NoBody(0));

        return new ValueTask<string>(httpResponseUtil.NoBody(itemUtils.GetTotalHandBookPrice(requestData.TemplateIds)));
    }
}