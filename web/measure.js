// 使い方: NODE_PATH=$(npm root -g) node web/measure.js <wwwroot> [スクリーンショットの出力先]
// 静的配信して Chromium で開き、読み込みサイズ・起動時間・チャンクの時間を JSON で出す。
const http = require('http'), fs = require('fs'), path = require('path'), zlib = require('zlib');
const { chromium } = require('playwright');
const root = path.resolve(process.argv[2]), shots = process.argv[3];
const types = { '.js': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json', '.html': 'text/html', '.png': 'image/png' };
let sent = { raw: 0, gzip: 0, br: 0, files: 0 };
const server = http.createServer((req, res) => {
  const file = path.join(root, decodeURIComponent(new URL(req.url, 'http://x').pathname).replace(/\/$/, '/index.html'));
  if (!file.startsWith(root) || !fs.existsSync(file)) { res.writeHead(404); return res.end(); }
  const body = fs.readFileSync(file);
  sent.raw += body.length; sent.files++;
  sent.gzip += zlib.gzipSync(body).length;
  sent.br += zlib.brotliCompressSync(body, { params: { [zlib.constants.BROTLI_PARAM_QUALITY]: 9 } }).length;
  res.writeHead(200, { 'content-type': types[path.extname(file)] || 'application/octet-stream' });
  res.end(body);
});
server.listen(0, '127.0.0.1', async () => {
  const url = `http://127.0.0.1:${server.address().port}/`;
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
  page.on('pageerror', e => console.error('pageerror', e.message));
  page.on('console', m => { if (m.type() === 'error') console.error('console', m.text()); });
  const ready = async q => { await page.goto(url + q); await page.waitForFunction(() => window.sbx && window.sbx.done, null, { timeout: 180000 }); };

  await ready('?bench');
  const result = { download: { ...sent }, times: await page.evaluate(() => window.sbx.times), bench: [] };
  result.save = await page.evaluate(() => window.sbx.api.SaveRoundTrip());
  for (let i = 0; i < 2; i++) result.bench.push(JSON.parse(await page.evaluate(() => window.sbx.api.Bench(3, 8))));

  if (shots) {
    fs.mkdirSync(shots, { recursive: true });
    await ready('');
    await page.waitForFunction(() => window.sbx.frames > 20, null, { timeout: 120000 });
    result.render = await page.evaluate(() => ({ ...window.sbx.times, position: window.sbx.position }));
    await page.screenshot({ path: path.join(shots, 'start.png') });
    for (const key of ['KeyW', 'Space']) await page.keyboard.down(key);
    await page.waitForTimeout(3000);
    for (const key of ['KeyW', 'Space']) await page.keyboard.up(key);
    await page.waitForTimeout(1000);
    result.render.after = await page.evaluate(() => window.sbx.position);
    await page.screenshot({ path: path.join(shots, 'walked.png') });
  }
  console.log(JSON.stringify(result));
  await browser.close(); server.close();
});
