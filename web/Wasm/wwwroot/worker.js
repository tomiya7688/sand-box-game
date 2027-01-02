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

let last = performance.now();
onmessage = e => {
  const m = e.data;
  if (m.type === 'start') {
    api.Start(m.radius);
    times.ready = performance.now() - times.start;
    last = performance.now();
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
  if (m.interact) api.InteractLooked(m.yaw, m.pitch);
  const [x, y, z, flying] = api.Step(dt, m.yaw, m.keys);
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
  postMessage({ type: 'state', position: [x, y, z], flying: !!flying, meshes, dropped, pending }, transfer);
}
