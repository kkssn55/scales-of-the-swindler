// Exercise the release player by using its visible controls. The read-only
// observer reports the same hit areas as the HUD. No save or state injection.
import { chromium, webkit } from 'playwright';
import fs from 'node:fs';
import { fileURLToPath } from 'node:url';
import assert from 'node:assert/strict';
import { setTimeout as waitMs } from 'node:timers/promises';

const [engine, device, output, run = 'all'] = process.argv.slice(2);
assert(['chromium', 'webkit'].includes(engine));
assert(['desktop', 'mobile'].includes(device));
const phone = device === 'mobile';
const playwright = engine === 'webkit' ? webkit : chromium;
const browser = await playwright.launch({
  headless: true,
  ...(engine === 'chromium'
    ? {
        ...(process.env.CHROME ? { executablePath: process.env.CHROME } : {}),
        args: ['--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--disable-dev-shm-usage'],
      }
    : {}),
});
const url = 'http://127.0.0.1:8080/?rs-observe=1';
const viewport = phone ? { width: 844, height: 390 } : { width: 1024, height: 576 };
const profile = phone
  ? {
      isMobile: true,
      hasTouch: true,
      deviceScaleFactor: 1.25,
      userAgent:
        engine === 'webkit'
          ? 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1'
          : 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/139.0.0.0 Mobile Safari/537.36',
    }
  : {};
const runs = run === 'all' ? ['rush', 'guide', 'caught', 'default', 'campaign'] : run.split(',');
fs.mkdirSync(output, { recursive: true });
const readPlan = (name) =>
  fs
    .readFileSync(fileURLToPath(new URL('./plans/' + name + '.txt', import.meta.url)), 'utf8')
    .trim()
    .split(/\r?\n/);

function decode(line) {
  const [head, buttons, pan, bag, cells, note] = line.split('|');
  if (!buttons || pan === undefined || bag === undefined) return;
  const names =
    'screen frame w h cycle deal phase outcome ending cash suspicion bars timer time rewind inspectors highest missing selected tab page dragged carrying rotated muted card quality step hdr focus map next reduced captions resolution samples seen rawMs correctionMs touch zoom zoomMix lack waiting beat hand inGold bonus coins coinFocus threat guard perfect strike lift rush bank pot multi fall best angle'.split(
      ' ',
    );
  const state = { line, head, note };
  head.split(',').forEach((v, i) => {
    if (i < names.length) state[names[i]] = Number.isFinite(+v) ? +v : v;
  });
  const rows = (chunk) =>
    chunk
      .split(';')
      .filter(Boolean)
      .map((v) => v.split(','));
  state.pan = rows(pan).map((row) => row.map(Number));
  state.bag = bag;
  state.cells = rows(cells ?? '').map((row) => row.map(Number));
  const all = rows(buttons);
  state.blockedNext = all.find(([act, , , , on]) => act === 'NextDeal' && on === '0');
  const controls = all.filter(([, , , , on]) => on === '1');
  state.get = (act, a, b, id) =>
    controls.find(
      (row) =>
        row[0] === act &&
        (a == null || +row[1] === a) &&
        (b == null || +row[2] === b) &&
        (id == null || row[3] === id),
    );
  return state;
}

