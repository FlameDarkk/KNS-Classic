using System.Text.Json.Nodes;

namespace KnS.Tests.Integration;

[Collection(SharedServer.Name)]
public sealed class StoryCardTests(ServerFixture server)
{
    private static JsonNode Card(JsonObject reply, long cardId) =>
        reply["story_card_infos"]!.AsArray().Single(row => row!["story_card_id"]!.GetValue<long>() == cardId)!;

    private async Task<long> PlayerAsync(string device)
    {
        long user = (await server.CallGatewayAsync(51, new { hub_did = device }))["user_no"]!.GetValue<long>();
        await server.CallGatewayAsync(60, new { }, user);
        server.Execute($"INSERT OR REPLACE INTO tutorial_progress(user_no, quest_id) VALUES({user},0)");
        return user;
    }

    [Fact]
    public async Task Stage_counter_unlocks_Jeannes_card_and_rewards_it_once()
    {
        long user = await PlayerAsync("story-cards-jeanne");
        Assert.Empty((await server.CallGatewayAsync(161, new { }, user))["story_card_infos"]!.AsArray());
        server.Execute($"INSERT INTO story_completion(user_no, story_id) VALUES({user},7000007)");
        JsonObject list = await server.CallGatewayAsync(161, new { }, user);
        Assert.Equal(0, Card(list, 7200001)["quest_count"]!.GetValue<long>());
        Assert.Single(list["story_card_infos"]!.AsArray());
        Assert.NotEqual(0, (await server.CallGatewayAsync(162, new { story_card_id = 7200001 }, user))["errno"]!.GetValue<long>());

        var battle = new { stage_no = 3000001, stage_result = 1, story_card_quest_list = new { perfect_guard = 60, stun = 50 } };
        server.Execute($"INSERT INTO stage_start(user_no, stage_id) VALUES({user},3000001)");
        JsonObject played = await server.CallGatewayAsync(72, battle, user);
        Assert.Equal(60, Card(played, 7200001)["quest_count"]!.GetValue<long>());
        JsonObject replay = await server.CallGatewayAsync(72, battle, user);
        Assert.Equal(60, Card(replay, 7200001)["quest_count"]!.GetValue<long>());
        server.Execute($"INSERT INTO stage_start(user_no, stage_id) VALUES({user},3000001)");
        played = await server.CallGatewayAsync(72, battle, user);
        Assert.Equal(100, Card(played, 7200001)["quest_count"]!.GetValue<long>());

        long gold = server.Scalar($"SELECT gold FROM gameuser WHERE user_no={user}");
        long points = server.Scalar($"SELECT count FROM user_goods WHERE user_no={user} AND item_id=1900016");
        JsonObject claimed = await server.CallGatewayAsync(162, new { story_card_id = 7200001 }, user);
        Assert.Equal(0, claimed["errno"]!.GetValue<long>());
        Assert.Equal(1, claimed["complete_story_card_info"]!["complete"]!.GetValue<long>());
        Assert.Equal(1, Card(claimed, 7200001)["complete"]!.GetValue<long>());
        Assert.Equal(0, Card(claimed, 7200002)["quest_count"]!.GetValue<long>());
        Assert.Equal(gold + 10_000, server.Scalar($"SELECT gold FROM gameuser WHERE user_no={user}"));
        Assert.Equal(points + 250, server.Scalar($"SELECT count FROM user_goods WHERE user_no={user} AND item_id=1900016"));
        Assert.NotEqual(0, (await server.CallGatewayAsync(162, new { story_card_id = 7200001 }, user))["errno"]!.GetValue<long>());
        Assert.Equal(gold + 10_000, server.Scalar($"SELECT gold FROM gameuser WHERE user_no={user}"));
        Assert.Equal(1, Card(await server.CallGatewayAsync(161, new { }, user), 7200001)["complete"]!.GetValue<long>());
    }

    [Fact]
    public async Task Existing_ally_book_opens_a_card_only_after_its_prerequisite()
    {
        long user = await PlayerAsync("story-cards-hiroshi");
        server.Execute($"INSERT INTO fellow_book(user_no, fellow_id) VALUES({user},100475)");
        Assert.NotEqual(0, (await server.CallGatewayAsync(162, new { story_card_id = 7200006 }, user))["errno"]!.GetValue<long>());
        server.Execute($"INSERT INTO story_completion(user_no, story_id) VALUES({user},7200005)");
        JsonObject list = await server.CallGatewayAsync(161, new { }, user);
        Assert.Equal(1, Card(list, 7200006)["quest_count"]!.GetValue<long>());
        Assert.Equal(0, (await server.CallGatewayAsync(162, new { story_card_id = 7200006 }, user))["errno"]!.GetValue<long>());
    }

    [Fact]
    public async Task Accepted_Arena_and_Raid_attempts_credit_cards_once()
    {
        long user = await PlayerAsync("story-cards-competition");
        long opponent = await PlayerAsync("story-cards-opponent");
        server.RegisterArenaPlayer(opponent);
        server.Execute($"INSERT INTO story_completion(user_no, story_id) VALUES({user},7000110),({user},7000207),({user},7000217),({user},7200003)");

        Assert.Equal(0, (await server.CallGatewayAsync(402, new { pvp_user_no = opponent }, user))["errno"]!.GetValue<long>());
        var battle = new { pvp_user_no = opponent, pvp_player_hp = 100, pvp_player_max_hp = 100,
            pvp_enemy_hp = 0, pvp_enemy_max_hp = 100, story_card_quest_list = new { frozen = 7 } };
        for (int attempt = 0; attempt < 2; attempt++)
        {
            JsonObject arena = await server.CallGatewayAsync(403, battle, user);
            Assert.Equal(1, Card(arena, 7200014)["quest_count"]!.GetValue<long>());
            Assert.Equal(7, Card(arena, 7200015)["quest_count"]!.GetValue<long>());
            Assert.Equal(14, Card(arena, 7200030)["quest_count"]!.GetValue<long>());
        }

        JsonObject board = await server.CallGatewayAsync(501, new { }, user);
        long raidNumber = board["ongoing_raid_info"]![0]!["raid_no"]!.GetValue<long>();
        Assert.Equal(0, (await server.CallGatewayAsync(503, new { raid_no = raidNumber }, user))["errno"]!.GetValue<long>());
        for (int attempt = 0; attempt < 2; attempt++)
        {
            JsonObject raid = await server.CallGatewayAsync(504, new { score = 1500 }, user);
            Assert.Equal(1, Card(raid, 7200022)["quest_count"]!.GetValue<long>());
            Assert.Equal(1500, Card(raid, 7200004)["quest_count"]!.GetValue<long>());
        }
    }
}
