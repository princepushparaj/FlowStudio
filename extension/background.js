importScripts('config.js');

const post = (path, body) => fetch(CONFIG.url + path, {
  method: 'POST', headers: { 'X-Token': CONFIG.token }, body: JSON.stringify(body ?? {})
});
const sleep = ms => new Promise(r => setTimeout(r, ms));
let stem = null, onDownload = null;

// Name the file after its timeline position.
chrome.downloads.onDeterminingFilename.addListener((item, suggest) => {
  if (!stem) return suggest();
  const ext = item.filename.split('.').pop();
  suggest({ filename: `FlowStudio/${stem}.${ext}`, conflictAction: 'uniquify' });
});
chrome.downloads.onChanged.addListener(async delta => {
  if (!onDownload || delta.state?.current !== 'complete') return;
  const [item] = await chrome.downloads.search({ id: delta.id });
  if (item.filename.includes(stem)) onDownload(item.filename);
});

async function withDebugger(tabId, action) {
  const target = { tabId };
  await chrome.debugger.attach(target, '1.3');
  try { await action((m, p) => chrome.debugger.sendCommand(target, m, p)); }
  finally { await chrome.debugger.detach(target); }
}

const handlers = {
  async next() {
    try {
      const r = await post('/next');
      if (r.status === 200) return await r.json();
      if (r.status !== 204) await sleep(5000);
    } catch { await sleep(5000); }   // app not running
    return null;
  },
  result: async m => { await post('/result', m.result); stem = null; },
  type: (m, tabId) => withDebugger(tabId, async send => {
    await send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'a', code: 'KeyA', modifiers: 2, commands: ['selectAll'] });
    await send('Input.insertText', { text: m.text });
  }),
  click: (m, tabId) => withDebugger(tabId, async send => {
    const at = { x: m.x, y: m.y, button: 'left', clickCount: 1 };
    await send('Input.dispatchMouseEvent', { type: 'mousePressed', ...at });
    await send('Input.dispatchMouseEvent', { type: 'mouseReleased', ...at });
  }),
  expectDownload: async m => { stem = m.stem; },
  awaitDownload: () => new Promise(resolve => {
    const timer = setTimeout(() => resolve(null), 25000);
    onDownload = path => { clearTimeout(timer); onDownload = null; resolve(path); };
  })
};

chrome.runtime.onMessage.addListener((message, sender, reply) => {
  handlers[message.type](message, sender.tab.id)
    .then(value => reply({ value }), e => reply({ error: e.message }));
  return true;
});