async function scenario(name) {
  const dir = output + '/' + name;
  fs.mkdirSync(dir, { recursive: true });
  const context = await browser.newContext({ viewport, ...profile });
  const page = await context.newPage();
  let state,
    waitingForBoot = false,
    signature = '',
    canvas,
    inputs = 0,
    miss = 0,
    failed = '',
    warnings = 0;
  const trace = (line) => fs.appendFileSync(dir + '/events.log', line + '\n');
  const log = (line) => {
    console.log(name, line);
    trace(line);
  };
  const faults = [];
  const problems = (msg) => {
    if (faults.length < 15) faults.push(msg.slice(0, 300));
  };
  page.on('pageerror', (error) => problems('Uncaught ' + error));
  page.on('dialog', async (d) => {
    problems(d.message());
    await d.dismiss();
  });
  page.on('crash', () => {
    failed = 'Browser crash';
  });
  page.on('console', (m) => {
    const msg = m.text(),
      index = msg.indexOf('RS|');
    if (index < 0) {
      if (/exception|shader error|failed to load|not supported on this GPU/i.test(msg) || m.type() === 'error')
        problems(msg);
      if (msg.includes('sound which is not loaded')) warnings++;
      return;
    }
    const row = decode(
      msg
        .slice(index + 3)
        .split('\n')[0]
        .trim(),
    );
    // A slow navigation can still deliver a final Cover from the old player.
    if (!row || (waitingForBoot && (row.screen !== 'Cover' || row.frame !== 1))) return;
    waitingForBoot = false;
    state = row;
    miss = Math.max(miss, row.missing);
    const token = [row.cycle, row.deal, row.screen, row.phase, row.outcome, row.ending, row.map, row.rush, row.guard, row.fall].join('/');
    if (token !== signature) {
      signature = token;
      trace(row.head);
      if (row.screen === 'Placement' || row.ending !== 'None') console.log(name, token);
    }
  });
  async function until(predicate, label, timeout = 60000) {
    const start = Date.now();
    while (!state || !predicate(state)) {
      if (failed || Date.now() - start >= timeout)
        throw Error((failed || 'timeout') + ' waiting for ' + label + ' at ' + state?.head);
      await waitMs(35);
    }
    return state;
  }
  async function reloadCover(label) {
    waitingForBoot = true;
    state = canvas = null;
    signature = '';
    await page.reload({ waitUntil: 'domcontentloaded', timeout: 120000 });
    await until((s) => s.screen === 'Cover', label, 300000);
  }

  // Keep the next IndexedDB commit behind a real read-only transaction until
  // the document unloads. No save data, player methods or timers are replaced.
  async function holdNextWrite() {
    await page.evaluate(() => new Promise((resolve, reject) => {
      const opening = indexedDB.open('/idbfs');
      opening.onerror = () => reject(opening.error);
      opening.onupgradeneeded = () => opening.transaction.abort();
      opening.onsuccess = () => {
        const db = opening.result;
        const read = db.transaction('FILE_DATA', 'readonly');
        const store = read.objectStore('FILE_DATA');
        const start = performance.now();
        read.onabort = () => reject(read.error);
        read.oncomplete = () => db.close();
        const next = () => {
          const probe = store.get('__qa_read_only__');
          probe.onsuccess = () => {
            resolve();
            if (performance.now() - start < 120000) next();
          };
        };
        next();
      };
    }));
    log('READ ONLY: next IndexedDB write pending');
  }

  async function photo(label) {
    if (!state) return;
    const file = dir + '/' + state.cycle + '-' + String(state.deal).padStart(2, '0') + '-' + label + '.jpg';
    if (fs.existsSync(file)) return;
    // Read the shelf after its cards have risen, the coin counter has settled
    // and the 0.9 s loot message is gone. Use game time, even on a slow GPU.
    if (state.screen === 'Maintenance' && state.phase === 'Open' &&
        ['convert-gold', 'sealed', 'unsealed', 'last-stock', 'shop', 'stock-blocked', 'stock-ready'].includes(label)) {
      const from = state.time;
      if (from < 56000)
        await until((s) => s.time >= from + 1100 || s.screen !== 'Maintenance', 'clear shop view', 120000);
      assert.equal(state.screen, 'Maintenance', 'the shop must still be on screen');
    }
    // The observer runs before the browser compositor has displayed this
    // paint. On slow WebKit the screenshot can otherwise show the last layout
    // (e.g. the cloth is still in hand). Do not delay a timed verdict.
    if (state.map || ['Placement', 'Cover', 'Pause', 'Maintenance', 'Replay'].includes(state.screen)) {
      const before = state.frame;
      await until((s) => s.frame >= before + 2, 'paint ' + label, 120000);
    }
    await waitMs(120);
    await page.screenshot({ path: file, type: 'jpeg', quality: 94, scale: 'css', timeout: 90000 });
  }
  async function press(act, done, a, b, id) {
    const visible = (s) => {
      const item = s.get(act, a, b, id);
      return item && +item[5] >= 0 && +item[5] < s.w && +item[6] >= 0 && +item[6] < s.h;
    };
    let entry = '';
    for (let i = 0; i < 3; i++) {
      const old = await until(visible, [act, a, b, id].join(' '), 90000);
      const control = old.get(act, a, b, id);
      if (!canvas || i > 0) canvas = await page.locator('canvas').boundingBox();
      const x = canvas.x + (canvas.width * Number(control[5])) / old.w,
        y = canvas.y + (canvas.height * Number(control[6])) / old.h;
      entry = [old.cycle, old.deal, old.frame, act, a, b, id, Math.round(x), Math.round(y)].join(' ');
      trace(entry);
      inputs++;
      if (phone) await page.touchscreen.tap(x, y);
      else await page.mouse.click(x, y, { delay: 36 });
      const acknowledged = (s) => s.frame > old.frame && done(s, old);
      const started = Date.now(),
        frame = state.frame;
      await until(
        (s) => acknowledged(s) || (s.frame > frame + 6 && Date.now() - started > 2700),
        'player response to ' + act,
        125000,
      );
      if (acknowledged(state)) return;
      // Never repeat a purchase after a state change or across a scene.
      if (
        !state.get(act, a, b, id) ||
        state.screen !== old.screen ||
        state.deal !== old.deal ||
        state.bag !== old.bag ||
        state.cash !== old.cash
      )
        break;
      trace('missed tap ' + act);
    }
    throw Error('Control did not respond ' + entry + ' ' + state.note);
  }
  const sameDeal = () => state.cycle === 1 && [1, 5, 9, 13, 17].includes(state.deal);
  async function intro() {
    if (state.screen === 'Cover') {
      await photo('cover');
      await press('Enter', (s) => s.screen !== 'Cover');
    }
    if (state.screen === 'DealIntro') {
      if (sameDeal()) {
        await until((s) => s.screen !== 'DealIntro' || s.time > 800, 'boss entrance');
        if (state.screen === 'DealIntro') await photo('boss');
      }
      if (state.deal !== 1 && state.get('Skip')) await press('Skip', (s) => s.screen !== 'DealIntro');
      await until((s) => s.screen !== 'DealIntro', 'table', 120000);
    }
    // The shelf slides up for 280 ms of game time. A hit area is present
    // during the reveal but its centre can still be below the canvas.
    if (state.screen === 'Placement')
      await until((s) => s.screen !== 'Placement' || s.time >= 350, 'shelf in view', 120000);
    if (state.screen === 'Placement' && (sameDeal() || state.deal === 20)) await photo('table');
  }
  async function settle() {
    if (state.screen === 'Countdown') await until((s) => s.screen !== 'Countdown', 'balance resolution', 600000);
    if (state.screen === 'CollapseJudge') {
      await until((s) => s.screen !== 'CollapseJudge' || s.get('Confirm'), 'verdict', 120000);
      if ([1, 4, 17, 20].includes(state.deal)) await photo('verdict');
      if (state.get('Confirm')) await press('Confirm', (s) => s.screen !== 'CollapseJudge');
    }
  }
  async function select(uid) {
    if (state.selected === uid) return;
    if (state.selected) await press('Select', (s) => !s.selected, state.selected);
    await press('Select', (s) => s.selected === uid, uid);
  }
  function rearPoint(col) {
    const [a, b] = state.cells.slice(col + 6, col + 8);
    const i = col === 1 ? 2 : 0; // Pick on the upper face of B3, drop on the floor of A3.
    return [
      canvas.x + (.5 * (a[i] + b[i]) * canvas.width) / state.w,
      canvas.y + (.5 * (a[i + 1] + b[i + 1]) * canvas.height) / state.h,
    ];
  }
  async function rearEdit() {
    await until((s) => s.zoom === 1 && s.zoomMix === 1000 && s.cells.length === 9, 'close view of pan');
    await photo('rear-pan');
    const before = state.pan;
    const spacing = state.cells[1][1] - state.cells[7][1];
    assert(spacing > state.h * .19, 'the front and back rows must be distinct');
    const point = rearPoint;
    const moved = (s) => !s.dragged && s.pan.some(([uid,x,y]) => uid === 2 && x === 0 && y === 2);
    trace([state.cycle, state.deal, state.frame, 'PickRear', 2, 'B3', ...point(1).map(Math.round)].join(' '));
    if (phone) {
      await page.touchscreen.tap(...point(1));
      await until((s) => s.carrying && s.dragged === 2, 'tap rear gold', 120000);
      await press('PanView', (s) => s.zoomMix === 0 && s.dragged === 2);
      assert(state.cells[1][1] - state.cells[7][1] < spacing * .55, 'zoom-out returned to wide');
      await press('PanView', (s) => s.zoomMix === 1000 && s.dragged === 2);
      trace([state.cycle, state.deal, state.frame, 'DropRear', 2, 'A3', ...point(0).map(Math.round)].join(' '));
      await page.touchscreen.tap(...point(0));
    } else {
      await page.mouse.move(...point(1));
      await page.mouse.down();
      await until((s) => s.dragged === 2, 'pick rear gold', 120000);
      trace([state.cycle, state.deal, state.frame, 'DropRear', 2, 'A3', ...point(0).map(Math.round)].join(' '));
      await page.mouse.move(...point(0), { steps: 4 });
      await page.mouse.up();
    }
    inputs += 2;
    await until(moved, 'move from B3 to A3 on the 3D pan', 120000);
    await photo('rear-moved');
    await press('Grab', (s) => s.dragged === 2 && s.carrying, 2);
    await photo('rear-edit');
    await press('PlaceCell', (s) => !s.dragged && s.pan.some(([uid,x,y]) => uid === 2 && x === 1 && y === 2), 1, 2);
    assert.deepEqual(state.pan, before, 'the other bar must not move');
    if (!phone) {
      await page.keyboard.press('z');
      await until((s) => !s.zoomMix && !s.zoom, 'Z restores wide view', 120000);
      await press('PanView', (s) => s.zoomMix === 1000);
    }
    log('REAR B3 A3 B3 ' + state.head);
  }
  async function command(line) {
    const [num, op, ...args] = line.trim().split(/ +/),
      [a, b, c, t] = args.map(Number);
    await intro();
    assert.equal(state.deal, +num, line);
    if (!['Drop', 'Bell', 'Forfeit', 'Detonate', 'Sleight'].includes(op)) await settle();
    switch (op) {
      case 'Drop':
        await press('Grab', (s) => s.dragged === a && s.carrying, a);
        assert.equal(state.zoom, 1, 'automatic focus on pick');
        if (name === 'guide' && state.deal === 1 && a === 1 && !state.rotated) {
          await press('TurnItem', (s) => s.rotated === 1);
          await photo('return-vertical');
        }
        if (state.rotated !== t) await press('TurnItem', (s) => s.rotated === t);
        if (state.deal === 1 && a <= 2 && a > 0) await photo('grid-' + a);
        await press('PlaceCell', (s) => s.pan.some((r) => r[0] === a) && !s.dragged, b, c);
        assert(
          state.pan.some(([uid, x, y, , rot]) => uid === a && x === b && y === c && rot === t),
          line,
        );
        break;
      case 'Sleight':
        await sleight(state.hand === 'Waiting' ? 'One' : 'Double');
        if (state.hand === 'Double') await photo('double');
        break;
      case 'Bell':
        if ([1, 17, 20].includes(state.deal)) await photo('balanced');
        await press(op, (s) => s.screen !== 'Placement');
        if (state.get('Distract')) await parry();
        if (state.deal === 1) await photo('inspection');
        break;
      case 'Forfeit':
        if (name === 'default' && state.deal === 1) {
          await press('Block', (s) => s.get('Forfeit'), 7302, null, 'forfeit');
          await press('Pause', (s) => s.screen === 'Pause');
          await press('Resume', (s) => s.screen === 'Placement');
          assert(!state.get('Forfeit'), 'resuming must not leave a destructive action armed');
          assert.equal(state.suspicion, 0);
          log('CANCELLED forfeit on pause');
        }
        await press('Block', (s) => s.get('Forfeit'), 7302, null, 'forfeit');
        await press(op, (s) => s.screen !== 'Placement');
        break;
      case 'Detonate':
        await photo('fuse');
        await press(op, (s) => s.screen === 'TrueEnding');
        break;
      case 'Continue':
        await until((s) => s.time > 1250, 'ledger');
        await photo('settlement');
        await press(op, (s) => s.screen !== 'ActSettlement');
        break;
      case 'Search':
        if (state.phase === 'Tidy') await press(op, (s) => s.phase !== 'Tidy');
        if (state.phase === 'SearchResult') {
          await until((s) => s.get('Search'), 'inspector debrief', 130000);
          await photo('search');
          await press(op, (s) => s.phase === 'Open');
        }
        break;
      case 'Loot':
        await until((s) => s.get('Loot', a), 'loot');
        if (state.deal === 1) await photo('reward');
        await press(op, (s) => s.screen === 'Maintenance' && s.phase === 'Open' && !s.get('Loot', a), a);
        break;
      case 'NextDeal':
        assert.equal(state.lack, 0, 'only depart with a complete order');
        if ([1, 17, 18].includes(state.deal)) await photo('shop');
        await press(op, (s, before) => s.deal !== before.deal || s.screen !== 'Maintenance');
        break;
      case 'Buy':
      case 'BuyFence':
        if (state.cycle === 3 && state.deal === 18 && op === 'BuyFence') await photo('last-stock');
        await press(
          op,
          (s, old) => s.cash !== old.cash || s.bag !== old.bag,
          op === 'BuyFence' ? a : null,
          null,
          op === 'Buy' ? args[0] : null,
        );
        break;
      case 'Combine':
        await select(a);
        await press(op, (s, old) => s.bag !== old.bag, a, b);
        break;
      case 'Discard':
      case 'Repair':
        await select(a);
        if (op === 'Discard' && !state.get(op, a))
          await press('Block', (s) => s.get('Discard', a), 7302, a, 'toss');
        await press(op, (s, old) => s.cash !== old.cash || s.bag !== old.bag || !s.get(op, a), a);
        break;
      case 'Stash':
      case 'Unseal':
      case 'Compress':
        // A fast deal 16 can raise the cash offer by 100G. Leave room for
        // the order while keeping a full sack available to weigh on deal 18.
        if (op === 'Stash' && a != null && state.cash <= a) break;
        if (op === 'Unseal') await photo('sealed');
        if (op === 'Stash' && state.get('Block', 7302, 0, 'unstow')) {
          await photo('convert-gold');
          await press('Block', (s, old) => s.get('Stash') && s.cash === old.cash, 7302, 0, 'unstow');
          if (state.cycle === 1 && state.deal === 15) {
            const { cash, bag } = state;
            await photo('confirm-gold');
            assert.equal(state.cash, cash);
            assert.equal(state.bag, bag);
            // A screenshot can take longer than the 3 s prompt. Only re-arm
            // an expired prompt. Never repeat a transfer.
            if (!state.get('Stash') && state.get('Block', 7302, 0, 'unstow')) {
              log('EXPIRED gold prompt while taking a screenshot');
              await press('Block', (s) => s.get('Stash') && s.cash === cash, 7302, 0, 'unstow');
            }
          }
        }
        await press(op, (s, old) => s.cash !== old.cash || s.bag !== old.bag || !s.get(op));
        if (op === 'Unseal' && !state.get(op)) await photo('unsealed');
        break;
      default:
        throw Error('Unknown input ' + line);
    }
  }
  // Use the press surface exposed by the actual player. The bonus is only
  // credited on a successful settlement. The observer cannot change a beat.
  async function sleight(want) {
    const old = await until(
      (s) => s.screen !== 'Countdown' || (s.inGold && s.get('Sleight')),
      'gold window for ' + want,
      240000,
    );
    assert(old.inGold && old.get('Sleight'), 'missed the gold window ' + old.head);
    if (engine === 'chromium' && !phone) {
      trace([old.cycle, old.deal, old.frame, 'Sleight', 'E', old.beat].join(' '));
      inputs++;
      await page.keyboard.press('e', { delay: 45 });
      await until((s) => s.hand !== old.hand || s.screen !== 'Countdown', 'E on the gold window', 120000);
    } else {
      await press('Sleight', (s) => s.hand !== old.hand);
    }
    assert.equal(state.hand, want, 'pressed on step ' + old.beat + ' observed ' + state.head);
    log('POCKET ' + state.head);
  }
  async function coinBook(label) {
    const before = [state.screen, state.deal, state.cash, state.coins, state.seen, state.map, state.focus];
    await press('CoinBook', (s) => s.coinFocus >= 0);
    assert(!state.get('NewRun') && !state.get('Resume') && !state.get('InspectFate'));
    if (state.coinFocus !== 0) await press('PickCoin', (s) => s.coinFocus === 0, 0);
    await photo(label);
    await press('PickCoin', (s) => s.coinFocus === 4, 4);
    if (label === 'coin-book') await photo('devil-coin');
    await press('CloseCoins', (s) => s.coinFocus === -1);
    assert.deepEqual([state.screen, state.deal, state.cash, state.coins, state.seen, state.map, state.focus], before);
  }
  async function parry(counter = false) {
    if (counter) await until((s) => s.perfect || s.guard !== 'Waiting', 'counter window', 300000);
    if (name === 'rush' && engine === 'chromium' && !phone && state.rush === 1) {
      const frame = state.frame;
      trace([state.cycle, state.deal, frame, 'Distract', 'F', state.beat].join(' '));
      inputs++;
      await page.keyboard.press('f', { delay: 45 });
      await until((s) => s.frame > frame && s.guard !== 'Waiting', 'F guard', 120000);
    } else await press('Distract', (s) => s.guard !== 'Waiting');
    assert(['Safe', 'Counter'].includes(state.guard), state.head);
    if (counter) assert.equal(state.guard, 'Counter', 'the highlighted counter must work');
  }

  async function quick() {
    const original = [state.deal, state.cash, state.suspicion, state.bag, state.seen, state.highest];
    await press('Rush', (s) => s.rush === 1);
    let banked = 0, stake = 0;
    for (const [i, lose] of [[1, true], [1, false], [2, false], [3, false], [4, false], [5, true], [5, false]]) {
      await intro();
      assert.equal(state.rush, i);
      assert.equal(state.bank, banked);
      assert.equal(state.pot, stake);
      assert(!state.get('Bell'), 'incomplete setup must be blocked');
      if (i === 1 && lose) {
        await photo('rush-start');
        await press('Assist', (s) => s.pan.length === 3);
        await press('ResetRush', (s) => s.pan.length === 2);
      }
      for (let k = 0; k < 6 && !state.get('Bell'); k++)
        await press('Assist', (s, old) => s.pan.length === old.pan.length + 1);
      assert(state.get('Bell'), 'legal stock must unlock the bell');
      await until((s) => s.zoomMix === 1000, 'close look');
      await photo('rush-ready');
      await press('Bell', (s) => s.screen === 'Countdown');
      assert.equal(state.threat, ['Lift', 'Listen', 'Heel', 'Ember', 'Claw'][i - 1]);
      if (lose) {
        await photo('rush-inspect');
        await until((s) => s.guard === 'Beaten', 'strike', 300000);
        assert.equal(state.lift, i === 1 ? 1 : 0);
        log('STRIKE ' + state.head);
        await photo('rush-breach');
        const cut = i === 1 ? 'Muzzle' : 'Abyss';
        await until((s) => s.fall === cut && s.time >= 720, cut, 400000);
        assert.equal(state.pot, 0);
        assert.equal(state.bank, banked);
        assert(!state.get('Again') && !state.get('Confirm'));
        await photo('rush-' + cut);
        if (i === 5) {
          await until((s) => s.time > 1840, 'abyss pull', 120000);
          await photo('rush-descent');
          if (state.get('SkipFall')) await press('SkipFall', (s) => s.fall === 'None');
        }
        await until((s) => s.get('Again'), 'retry');
        await photo('rush-defeat');
        log('FALL ' + cut + ' ' + state.head);
        await press('Again', (s) => s.screen !== 'CollapseJudge');
        assert.equal(state.multi, 1);
        stake = 0;
        continue;
      }
      await parry(i === 1 || i === 4);
      if (i <= 2) {
        await sleight('One');
        if (i === 2) {
          assert.equal(state.guard, 'Waiting', 'taking gold on double stakes provokes a second look');
          await parry(true);
          log('RETURN ' + state.head);
        }
        await sleight('Double');
      }
      await photo('rush-defense');
      await until((s) => s.screen === 'CollapseJudge' && s.time >= 990, 'payout', 500000);
      assert.equal(state.outcome, 'Success');
      assert.equal(state.fall, 'None');
      assert.equal(state.lift, 0);
      await photo('rush-win');
      log('WIN ' + state.head);
      if (i === 5) {
        assert(state.bank > banked && state.bank === state.best);
        await press('Door', (s) => s.screen === 'Cover');
      } else if (i === 2) {
        banked += state.pot;
        stake = 0;
        await press('Bank', (s) => s.rush === i + 1);
        assert.equal(state.multi, 1);
      } else {
        const before = state.multi;
        stake = state.pot;
        await press('Raise', (s) => s.rush === i + 1);
        assert.equal(state.multi, 2 * before);
      }
    }
    const best = state.best;
    assert(best > 0);
    await reloadCover('rush record reload');
    assert.equal(state.best, best);
    assert.deepEqual([state.deal, state.cash, state.suspicion, state.bag, state.seen, state.highest], original);
    await photo('rush-best');
    log('QUICK BEST ' + best);
  }

  async function ending(expected) {
    await settle();
    await until((s) => s.ending !== 'None' && (s.get('Route') || s.map), 'end card', 160000);
    assert.equal(state.ending, expected);
    if (expected === 'Free') assert.equal(state.card, 'Card', 'the ledger must burn before the result');
    await until((s) => s.map || s.time >= (expected === 'Free' ? 6300 : 2600), 'score', 150000);
    if (state.map) await press('CloseRoute', (s) => !s.map);
    await photo('end-' + expected);
    if (!state.map) await press('Route', (s) => s.map);
    await photo('map-' + expected);
    if (name === 'campaign' && expected === 'Paid' && state.cycle === 1) await coinBook('end-book');
    for (const i of [4, 3, 2, 1]) {
      if (state.focus !== i) await press('InspectFate', (s) => s.focus === i, i);
      if (i === 4) await photo('secret-hint');
    }
    await press('CloseRoute', (s) => !s.map);
    if (state.cycle === 2 && expected === 'Paid') assert.equal(state.inspectors, 2);
    log('REACHED ' + state.head);
  }

  try {
    await page.goto(url, { waitUntil: 'domcontentloaded', timeout: 120000 });
    await until((s) => s.screen === 'Cover', 'opening', 300000);
    if (name === 'rush') await quick();
    else if (name === 'guide') {
      await photo('cover-auto');
      await press('Picture', (s) => s.quality === 1 && s.step === 0);
      await until((s) => s.quality === 1 && s.step === 0 && s.resolution >= 998, 'pinned high quality');
      assert.equal(state.hdr, 1, 'HDR scene unsupported');
      log('HIGH ' + state.head);
      const highSamples = state.samples;
      await photo('cover-high');
      await press('Picture', (s) => s.quality === 2);
      await until((s) => s.resolution < 900, 'power saving');
      log('LOW ' + state.head);
      if (highSamples >= 4 && state.w * state.h * (state.resolution / 1000) ** 2 < 512 * 1024)
        assert(state.samples >= 2, 'a 4x-capable GPU lost anti-aliasing on the small scene target');
      await photo('cover-low');
      await press('Picture', (s) => s.quality === 0);
      await press('Mute', (s) => s.muted);
      await photo('muted');
      await press('Mute', (s) => !s.muted);
      await intro();
      log('TABLE ' + state.head);
      await press('Pause', (s) => s.screen === 'Pause');
      await press('Motion', (s) => s.reduced);
      await press('Captions', (s) => s.captions);
      await photo('pause');
      assert.equal(state.touch, phone ? 1 : 0, 'controls should match the input device');
      await press('Resume', (s) => s.screen === 'Placement');
      for (const step of ['1 2 0 0', '2 1 2 1']) await command('1 Drop ' + step);
      await rearEdit();
      // Ring early as in the opening film. Catch the two-second rewind
      // window before attempting to take a screenshot on a slow device.
      await press('Bell', (s) => s.screen !== 'Placement');
      await until((s) => s.screen === 'CollapseJudge' && s.get('Rewind'), 'first collapse', 300000);
      assert.equal(state.outcome, 'Collapse');
      assert.equal(state.zoom, 0);
      await press('Rewind', (s) => s.phase === 'RewindPlayback' || s.screen === 'Placement');
      await until((s) => s.screen === 'Placement' && s.time >= 350, 'return to the pan', 120000);
      assert.equal(state.rewind, 0);
      assert.equal(state.pan.length, 2);
      await photo('rewound');
      for (const step of ['3 0 0 0', '4 1 0 0']) await command('1 Drop ' + step);
      await photo('exposed');
      await command('1 Drop 5 0 0 0');
      const afterDrop = state.time;
      await until((s) => s.time >= afterDrop + 650 && s.zoomMix === 1000, 'cloth settled on both weights', 120000);
      await photo('concealed');
      const covered = state.pan;
      const xy = rearPoint(1);
      trace([state.cycle, state.deal, state.frame, 'BehindCloth', 2, 'B3', ...xy.map(Math.round)].join(' '));
      if (phone) await page.touchscreen.tap(...xy);
      else await page.mouse.click(...xy, { delay: 36 });
      inputs++;
      await until((s) => s.carrying, 'select behind the cloth', 120000);
      assert.equal(state.dragged, 2, 'cloth hem must not intercept B3');
      await photo('behind-cloth');
      await press('PutBack', (s) => !s.dragged);
      await press('Grab', (s) => s.carrying && s.dragged === 3, 3);
      await photo('under-cloth');
      await press('PutBack', (s) => !s.dragged);
      assert.deepEqual(state.pan, covered, 'cancelling must keep all five pieces in place');
      if (engine === 'chromium') {
        // Compare the same arrangement, including the two rear cells, at each
        // actual graphics setting. Switching quality must leave the pan alone.
        const setup = state.pan;
        await press('PanView', (s) => s.zoom === 0 && s.zoomMix === 0);
        for (const [mode, label] of [[1, 'high-board'], [2, 'low-board'], [0, 'auto-board']]) {
          await press('Pause', (s) => s.screen === 'Pause');
          await press('Picture', (s) => s.quality === mode);
          await press('Resume', (s) => s.screen === 'Placement');
          await photo(label);
          assert.deepEqual(state.pan, setup);
          assert.equal(state.hdr, 1);
          if (mode === 1) assert(state.resolution >= 998);
          log('BOARD ' + label + ' ' + state.head);
        }
        await press('PanView', (s) => s.zoomMix === 1000);
      }
      await command('1 Bell');
      const stopAtOne = !phone && engine === 'chromium';
      const bonus = stopAtOne ? 10 : 30;
      await sleight('One');
      if (!stopAtOne) await sleight('Double');
      await photo('sleight');
      await command('1 Loot 0');
      assert.equal(state.bonus, bonus);
      assert.equal(state.coins, stopAtOne ? 0 : 1);
      assert.equal(state.outcome, 'Success');
      assert.equal(state.suspicion, 0);
      assert.equal(state.cash, 553 + bonus);
      await photo('stock-blocked');
      assert.equal(state.lack, 3);
      assert(!state.get('NextDeal'), 'short order should disable the control');
      if (!phone) {
        for (const key of ['Space', 'Enter']) {
          const frame = state.frame;
          await page.keyboard.press(key);
          await until((s) => s.frame >= frame + 2, 'blocked ' + key, 120000);
          assert.equal(state.screen, 'Maintenance');
          assert.equal(state.deal, 1);
        }
      }
      assert(!state.get('Export'), 'no inaccessible file export in the browser');
      const shop = [state.bag, state.cash, state.suspicion, state.deal];
      await press('Replay', (s) => s.screen === 'Replay' && s.get('CloseReplay'));
      await photo('replay');
      await press('CloseReplay', (s) => s.screen === 'Maintenance' && s.lack === 3);
      assert.deepEqual([state.bag, state.cash, state.suspicion, state.deal], shop, 'replay changed the shop');
      log('CLOSED replay ' + state.head);
      if (engine === 'chromium' && !phone) {
        await until((s) => s.waiting === 1 && s.lack === 3, 'missing gold after the shop deadline', 600000);
        assert.equal(state.screen, 'Maintenance');
        assert.equal(state.deal, 1);
        assert.equal(state.cash, 553 + bonus);
        await photo('stock-wait');
        log('WAITED ' + state.head);
      }
      // Tap the disabled control itself, then refill while its message is still on screen.
      // The first usable frame must not claim that three shells are still missing.
      const disabled = state.blockedNext;
      assert(disabled && !state.get('NextDeal'));
      const x = canvas.x + canvas.width * Number(disabled[5]) / state.w;
      const y = canvas.y + canvas.height * Number(disabled[6]) / state.h;
      for (let attempt = 0; attempt < 3; attempt++) {
        const last = state.frame;
        trace([state.cycle, state.deal, last, 'BlockedNext', Math.round(x), Math.round(y)].join(' '));
        inputs++;
        if (phone) await page.touchscreen.tap(x, y);
        else await page.mouse.click(x, y, { delay: 36 });
        await until((s) => s.frame > last && (s.note?.includes('3개 부족') || s.frame > last + 6), 'shortage prompt', 120000);
        assert(state.blockedNext && !state.get('NextDeal'));
        if (state.note?.includes('3개 부족')) break;
        trace('missed tap BlockedNext');
      }
      assert(state.note?.includes('3개 부족'));
      assert.equal(state.deal, 1);
      assert.equal(state.lack, 3);
      await photo('stock-alert');
      await press('Restock', (s) => s.lack === 0 && s.get('NextDeal'), null, null, 'fake_gold');
      assert(!state.note?.includes('부족'), 'out-of-date shortage after a successful purchase');
      assert.equal(state.cash, 433 + bonus);
      await photo('stock-ready');
      assert.equal(state.screen, 'Maintenance');
      assert.equal(state.deal, 1);
      log('STOCKED ' + state.head);
      await holdNextWrite();
      await command('1 NextDeal');
      await intro();
      const saved = [state.cycle, state.deal, state.cash, state.suspicion, state.bag];
      const ledger = [state.seen, state.highest, state.quality, state.muted, state.coins, state.best];
      assert.equal(state.deal, 2);
      await reloadCover('reload');
      assert.deepEqual([state.seen, state.highest, state.quality, state.muted, state.coins, state.best], ledger);
      assert.deepEqual([state.cycle, state.deal, state.cash, state.suspicion, state.bag], saved);
      assert.equal(state.reduced, 1, 'motion preference');
      assert.equal(state.captions, 1, 'audio captions');
      await photo('restored');
      // Leave a live campaign on the desk, visit a separate table and leave.
      await press('Rush', (s) => s.rush === 1);
      await intro();
      await press('Pause', (s) => s.screen === 'Pause');
      await press('Block', (s) => s.get('Door'), 7301, null, 'newrun');
      await press('Door', (s) => s.screen === 'Cover');
      assert.deepEqual([state.cycle, state.deal, state.cash, state.suspicion, state.bag], saved);
      log('PRESERVED ' + state.head);
      await intro();
      await photo('after-restore');
      assert.equal(state.coins, stopAtOne ? 0 : 1, 'the boss coin must survive a reload');
      await press('Pause', (s) => s.screen === 'Pause');
      await coinBook('coin-book');
      await press('Resume', (s) => s.screen === 'Placement');
      log('COLLECTION ' + state.head);
    } else if (name === 'campaign') {
      // Keep a single save throughout. "Same deal" retries the original seed
      // via the result screen, so the three winning paths need no overrides.
      for (const [plan, outcome, mask] of [['caught', 'Caught', 4], ['default', 'Defaulted', 6]]) {
        for (const line of readPlan(plan)) await command(line);
        await ending(outcome);
        assert.equal(state.seen, mask, 'each ending must add to the same ledger');
        await press('SameSeed', (s) => s.ending === 'None' && s.deal === 1);
      }
      for (let cycle = 1; cycle <= 3; cycle++) {
        if (cycle > 1) {
          assert.equal(state.highest, cycle);
          if (state.next !== cycle) await press('Cycle', (s) => s.next === cycle, cycle);
          await press('NewRun', (s) => s.cycle === cycle && s.deal === 1);
        }
        // The extra money changes the weight of the cash sacks. Use the
        // corresponding legal shopping and placement plan on the first run.
        for (const line of readPlan(cycle === 1 ? 'collector' : 'path' + cycle)) await command(line);
        await ending(cycle === 3 ? 'Free' : 'Paid');
        assert.equal(state.coins, 31, 'five different boss coins persist between runs');
        assert.equal(state.seen, cycle === 3 ? 15 : 7);
      }
      await reloadCover('ledger reload');
      assert.equal(state.coins, 31, 'all five boss coins must survive a reload');
      assert.equal(state.seen, 15, 'all four endings must survive a reload');
      assert.equal(state.highest, 3, 'unlocked cycles must survive a reload');
      assert.equal(state.deal, 1, 'a finished run must not resume inside the last deal');
      await photo('all-endings-persisted');
      log('RELOADED ' + state.head);
    } else {
      assert(['caught', 'default'].includes(name));
      for (const line of readPlan(name)) await command(line);
      await ending(name === 'caught' ? 'Caught' : 'Defaulted');
    }
    assert.equal(miss, 0, 'HUD missing glyphs');
    assert.deepEqual(faults, [], 'player errors');
    assert.equal(warnings, 0, 'a sound was not ready at its first use');
    log('PASS ' + inputs + ' actions, ' + warnings + ' delayed audio warnings');
  } catch (e) {
    trace(state?.line || 'no player frame');
    trace(faults.join('\n'));
    await page
      .screenshot({ path: dir + '/failed.jpg', type: 'jpeg', quality: 94, timeout: 30000 })
      .catch(() => {});
    throw e;
  } finally {
    await context.close();
  }
}

