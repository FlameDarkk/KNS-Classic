using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using KnS.Data.Repositories;
using KnS.Protocol;
using KnS.Protocol.Json;

namespace KnS.Game.Stages;

public sealed record StoryCardRow(
    [property: JsonPropertyName("story_card_id")] long CardId,
    [property: JsonPropertyName("complete")] long Complete,
    [property: JsonPropertyName("quest_count")] long QuestCount);

public sealed class StoryCardService(StoryRepository stories, FellowRepository fellows, GoodsRepository goods)
{
    private static readonly Dictionary<long, string> CombatCounters = new()
    {
        [1] = "perfect_guard", [2] = "stun", [3] = "burn", [4] = "vampire",
        [5] = "frozen", [6] = "chain_lightning",
    };

    public IReadOnlyList<StoryCardRow> List(long userNumber)
    {
        HashSet<long> completed = stories.Completed(userNumber);
        Dictionary<long, long> counts = stories.CardProgress(userNumber);
        HashSet<long> book = fellows.GetBook(userNumber).Select(row => row.FellowId).ToHashSet();
        Dictionary<long, long> holdings = goods.GetAll(userNumber).ToDictionary(row => row.ItemId, row => row.Count);
        return stories.Cards().Where(card => completed.Contains(card.CardId) || completed.Contains(card.PreviousId))
            .Select(card => Row(card, completed, counts, book, holdings)).ToList();
    }

    public StoryCardRule? Complete(long userNumber, long cardId)
    {
        StoryCardRule? rule = stories.Cards().FirstOrDefault(card => card.CardId == cardId);
        if (rule is null || !List(userNumber).Any(row => row.CardId == cardId && row.Complete == 0 && row.QuestCount >= rule.Goal))
            return null;
        return stories.Complete(userNumber, cardId) ? rule : null;
    }

    public void RecordStage(long userNumber, long stageId, long clears, RequestParameters request, IReadOnlyList<EventOfferRecord> offers)
    {
        var combat = new RequestParameters(request["story_card_quest_list"] as JsonObject);
        IReadOnlyList<JsonNode?> achievements = request.GetList("achievement_list");
        Record(userNumber, card => card.ObjectiveType switch
        {
            30 => offers.Where(offer => offer.ItemId == card.Target).Sum(offer => offer.Count),
            // Collapsed Tower boss rows end in 11, 31, 51 and 71 in the native stage table.
            40 => stageId - card.StageId is 11 or 31 or 51 or 71 ? clears : 0,
            41 => stageId == card.StageId ? clears : 0,
            70 => achievements.OfType<JsonObject>()
                .Where(row => LenientJson.NumericallyEquals(row["type"], 43000 + card.Target))
                .Select(row => LenientJson.TryToInt64(row["count"]) ?? 0)
                .DefaultIfEmpty().Max(),
            _ => CombatCount(card, combat),
        });
    }

    public void RecordArena(long userNumber, long points, RequestParameters request)
    {
        var combat = new RequestParameters(request["story_card_quest_list"] as JsonObject);
        Record(userNumber, card => card.ObjectiveType switch
        {
            60 => 1,
            61 => points,
            _ => CombatCount(card, combat),
        });
    }

    public void RecordRaid(long userNumber, long stageId, long score) => Record(userNumber, card => card.ObjectiveType switch
    {
        50 => 1,
        51 => score,
        52 => stageId == card.StageId ? score : 0,
        _ => 0,
    });

    public void RecordDraw(long userNumber, long count) =>
        Record(userNumber, card => card.ObjectiveType == 10 ? count : 0);

    public void RecordGathered(long userNumber, IReadOnlyList<(long ItemId, long Count)> items) =>
        Record(userNumber, card => card.ObjectiveType == 30
            ? items.Where(item => item.ItemId == card.Target).Sum(item => item.Count)
            : 0);

    private static long CombatCount(StoryCardRule card, RequestParameters combat) =>
        CombatCounters.TryGetValue(card.ObjectiveType, out string? name) ? combat.GetInt64OrFallback(name) : 0;

    private void Record(long userNumber, Func<StoryCardRule, long> credit)
    {
        HashSet<long> completed = stories.Completed(userNumber);
        Dictionary<long, long> counts = stories.CardProgress(userNumber);
        foreach (StoryCardRule card in stories.Cards())
        {
            if (!completed.Contains(card.PreviousId) || completed.Contains(card.CardId)) continue;
            long amount = Math.Clamp(credit(card), 0, Math.Max(0, card.Goal - counts.GetValueOrDefault(card.CardId)));
            if (amount > 0) stories.Add(userNumber, card.CardId, amount);
        }
    }

    private static StoryCardRow Row(StoryCardRule card, HashSet<long> completed, Dictionary<long, long> counts,
        HashSet<long> book, Dictionary<long, long> holdings)
    {
        bool done = completed.Contains(card.CardId);
        long saved = counts.GetValueOrDefault(card.CardId);
        long count = card.ObjectiveType switch
        {
            20 => book.Contains(card.Target) ? 1 : 0,
            30 => Math.Max(saved, holdings.GetValueOrDefault(card.Target)),
            _ => saved,
        };
        return new StoryCardRow(card.CardId, done ? 1 : 0, done ? card.Goal : Math.Min(card.Goal, count));
    }
}
