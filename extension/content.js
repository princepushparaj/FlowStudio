const call = async (type, data = {}) => {
  const r = await chrome.runtime.sendMessage({ type, ...data });
  if (r.error) throw new Error(r.error);
  return r.value;
};
const all = s => [...document.querySelectorAll(s)];
const sleep = ms => new Promise(r => setTimeout(r, ms));

function waitFor(test, ms) {
  return new Promise((resolve, reject) => {
    const check = () => { const v = test(); if (v) { stop(); resolve(v); } };
    const observer = new MutationObserver(check);
    const timer = setTimeout(() => { stop(); reject(new Error('Timed out waiting for the page')); }, ms);
    const stop = () => { observer.disconnect(); clearTimeout(timer); };
    observer.observe(document.body, { childList: true, subtree: true, attributes: true });
    check();
  });
}

async function click(selector) {
  const el = await waitFor(() => document.querySelector(selector), 30000);
  el.scrollIntoView({ block: 'center' });
  const r = el.getBoundingClientRect();
  if (!r.width) throw new Error(`Not visible: ${selector}`);
  await call('click', { x: r.x + r.width / 2, y: r.y + r.height / 2 });
}

const blocked = () => /unusual activity/i.test(document.body.innerText);

async function run(job) {
  const s = job.selectors;
  const result = { id: job.id, ok: false, submitted: false, blocked: false };
  try {
    if (blocked()) throw new Error('Flow reported unusual activity');
    await click(job.type === 'Image' ? s.imageMode : s.videoMode);
    await sleep(5000);   // let existing results render
    const before = all(s.downloadButton).length;

    await click(s.promptBox);
    await call('type', { text: job.prompt });
    result.submitted = true;   // credits may be spent from here
    await click(s.generateButton);
    await waitFor(() => blocked() || all(s.downloadButton).length > before, 600000);
    if (blocked()) throw new Error('Flow reported unusual activity');

    await call('expectDownload', { stem: job.stem });
    const download = call('awaitDownload');
    all(s.downloadButton)[0].click();   // assumes newest first
    if (s.downloadOption) await click(s.downloadOption);
    result.path = await download;
    result.ok = !!result.path;
  } catch (e) {
    result.error = e.message;
    result.blocked = blocked();
  }
  await call('result', { result });
}

(async () => {
  for (;;) {
    try {
      const job = await call('next');
      if (job) await run(job);
    } catch (e) {
      if (!chrome.runtime?.id) return;   // extension was reloaded
      console.warn('Flow Studio:', e.message);
      await sleep(5000);
    }
  }
})();
