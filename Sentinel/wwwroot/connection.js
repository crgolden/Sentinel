export const NOTICE_ID = 'connection-notice';
export const RECONNECT_ID = 'components-reconnect-modal';
export const STATE_EVENT = 'components-reconnect-state-changed';
export const ATTEMPTING_STATES = ['show', 'retrying'];
export const CONNECTED_STATE = 'hide';
export const RELOADS_KEY = 'sentinel-reloads';
export const FIRST_GAP = 10_000;
export const LONGEST_GAP = 60_000;
export const REQUEST_OPTIONS = { cache: 'no-store' };
const GAP_GROWTH = 2;
const SENT_PARAMETER = 'sent';
const PING_PATH = 'ping';
const KEPT_BOXES = '[data-unsent-key]';
const CONTROLS = 'a, button';
const LINK = 'a';
const INPUT_EVENT = 'input';
const SUBMIT_EVENT = 'submit';

const gap = (attempt) => Math.min(FIRST_GAP * GAP_GROWTH ** attempt, LONGEST_GAP);

export const browser = (window) => ({
  window,
  blazor: window.Blazor,
  ask: (path) => window.fetch(path, REQUEST_OPTIONS),
  wait: (milliseconds) => new Promise((resolve) => window.setTimeout(resolve, milliseconds)),
  reload: () => window.location.reload(),
});

export function connect({ window, blazor, ask, wait, reload }) {
  const { document, sessionStorage, history, location } = window;
  const root = document.documentElement;
  const unheard = new Set();
  const submitted = new Set();
  let isReplaying = false;
  let isWriting = false;

  const isDropped = () => root.dataset.dropped !== undefined;
  const isLive = () => !isDropped() && document.getElementById(NOTICE_ID) === null;

  const keep = ({ target }) => {
    const key = target.dataset.unsentKey;
    if (isReplaying || key === undefined) {
      return;
    }

    if (isLive()) {
      sessionStorage.removeItem(key);
      return;
    }

    sessionStorage.setItem(key, target.value);
    unheard.add(target);
    isWriting = true;
  };

  const replay = () => {
    isReplaying = true;
    for (const box of unheard) {
      box.dispatchEvent(new window.Event(INPUT_EVENT, { bubbles: true }));
    }

    isReplaying = false;
    unheard.clear();
  };

  const hold = (event) => {
    const control = event.type === SUBMIT_EVENT ? event.target : event.target.closest(CONTROLS);
    if (!isDropped() || control === null) {
      return;
    }

    event.stopImmediatePropagation();
    if (!control.matches(LINK)) {
      event.preventDefault();
    }
  };

  const sendOnce = (event) => {
    if (isLive()) {
      return;
    }

    if (submitted.has(event.target)) {
      event.preventDefault();
    }

    submitted.add(event.target);
  };

  const isReachable = async () => {
    try {
      return (await ask(PING_PATH)).ok;
    } catch {
      return false;
    }
  };

  const recover = async (attempt, pause) => {
    await wait(pause);
    if (isLive()) {
      sessionStorage.removeItem(RELOADS_KEY);
      return;
    }

    const wasWriting = isWriting;
    isWriting = false;
    if (wasWriting || !(await isReachable())) {
      await recover(attempt + 1, gap(attempt + 1));
      return;
    }

    sessionStorage.setItem(RELOADS_KEY, String(attempt + 1));
    reload();
  };

  const forgetSent = () => {
    const address = new URL(location.href);
    const sent = address.searchParams.get(SENT_PARAMETER);
    if (sent === null) {
      return;
    }

    sessionStorage.removeItem(sent);
    address.searchParams.delete(SENT_PARAMETER);
    history.replaceState(history.state, null, address);
  };

  const takeOver = () => {
    for (const box of document.querySelectorAll(KEPT_BOXES)) {
      if (box.value === box.defaultValue) {
        box.value = sessionStorage.getItem(box.dataset.unsentKey) ?? box.value;
      } else {
        keep({ target: box });
      }
    }
  };

  const reloads = Number(sessionStorage.getItem(RELOADS_KEY));

  forgetSent();
  takeOver();
  window.addEventListener(INPUT_EVENT, keep, true);
  window.addEventListener('click', hold, true);
  window.addEventListener(SUBMIT_EVENT, hold, true);
  window.addEventListener(SUBMIT_EVENT, sendOnce, true);
  document.getElementById(RECONNECT_ID).addEventListener(STATE_EVENT, ({ detail: { state } }) => {
    if (state === CONNECTED_STATE) {
      delete root.dataset.dropped;
      replay();
      return;
    }

    root.dataset.dropped = state;
    if (!ATTEMPTING_STATES.includes(state)) {
      void recover(reloads, reloads === 0 ? 0 : gap(reloads));
    }
  });
  blazor.start({ circuit: { reconnectionOptions: { maxRetries: Number.MAX_SAFE_INTEGER } } });
  void recover(reloads, gap(reloads));
}

if (globalThis.Blazor !== undefined) {
  connect(browser(globalThis));
}
