const assert = require('node:assert/strict');
const test = require('node:test');
const Headless = require('../headless.js');
const fixture = require('./fixtures/guest-stage-3000001.json');

const ready = { story_card_id: 7200001, complete: 0, quest_count: 100 };
const earned = { ...ready, complete: 1 };
const next = { story_card_id: 7200002, complete: 0, quest_count: 0 };

test('native lobby claims a ready Story Card and plays its story', async () => {
  const h = Headless.replay('guest-stage-3000001');
  const profile = JSON.parse(fixture.entries.find(entry => entry.key.endsWith('#60')).response);
  h.net.on(161, { protocol: 161, errno: 0, story_card_infos: [ready] });
  h.net.on(162, request => {
    assert.equal(request.json.params.story_card_id, earned.story_card_id);
    return {
      protocol: 162, errno: 0,
      complete_story_card_info: earned, story_card_infos: [earned, next],
      story_info: { story_id: 7000001 }, user_info: profile.user_info, update_item_etc_info: [],
    };
  });

  await h.login();
  await h.run(200);
  assert.equal(h.net.protocols.filter(protocol => protocol === 162).length, 1);
  assert.ok((await h.screen(3)).includes('DrawStoryScene'));
  assert.equal(h.call('CheckStoryComplete'), -1);
  assert.deepEqual(h.net.unanswered, []);
  assert.deepEqual(h.stubs, []);
});

test('native Collect Story Cards tab opens and dismisses the earned card', async () => {
  const h = Headless.replay('guest-stage-3000001');
  h.net.on(161, { protocol: 161, errno: 0, story_card_infos: [earned, next] });
  await h.login();
  await h.tapArea('touchPopChar', 9);
  await h.run(30);
  h.texts();

  const popupEvent = 'Scene_Event_SC_POPUP_ACHIEVEMENT';
  await h.tapArea('touchAchievement', 8, 3, popupEvent);
  await h.run(20);
  const labels = h.texts();
  assert.ok(labels.includes('Story Open'));
  assert.ok(labels.includes('Story Close'));
  await h.touch(500, 190, 3, popupEvent);
  await h.run(20);
  const card = h.texts();
  assert.ok(card.includes('Jeanne the Saintess'));
  assert.ok(card.some(text => text.includes('A revelation of God')));
  assert.ok(card.includes('Close'));

  assert.equal(h.call('GetTouchStoryCardBoardID', 650, 560), 100);
  await h.touch(650, 560, 3, popupEvent);
  assert.equal(h.popup, 0);
  await h.tapArea('touchAchievement', 1, 3, popupEvent);
  await h.run(20);
  assert.equal(h.popup, -1);
  assert.deepEqual(h.net.unanswered, []);
  assert.deepEqual(h.stubs, []);
});
