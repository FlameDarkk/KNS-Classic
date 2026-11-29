const assert = require('node:assert/strict');
const test = require('node:test');
const Headless = require('../headless.js');

test('native Arena renders the eligible rows returned by the opponent protocol', async () => {
  const h = Headless.replay('guest-stage-3000001');
  const { guestGotLiteral, guestGot, guestOffset } = h.L.arenaLobby;
  h.expectLiteral(guestGotLiteral, guestGot);

  for (const entry of h.net.queues.get('POST /1mhero/gateway.php #60').list) {
    const reply = JSON.parse(entry.response);
    reply.user_info.user_level = 10;
    entry.response = JSON.stringify(reply);
  }
  const opponents = [
    { user_no: 10050, user_hub_uid: '10050', user_hub_id: 'LevelOneRival',
      user_nickname: 'LevelOneRival', user_level: 1, user_pvp_point: 12 },
    { user_no: 10051, user_hub_uid: '10051', user_hub_id: 'VeteranRival',
      user_nickname: 'VeteranRival', user_level: 27, user_pvp_point: 1 },
  ];
  for (let i = 2; i < 8; i++) {
    const name = `Rival${i}`;
    opponents.push({ ...opponents[0], user_no: 10050 + i, user_hub_uid: String(10050 + i),
      user_hub_id: name, user_nickname: name });
  }
  h.net.on(121, { protocol: 121, errno: 0, achievement_infos: [] });
  h.net.on(122, { protocol: 122, errno: 0, achievement_infos: [] });
  h.net.on(405, { protocol: 405, errno: 0, week: 3, cur_pvp_remain_time: 12345,
    pvp_ranking_reward_info: [], pvp_mission_reward_info: [] });
  h.net.on(408, { protocol: 408, errno: 0, pvp_user_info: opponents,
    user_pvp_ranking_info: {}, master_pvp_recovery_info: { PvpRecoveryValue: 3 } });
  h.net.on('/hub/users', { error_code: 0, error_detail: '', friend_list: [],
    user_list: opponents.map(({ user_hub_uid, user_nickname }) =>
      ({ uid: user_hub_uid, name: user_nickname, id: '', fbid: '', picture: '', country: '' })) });

  await h.login();
  const hub = h.u32(h.got + guestGot);
  assert.equal(hub, h.sym('g_HubMngData'));
  const guest = h.cpu.m8[hub + guestOffset];
  h.cpu.m8[hub + guestOffset] = 0; // Unlock Arena for the guest replay fixture.
  await h.tapArea('touchPopChar', 5);
  await h.run(95);
  assert.equal(h.scene, 8);
  assert.ok(h.net.protocols.includes(408));
  const texts = h.texts();
  for (const label of ['Battle Opponent', 'LevelOneRival', 'VeteranRival', 'Battle']) {
    assert.ok(texts.includes(label), label);
  }
  assert.deepEqual(texts.filter(text => /Rival/.test(text)),
    ['LevelOneRival', 'VeteranRival', 'Rival2', 'Rival3', 'Rival4']);
  h.cpu.m8[hub + guestOffset] = guest;
  await h.tapArea('touchBattleInfo', 1);
  await h.run(40);
  assert.equal(h.scene, 17);
  assert.deepEqual(h.net.unanswered, []);
  assert.deepEqual(h.stubs, []);
});