// Rotate an isolated, interrupted load. A centered, overflowing flex column
// can put the title and the upper part of the table above scroll position 0.
async function portrait() {
  const page = await browser.newPage({ ...profile, viewport });
  try {
    await page.route('**/Build/WebGL.loader.js', (request) => request.abort('failed'));
    await page.goto(url);
    await page.locator('#retry').waitFor({ state: 'visible' });
    for (const [width, height] of [[320, 320], [360, 400], [768, 800], [844, 390], [320, 568]]) {
      await page.setViewportSize({ width, height });
      const label = width + 'x' + height;
      const frame = await page.evaluate(async () => {
        await new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done)));
        window.scrollTo(0, 0);
        const rect = (selector) => document.querySelector(selector).getBoundingClientRect();
        const button = rect('#retry');
        const table = rect('#unity-canvas');
        return {
          top: rect('#stage').top,
          title: rect('#cover h1').top,
          retry: document.elementFromPoint(button.x + button.width / 2, button.y + button.height / 2)?.id,
          bottom: button.bottom,
          aspect: table.width / table.height,
        };
      });
      assert(frame.top >= -0.5 && frame.title >= 0, label + ' clipped the start of the table');
      assert.equal(frame.retry, 'retry', label + ' blocked the retry control');
      assert(frame.bottom <= height + 0.5, label + ' clipped the retry control');
      if (width <= height) assert(Math.abs(frame.aspect - 1.6) < 0.01, label + ' distorted the table');
    }
    console.log('PASS portrait rotation and retry');
  } finally {
    await page.close();
  }
}

if (phone && run === 'all') runs.unshift('portrait');
let failures = 0;
try {
  for (const name of runs) {
    try {
      if (name === 'portrait') await portrait();
      else await scenario(name);
    } catch (error) {
      failures++;
      console.error(name, error);
    }
  }
} finally {
  await browser.close();
}
process.exitCode = failures ? 1 : 0;
