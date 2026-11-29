using System.Text.Json.Serialization;
using KnS.Game.Gateway;
using KnS.Game.Models;
using KnS.Game.Players;
using KnS.Game.Rewards;
using KnS.Game.Rules;
using KnS.Game.Stages;

namespace KnS.Game.Protocols.Quests;

public sealed class StoryCardListHandler(PlayerDirectory directory, StoryCardService cards) : IProtocolHandler
{
    public ProtocolResult Handle(GatewayRequest request) =>
        ProtocolResult.Success(new StoryCardListResponse(cards.List(directory.ResolveCurrent(request).UserNumber)));
}

public sealed record StoryCardListResponse(
    [property: JsonPropertyName("story_card_infos")] IReadOnlyList<StoryCardRow> Cards);

public sealed class StoryCardCompleteHandler(PlayerDirectory directory, StoryCardService cards, StoryService stories,
    PlayerProfileService profiles, RewardGrantService rewards) : IProtocolHandler
{
    public ProtocolResult Handle(GatewayRequest request)
    {
        Player player = directory.ResolveCurrent(request);
        long userNumber = player.UserNumber;
        if (cards.Complete(userNumber, request.Parameters.GetInt64("story_card_id")) is not { } rule)
            return ProtocolResult.Refused("story card is not ready to complete");

        profiles.AwardExperience(userNumber, profiles.ApplyExpBoost(userNumber, rule.Experience));
        rewards.Grant(userNumber, CurrencyItems.Gems, rule.Gems);
        rewards.Grant(userNumber, CurrencyItems.HeroPoints, rule.HeroPoints);
        rewards.Grant(userNumber, CurrencyItems.Gold, rule.Gold);
        return ProtocolResult.Success(new StoryCardCompleteResponse(
            new StoryCardRow(rule.CardId, 1, rule.Goal), cards.List(userNumber), stories.Current(userNumber),
            profiles.BuildUserInfo(player), profiles.GetGoods(userNumber)));
    }
}

public sealed record StoryCardCompleteResponse(
    [property: JsonPropertyName("complete_story_card_info")] StoryCardRow Completed,
    [property: JsonPropertyName("story_card_infos")] IReadOnlyList<StoryCardRow> Cards,
    [property: JsonPropertyName("story_info")] StoryRow Story,
    [property: JsonPropertyName("user_info")] UserInfo User,
    [property: JsonPropertyName("update_item_etc_info")] IReadOnlyList<GoodsEntry> Goods);
