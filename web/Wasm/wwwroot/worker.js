// ゲーム本体（.NET）は Web Worker で動かす（#532）。生成とメッシュで画面が固まらないようにする。
// 画面側（main.js）は毎フレーム入力を送り、返事が来るまで次を送らない。ここでは時間を進め、残りの時間でチャンクを作る。
import { dotnet } from './_framework/dotnet.js';

// 1 回の返事までにチャンクを作る時間の上限（ms）。超えてもいま作っている 1 枚は終わらせる
const WorkBudgetMs = 12;

const times = { start: performance.now() };
const { getAssemblyExports, getConfig } = await dotnet.create();
const api = (await getAssemblyExports(getConfig().mainAssemblyName)).SandBox.Web.Exports;
times.runtime = performance.now() - times.start;

const files = await (await fetch('./mods-manifest.json')).json();
await Promise.all(files.map(async f => api.WriteFile(f, new Uint8Array(await (await fetch('./mods/' + f)).arrayBuffer()))));
times.blocks = api.Load();
for (const name of api.ArtNames()) await decodeArt(name);

let last = performance.now(), sentAnimated = new Uint8Array(0);
const sameBytes = (a, b) => a.length === b.length && a.every((v, i) => v === b[i]);
// 保存は IndexedDB の 1 つの箱に「相対パス → 中身」で置く。1 回の保存は 1 つのトランザクションで書く
let db = null, writing = Promise.resolve(), editedAt = 0, canSave = true, started = false;
// ブロックを触ってからすぐ書くまでの時間（ドアのように次のティックで変わるものも入る）
const EditSaveDelayMs = 1000;
const request = r => new Promise((resolve, reject) => { r.onsuccess = () => resolve(r.result); r.onerror = () => reject(r.error); });

async function openSave(fresh) {
  // 2 つのタブが同じ保存に書くと混ざるので、後から開いた方は保存しない
  // 読み直した直後は前のページのロックが外れるまで少しかかるので、3 秒まで待つ
  canSave = await new Promise(resolve => navigator.locks.request('sbx-world', { signal: AbortSignal.timeout(3000) },
    () => { resolve(true); return new Promise(() => {}); }).catch(() => resolve(false)));
  const open = indexedDB.open('sbx-world', 1);
  open.onupgradeneeded = () => open.result.createObjectStore('files');
  db = await request(open);
  if (fresh && canSave) await request(db.transaction('files', 'readwrite').objectStore('files').clear());
  const store = db.transaction('files').objectStore('files');
  const [paths, contents] = await Promise.all([request(store.getAllKeys()), request(store.getAll())]);
  paths.forEach((path, i) => api.RestoreSave(path, contents[i]));
  return paths.length;
}

// mode は Exports.Save と同じ
function save(mode) {
  if (!started || !db || !canSave) return;
  const changed = api.Save(mode);
  if (changed.length === 0) return;
  // 中身はここで読み切る（次のフレームの書き込みと混ざらないように）
  const files = changed.map(path => [path, api.ReadSave(path)]);
  api.CommitSave();
  writing = writing.then(() => new Promise(resolve => {
    const tx = db.transaction('files', 'readwrite'), store = tx.objectStore('files');
    for (const [path, data] of files) store.put(data, path);
    tx.oncomplete = () => { postMessage({ type: 'saved', files: files.length }); resolve(); };
    tx.onabort = () => { postMessage({ type: 'save-failed', error: String(tx.error) }); resolve(); };
  }));
}

// 本体の例外は、内容を画面に出して止める
const report = x => { console.error(x && (x.stack || x)); postMessage({ type: 'error', error: String(x) }); };
onmessage = e => handle(e.data).catch(report);
async function handle(m) {
  if (m.type === 'start') {
    let files = 0, error = null;
    try { files = await openSave(m.fresh); } catch (x) { error = String(x); canSave = false; }
    api.Start(m.radius);
    started = true;
    times.ready = performance.now() - times.start;
    last = performance.now();
    const hotbar = api.HotbarNames().map((name, i) => ({ name, icon: api.HotbarIcon(i) }));
    postMessage({ type: 'started', hotbar, files, notice: error ? '保存を使えない: ' + error : canSave ? '' : '別のタブで開いているので、このタブは保存しない' });
  } else if (m.type === 'save') save(2);
  else if (m.type === 'frame') {
    // 保存を読んでいる間はまだ始まっていない（返事だけして、次の入力を待つ）
    if (started) frame(m);
    else postMessage({ type: 'waiting' });
  }
}
const atlas = api.Atlas();
postMessage({ type: 'ready', atlas, times }, [atlas.buffer]);

async function decodeArt(name) {
  const bitmap = await createImageBitmap(await (await fetch('./mods/' + api.ArtPath(name))).blob(), { premultiplyAlpha: 'none', colorSpaceConversion: 'none' });
  const ctx = new OffscreenCanvas(bitmap.width, bitmap.height).getContext('2d');
  ctx.drawImage(bitmap, 0, 0);
  api.AddArt(name, new Uint8Array(ctx.getImageData(0, 0, bitmap.width, bitmap.height).data.buffer), bitmap.width);
}

function frame(m) {
  if (!editedAt && m.actions.some(a => a.type === 'click' || a.type === 'undo')) editedAt = performance.now();
  const now = performance.now();
  // 上限は PlayerMotion がまとめて進める時間（0.5 秒）
  const dt = Math.max(0, Math.min((now - last) / 1000, 0.5)); last = now;
  for (const key of m.presses) api.Press(key);
  for (const a of m.actions) {
    if (a.type === 'click') api.Click(a.place, m.yaw, m.pitch);
    else if (a.type === 'pick') api.Pick(m.yaw, m.pitch);
    else if (a.type === 'digit') api.Digit(a.digit, a.keypad, a.ctrl, a.meta, a.shift, a.alt);
    else if (a.type === 'cycle') api.Cycle(a.delta);
    else if (a.type === 'undo') api.Undo(a.redo);
  }
  // ポーズ中は時間を進めない（チャンクの生成は続ける）
  const [x, y, z, flying] = api.Step(m.paused ? 0 : dt, m.yaw, m.keys);
  const meshes = [], transfer = [];
  let pending = true;
  do {
    const r = api.Work();
    if (r === 0) { pending = false; break; }
    if (r === 2) {
      const [cx, cz] = api.MeshChunk();
      const vertices = api.Vertices(), indices = new Uint32Array(api.Indices());
      meshes.push({ key: cx + ',' + cz, vertices, indices });
      transfer.push(vertices.buffer, indices.buffer);
    }
  } while (performance.now() - now < WorkBudgetMs);
  if (editedAt && performance.now() - editedAt >= EditSaveDelayMs) { editedAt = 0; save(1); }
  else save(0);
  const drops = api.TakeDropped(), dropped = [];
  for (let i = 0; i < drops.length; i += 2) dropped.push(drops[i] + ',' + drops[i + 1]);
  // 動くブロックは、形が変わったときだけ送る
  let animated = null;
  const vertices = api.AnimatedVertices();
  if (!sameBytes(vertices, sentAnimated)) {
    sentAnimated = vertices;
    animated = { vertices: vertices.slice(), indices: new Uint32Array(api.AnimatedIndices()) };
    transfer.push(animated.vertices.buffer, animated.indices.buffer);
  }
  postMessage({ type: 'state', position: [x, y, z], flying: !!flying, meshes, dropped, pending, animated,
    stats: api.StatLine(), slot: api.SelectedSlot(), messages: api.TakeMessages() }, transfer);
}
