import assert from 'node:assert/strict';
import { randomInt, randomUUID } from 'node:crypto';
import { setImmediate } from 'node:timers/promises';
import { test } from 'node:test';
import { JSDOM } from 'jsdom';
import {
  ATTEMPTING_STATES,
  CONNECTED_STATE,
  FIRST_GAP,
  LONGEST_GAP,
  NOTICE_ID,
  RECONNECT_ID,
  RELOADS_KEY,
  REQUEST_OPTIONS,
  STATE_EVENT,
  browser,
  connect,
} from '../wwwroot/connection.js';

const [droppedState, retryingState] = ATTEMPTING_STATES;
const reloadsAtLongestGap = Math.ceil(LONGEST_GAP / FIRST_GAP);

const reached = async () => ({ ok: true });
const refused = async () => ({ ok: false });
const unreachable = async () => {
  throw new TypeError(randomUUID());
};

function open({ ask = reached, query = {}, stored = {}, key = randomUUID(), early } = {}) {
  const address = new URL(`https://${randomUUID()}.test/`);
  address.search = new URLSearchParams(query);
  const { window } = new JSDOM(
    `<div id="${RECONNECT_ID}"></div><p id="${NOTICE_ID}"></p><form><textarea data-unsent-key="${key}"></textarea><input><button></button><a href="#top"></a></form>`,
    { url: address.href },
  );
  const { document, sessionStorage, CustomEvent, Event } = window;
  const page = { window, pauses: [], resume: [], reloads: [], started: [] };
  Object.entries(stored).forEach(([name, value]) => sessionStorage.setItem(name, value));
  page.box = document.querySelector('textarea');
  page.box.value = early ?? page.box.value;
  page.otherBox = document.querySelector('input');
  page.button = document.querySelector('button');
  page.link = document.querySelector('a');
  page.form = document.querySelector('form');
  page.kept = (name = key) => sessionStorage.getItem(name);
  page.goLive = () => document.getElementById(NOTICE_ID).remove();
  page.report = (state) => document.getElementById(RECONNECT_ID).dispatchEvent(new CustomEvent(STATE_EVENT, { detail: { state } }));
  page.type = (box = page.box) => {
    const text = randomUUID();
    box.value = text;
    box.dispatchEvent(new Event('input', { bubbles: true }));
    return text;
  };
  page.next = async () => {
    page.resume.shift()();
    await setImmediate();
  };
  connect({
    window,
    ask,
    blazor: { start: (options) => page.started.push(options) },
    reload: () => page.reloads.push(window.location.href),
    wait: (milliseconds) => {
      page.pauses.push(milliseconds);
      return new Promise((resolve) => page.resume.push(resolve));
    },
  });
  return page;
}

function deliver(page, element, event) {
  const heard = [];
  page.window.document.addEventListener(event.type, (received) => heard.push(received));
  element.dispatchEvent(event);
  return { isHeard: heard.length > 0, isPrevented: event.defaultPrevented };
}

function click(page, element) {
  const { Event } = page.window;
  return deliver(page, element, new Event('click', { bubbles: true, cancelable: true }));
}

function submit(page) {
  const { Event } = page.window;
  return deliver(page, page.form, new Event('submit', { bubbles: true, cancelable: true }));
}

const clickOnAButton = (page) => click(page, page.button);

test('the page connects and never stops trying after a drop', () => {
  const [options] = open().started;

  assert.equal(options.circuit.reconnectionOptions.maxRetries, Number.MAX_SAFE_INTEGER);
});

test('text typed before the page is live is kept in the tab', () => {
  const page = open();

  const text = page.type();

  assert.equal(page.kept(), text);
});

test('text typed while live leaves no copy in the tab', () => {
  const page = open();
  page.type();
  page.goLive();

  page.type();

  assert.equal(page.kept(), null);
});

test('a box with no key is not kept', () => {
  const page = open();

  page.type(page.otherBox);

  assert.equal(page.window.sessionStorage.length, 0);
});

test('text typed during a drop is heard once the connection is back, and stays kept', () => {
  const page = open();
  page.goLive();
  page.report(droppedState);
  const text = page.type();
  const heard = [];
  page.window.document.addEventListener('input', ({ target }) => heard.push(target.value));

  page.report(CONNECTED_STATE);

  assert.deepEqual(heard, [text]);
  assert.equal(page.kept(), text);
});

test('kept text is back in its box after a reload', () => {
  const key = randomUUID();
  const text = randomUUID();

  const page = open({ key, stored: { [key]: text } });

  assert.equal(page.box.value, text);
});

test('text typed before the script has loaded is kept, over what was kept before', () => {
  const key = randomUUID();
  const early = randomUUID();

  const page = open({ key, early, stored: { [key]: randomUUID() } });

  assert.equal(page.box.value, early);
  assert.equal(page.kept(), early);
});

