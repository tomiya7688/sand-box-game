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
onmessage = e => {
  const m = e.data;
  if (m.type === 'start') {
    api.Start(m.radius);
    times.ready = performance.now() - times.start;
    last = performance.now();
    const hotbar = api.HotbarNames().map((name, i) => ({ name, icon: api.HotbarIcon(i) }));
    postMessage({ type: 'started', hotbar });
  } else if (m.type === 'frame') frame(m);
};
const atlas = api.Atlas();
postMessage({ type: 'ready', atlas, times }, [atlas.buffer]);

async function decodeArt(name) {
  const bitmap = await createImageBitmap(await (await fetch('./mods/' + api.ArtPath(name))).blob(), { premultiplyAlpha: 'none', colorSpaceConversion: 'none' });
  const ctx = new OffscreenCanvas(bitmap.width, bitmap.height).getContext('2d');
  ctx.drawImage(bitmap, 0, 0);
  api.AddArt(name, new Uint8Array(ctx.getImageData(0, 0, bitmap.width, bitmap.height).data.buffer), bitmap.width);
}

function frame(m) {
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
