// #532 の試作。?bench なら計測だけ、無ければ地形を描いて歩く（WASD・Space（2 回で飛行）・Shift（しゃがみ）・Ctrl（走り）、矢印で視点、E で見ているドアの開閉）。
import { dotnet } from './_framework/dotnet.js';

const log = document.getElementById('log');
const times = { start: performance.now() };
const { getAssemblyExports, getConfig } = await dotnet.create();
const api = (await getAssemblyExports(getConfig().mainAssemblyName)).SandBox.Web.Exports;
times.runtime = performance.now() - times.start;

const files = await (await fetch('./mods-manifest.json')).json();
await Promise.all(files.map(async f => api.WriteFile(f, new Uint8Array(await (await fetch('./mods/' + f)).arrayBuffer()))));
times.modsFetched = performance.now() - times.start;
times.blocks = api.Load();
times.ready = performance.now() - times.start;

window.sbx = { api, times };
const query = new URLSearchParams(location.search);
if (query.has('bench')) {
  log.textContent = 'ready';
} else {
  await play();
}
window.sbx.done = true;

async function decodeArt(name) {
  const bitmap = await createImageBitmap(await (await fetch('./mods/' + api.ArtPath(name))).blob(), { premultiplyAlpha: 'none', colorSpaceConversion: 'none' });
  const ctx = new OffscreenCanvas(bitmap.width, bitmap.height).getContext('2d');
  ctx.drawImage(bitmap, 0, 0);
  api.AddArt(name, new Uint8Array(ctx.getImageData(0, 0, bitmap.width, bitmap.height).data.buffer), bitmap.width);
}

