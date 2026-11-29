const assert = require('node:assert/strict');
const test = require('node:test');
const Headless = require('../headless.js');
const fixture = require('./fixtures/guest-stage-3000001.json');

test('reopening the native mailbox removes mail the server no longer lists', async () => {
  const h = Headless.replay('guest-stage-3000001');
  const date = JSON.parse(fixture.entries.find(entry => entry.key.endsWith('#60')).response).server_time;
  let serverTime = date;
  const row = {
    mail_no: 801, recv_user_no: 10001, send_user_no: 0, send_user_hub_uid: '',
    send_user_hub_id: 'RewardSender', message: 'Sample reward', text_code: 0, type: 2,
    item_id1: 1900008, value1: 5, item_id2: 0, value2: 0, reg_date: date,
  };
  h.net.on(63, request => {
    const type = request.json.params.type;
    const mail_info = type === 2 && serverTime < date + 7 * 86400 ? [row] : [];
    return { protocol: 63, errno: 0, type, mail_info, total_mail_count: mail_info.length };
  });

  await h.login();
  h.texts();
  await h.tapArea('touchPopChar', 8);
  await h.run(50);
  const labels = h.texts();
  assert.ok(labels.includes('Message from RewardSender'));
  assert.ok(labels.some(text => /^(6|7) day\(s\) left$/.test(text)));
  assert.notEqual(h.call('GetMailInfoByIndex', 0, 2), 0);

  await h.tapArea('touchPopupMessage', 1, 3, 'Scene_Event_SC_POPUP_MESSAGE');
  await h.run(20);
  assert.equal(h.popup, -1);

  serverTime += 7 * 86400;
  await h.tapArea('touchPopChar', 8);
  await h.run(50);
  assert.equal(h.net.protocols.filter(protocol => protocol === 63).length, 4);
  assert.equal(h.call('GetMailInfoByIndex', 0, 2), 0);
  assert.deepEqual(h.net.unanswered, []);
  assert.deepEqual(h.stubs, []);
});
