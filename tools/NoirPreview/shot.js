// node shot.js <폴더> [장면 이름...]  — NoirPreview가 뽑은 장면을 WebGL2로 그려 <폴더>/<장면>-<카메라>.png로 남긴다.
// 필요한 것: glslangValidator, spirv-cross, node와 playwright(크로미움).
const fs = require('fs'), path = require('path'), http = require('http'), { execFileSync } = require('child_process');
const { chromium } = require('playwright');

const here = __dirname, noir = path.join(here, '../../Assets/RiggedScale/Resources/Noir'), type = path.join(here, '../../Assets/RiggedScale/Resources/Fonts');
const out = path.resolve(process.argv[2] || 'out');
const only = process.argv.slice(3);

/** 셰이더 파일에서 패스마다 정점, 조각 프로그램을 떼어 GLSL ES 3.00으로 바꾼다. */
function translate(name) {
  const text = fs.readFileSync(path.join(noir, name + '.shader'), 'utf8');
  const shared = (text.match(/CGINCLUDE([\s\S]*?)ENDCG/) || ['', ''])[1];
  const passes = [...text.matchAll(/CGPROGRAM([\s\S]*?)ENDCG/g)].map(m => m[1]);
  const tmp = path.join(out, 'glsl');
  fs.mkdirSync(tmp, { recursive: true });
  return passes.map((body, i) => {
    const entry = k => body.match(new RegExp('#pragma\\s+' + k + '\\s+(\\w+)'))[1];
    const src = path.join(tmp, `${name}.${i}.hlsl`);
    fs.writeFileSync(src, '#define RS_PREVIEW 1\n' + (shared + body).replace(/^\s*#pragma.*$/gm, ''));
    const stage = (kind, short) => {
      const spv = path.join(tmp, `${name}.${i}.${short}.spv`);
      try {
        execFileSync('glslangValidator', ['-D', '-V', '-S', short, '-e', entry(kind), '-I' + here, '-I' + noir, '--aml', '--amb', '-o', spv, src], { stdio: 'pipe' });
      } catch (e) { throw new Error(`${name} pass ${i} ${short}:\n${e.stdout}`); }
      const rename = [];
      for (let k = 0; k < 10; k++) rename.push('--rename-interface-variable', short === 'vert' ? 'out' : 'in', String(k), 'link' + k);
      return execFileSync('spirv-cross', [spv, '--es', '--version', '300', ...rename], { encoding: 'utf8' });
    };
    return { vs: stage('vertex', 'vert'), fs: stage('fragment', 'frag') };
  });
}

(async () => {
  const names = ['RsLit', 'RsGem', 'RsWindow', 'RsShadow', 'RsMote', 'RsPost', ...['RsGhost', 'RsOutline', 'RsPuff', 'RsHud'].filter(n => fs.existsSync(path.join(noir, n + '.shader')))];
  const shaders = {};
  for (const n of names) shaders[n] = translate(n);
  fs.writeFileSync(path.join(out, 'shaders.json'), JSON.stringify(shaders));

  const server = http.createServer((q, r) => {
    const name = path.basename(decodeURIComponent(q.url));
    const f = q.url === '/' ? path.join(here, 'view.html') : path.join(name.endsWith('.ttf') ? type : out, name);
    if (!fs.existsSync(f)) { r.writeHead(404); return r.end(); }
    r.writeHead(200, { 'content-type': f.endsWith('.html') ? 'text/html' : 'application/octet-stream' });
    fs.createReadStream(f).pipe(r);
  });
  await new Promise(ok => server.listen(0, '127.0.0.1', ok));
  const browser = await chromium.launch({ executablePath: process.env.CHROME || undefined, args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
  const page = await browser.newPage();
  page.on('console', m => console.log('[page]', m.text()));
  page.on('pageerror', e => console.log('[error]', e.message));
  await page.goto(`http://127.0.0.1:${server.address().port}/`);
  const icons = fs.readdirSync(out).filter(f => /^icon-.*\.bin$/.test(f)).map(f => f.slice(5, -4));
  await page.evaluate(f => window.prepare(f), { fonts: { Sans: 'IBMPlexSansKR-Bold.ttf', Black: 'BlackHanSans-Regular.ttf', Serif: 'SongMyung-Regular.ttf' }, icons });
  const scenes = fs.readdirSync(out).filter(f => f.endsWith('.mesh')).map(f => f.slice(0, -5)).filter(s => !only.length || only.includes(s));
  for (const scene of scenes) {
    const shots = await page.evaluate(s => window.load(s), scene);
    for (const shot of shots) {
      const t = Date.now();
      const url = await page.evaluate(n => window.draw(n), shot);
      const file = path.join(out, `${scene}-${shot}.png`);
      fs.writeFileSync(file, Buffer.from(url.split(',')[1], 'base64'));
      console.log(file, `${Date.now() - t} ms`);
    }
  }
  await browser.close();
  server.close();
})().catch(e => { console.error(e.message || e); process.exit(1); });