test('text that was sent is forgotten and leaves the address', () => {
  const sent = randomUUID();
  const outcome = randomUUID();

  const page = open({ query: { sent, outcome }, stored: { [sent]: randomUUID() } });

  assert.equal(page.kept(sent), null);
  assert.equal(page.window.location.search, `?outcome=${outcome}`);
});

for (const [name, act] of Object.entries({ clickOnAButton, submit })) {
  test(`a ${name} during a drop is held back`, () => {
    const page = open();
    page.report(retryingState);

    assert.deepEqual(act(page), { isHeard: false, isPrevented: true });
  });

  test(`a ${name} after a drop goes through`, () => {
    const page = open();
    page.report(droppedState);
    page.report(CONNECTED_STATE);

    assert.deepEqual(act(page), { isHeard: true, isPrevented: false });
  });
}

test('a form sent twice before the page is live is sent once', () => {
  const page = open();

  const first = submit(page);
  const second = submit(page);

  assert.deepEqual([first.isPrevented, second.isPrevented], [false, true]);
});

test('a form sent twice while live reaches the page both times', () => {
  const page = open();
  page.goLive();

  const first = submit(page);
  const second = submit(page);

  assert.deepEqual([first.isPrevented, second.isPrevented], [false, false]);
});

test('a link followed during a drop is left to the browser', () => {
  const page = open();
  page.report(droppedState);

  assert.deepEqual(click(page, page.link), { isHeard: false, isPrevented: false });
});

test('a click beside the controls during a drop goes through', () => {
  const page = open();
  page.report(droppedState);

  assert.deepEqual(click(page, page.box), { isHeard: true, isPrevented: false });
});

test('a page that never connects reloads once the server answers, and counts it', async () => {
  const reloads = randomInt(reloadsAtLongestGap);
  const page = open({ stored: { [RELOADS_KEY]: String(reloads) } });

  await page.next();

  assert.equal(page.reloads.length, 1);
  assert.equal(page.kept(RELOADS_KEY), String(reloads + 1));
});

test('a live page is not reloaded, and its count starts again', async () => {
  const page = open({ stored: { [RELOADS_KEY]: String(randomInt(reloadsAtLongestGap)) } });
  page.goLive();

  await page.next();

  assert.deepEqual(page.reloads, []);
  assert.equal(page.kept(RELOADS_KEY), null);
});

for (const [name, ask] of Object.entries({ refused, unreachable })) {
  test(`a server that is ${name} is asked again after a longer gap`, async () => {
    const page = open({ ask });

    await page.next();

    assert.deepEqual(page.reloads, []);
    assert.ok(page.pauses[1] > page.pauses[0]);
  });
}

test('a page being written in is not reloaded until the writing stops', async () => {
  const page = open();
  page.type();

  await page.next();
  const whileWriting = [...page.reloads];
  await page.next();

  assert.deepEqual(whileWriting, []);
  assert.equal(page.reloads.length, 1);
});

test('the gap between reloads grows to a limit', () => {
  const laterReloads = reloadsAtLongestGap + randomInt(reloadsAtLongestGap);

  const [first] = open().pauses;
  const [longest] = open({ stored: { [RELOADS_KEY]: String(reloadsAtLongestGap) } }).pauses;
  const [later] = open({ stored: { [RELOADS_KEY]: String(laterReloads) } }).pauses;

  assert.deepEqual([first, longest, later], [FIRST_GAP, LONGEST_GAP, LONGEST_GAP]);
});

test('a page the server no longer knows reloads at once', async () => {
  const page = open();
  page.goLive();
  await page.next();

  page.report(randomUUID());
  const [, pause] = page.pauses;
  await page.next();

  assert.equal(pause, 0);
  assert.equal(page.reloads.length, 1);
});

test('a page given up on again right after a reload waits first', () => {
  const page = open({ stored: { [RELOADS_KEY]: String(reloadsAtLongestGap) } });

  page.report(randomUUID());

  assert.ok(page.pauses[1] > 0);
});

test('the browser supplies the connection, the request, the timer and the reload', async () => {
  const calls = [];
  const path = randomUUID();
  const answer = randomUUID();
  const window = {
    Blazor: randomUUID(),
    fetch: (asked, options) => {
      calls.push([asked, options]);
      return answer;
    },
    setTimeout: (done, milliseconds) => {
      calls.push(milliseconds);
      done();
    },
    location: { reload: () => calls.push(answer) },
  };
  const pause = randomInt(LONGEST_GAP);

  const supplied = browser(window);
  const response = supplied.ask(path);
  await supplied.wait(pause);
  supplied.reload();

  assert.equal(supplied.blazor, window.Blazor);
  assert.equal(response, answer);
  assert.deepEqual(calls, [[path, REQUEST_OPTIONS], pause, answer]);
});