async function play() {
  for (const name of api.ArtNames()) await decodeArt(name);
  const canvas = document.getElementById('c');
  canvas.width = innerWidth; canvas.height = innerHeight;
  const gl = canvas.getContext('webgl2', { preserveDrawingBuffer: true });
  const program = gl.createProgram();
  for (const [type, src] of [[gl.VERTEX_SHADER, `#version 300 es
    layout(location=0) in vec3 p; layout(location=1) in vec3 c; layout(location=2) in vec2 uv; layout(location=3) in vec3 n;
    uniform mat4 m; uniform vec3 eye; out vec3 vc; out vec2 vuv; out float fog;
    void main(){ gl_Position = m*vec4(p,1.); vuv = uv; vc = c*(0.65+0.35*max(dot(n,normalize(vec3(.4,1.,.25))),0.));
      fog = clamp((distance(p,eye)-40.)/40.,0.,1.); }`],
  [gl.FRAGMENT_SHADER, `#version 300 es
    precision mediump float; in vec3 vc; in vec2 vuv; in float fog; uniform sampler2D atlas; out vec4 o;
    void main(){ vec4 t = vuv.x < 0. ? vec4(1.) : texture(atlas,vuv); if(t.a<0.5) discard;
      o = vec4(mix(t.rgb*vc, vec3(.62,.75,.9), fog), 1.); }`]]) {
    const s = gl.createShader(type);
    gl.shaderSource(s, src); gl.compileShader(s);
    if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(s));
    gl.attachShader(program, s);
  }
  gl.linkProgram(program); gl.useProgram(program);
  gl.bindTexture(gl.TEXTURE_2D, gl.createTexture());
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 256, 256, 0, gl.RGBA, gl.UNSIGNED_BYTE, api.Atlas());
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);

  let t = performance.now();
  const count = api.BuildWorld(3);
  times.buildWorldMs = performance.now() - t;
  t = performance.now();
  const meshes = [];
  for (let i = 0; i < count; i++) {
    const vao = gl.createVertexArray(); gl.bindVertexArray(vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
    gl.bufferData(gl.ARRAY_BUFFER, api.Vertices(i), gl.STATIC_DRAW);
    [[3, 0], [3, 12], [2, 24], [3, 32]].forEach(([size, off], a) => {
      gl.enableVertexAttribArray(a); gl.vertexAttribPointer(a, size, gl.FLOAT, false, 44, off);
    });
    const indices = new Uint32Array(api.Indices(i));
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer());
    gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, indices, gl.STATIC_DRAW);
    meshes.push({ vao, n: indices.length });
  }
  times.uploadMs = performance.now() - t;

  const keys = {};
  // 押した瞬間は別に伝える（短い押下のジャンプと、2 回押しの飛行切り替え・走り）。番号は MoveKey の順
  const moveKeys = { KeyW: 0, KeyS: 1, KeyA: 2, KeyD: 3, Space: 4, ShiftLeft: 5, ShiftRight: 5, ControlLeft: 6, ControlRight: 6 };
  addEventListener('keydown', e => {
    if (e.code in moveKeys) { e.preventDefault(); if (!e.repeat) api.Press(moveKeys[e.code]); }
    // E は見ているブロックの操作（ドアの開閉など）。Godot 版の右クリックに当たる（#534）
    if (e.code === 'KeyE' && !e.repeat) api.InteractLooked(yaw, pitch);
    keys[e.code] = true;
  });
  addEventListener('keyup', e => keys[e.code] = false);
  // フォーカスを外すと離しが届かないので、全部離した扱いにする（Godot 版と同じ、#136）
  addEventListener('blur', () => { for (const k in keys) keys[k] = false; });
  let yaw = 0.6, pitch = -0.25, last = performance.now(), frames = 0;
  gl.enable(gl.DEPTH_TEST);
  const uM = gl.getUniformLocation(program, 'm'), uEye = gl.getUniformLocation(program, 'eye');
  function frame(now) {
    // 重い同期処理の直後の rAF は now が last より前になるので、負の dt を 0 にする
    // 上限は Godot の _Process の delta の上限（物理 8 ステップ / 60Hz）に合わせる
    const dt = Math.max(0, Math.min((now - last) / 1000, 8 / 60)); last = now;
    yaw += dt * 1.8 * ((keys.ArrowLeft ? 1 : 0) - (keys.ArrowRight ? 1 : 0));
    pitch = Math.max(-1.5, Math.min(1.5, pitch + dt * 1.2 * ((keys.ArrowUp ? 1 : 0) - (keys.ArrowDown ? 1 : 0))));
    const eye = api.Step(dt, yaw, !!keys.KeyW, !!keys.KeyS, !!keys.KeyA, !!keys.KeyD,
      !!keys.Space, !!(keys.ShiftLeft || keys.ShiftRight), !!(keys.ControlLeft || keys.ControlRight));
    const [x, y, z] = eye;
    gl.viewport(0, 0, canvas.width, canvas.height);
    gl.clearColor(.62, .75, .9, 1); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    gl.uniformMatrix4fv(uM, false, viewProjection(eye, yaw, pitch, canvas.width / canvas.height));
    gl.uniform3fv(uEye, eye);
    for (const m of meshes) { gl.bindVertexArray(m.vao); gl.drawElements(gl.TRIANGLES, m.n, gl.UNSIGNED_INT, 0); }
    window.sbx.position = [x, y, z]; window.sbx.frames = ++frames;
    log.textContent = `pos ${x.toFixed(1)} ${y.toFixed(1)} ${z.toFixed(1)}${api.Flying() ? ' fly' : ''}`;
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);
}

// 列優先の 投影 * 視点（yaw は Y 軸まわり、0 で -Z を向く）
function viewProjection(e, yaw, pitch, aspect) {
  const s = Math.sin(yaw), c = Math.cos(yaw), sp = Math.sin(pitch), cp = Math.cos(pitch);
  const right = [c, 0, -s], fwd = [-s * cp, sp, -c * cp], up = [s * sp, cp, c * sp];
  const dot = a => a[0] * e[0] + a[1] * e[1] + a[2] * e[2];
  const ty = 1 / Math.tan(70 * Math.PI / 360), tx = ty / aspect, near = 0.1, far = 300;
  const a = (far + near) / (far - near), b = -2 * far * near / (far - near);
  const m = new Float32Array(16);
  for (let i = 0; i < 3; i++) { m[i * 4] = right[i] * tx; m[i * 4 + 1] = up[i] * ty; m[i * 4 + 2] = fwd[i] * a; m[i * 4 + 3] = fwd[i]; }
  m[12] = -dot(right) * tx; m[13] = -dot(up) * ty; m[14] = -dot(fwd) * a + b; m[15] = -dot(fwd);
  return m;
}
