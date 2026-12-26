// Renders the V3 film. See README.md for the order: capture, soundtrack, preview, final.
//
//   node v3/render.cjs                          2560x1440, 60 fps, the delivery encode
//   node v3/render.cjs --preview                1280x720, 30 fps, fewer samples
//   node v3/render.cjs --stills 1.2,5.5         single frames as PNG
//   node v3/render.cjs --sheet 0.5              a contact sheet with a frame every half second
//   node v3/render.cjs --pictures               the site's pictures as PNG
//   ... --from 4 --to 9                         only part of the film
//   ... --samples 96 --width 1920 --out name    other quality, size or file
//   node v3/render.cjs --master                 the frames as rendered, a few GB, to compare encodes
'use strict';
const fs = require('fs');
const http = require('http');
const path = require('path');
const { spawn, spawnSync } = require('child_process');
const { chromium } = require('playwright');
const film = require('./timeline.js');

const root = path.join(__dirname, '..'), work = path.join(root, '.capture', 'v3-out');
const args = process.argv.slice(2);
const flag = name => args.includes('--' + name);
const value = (name, fallback) => { const at = args.indexOf('--' + name); return at < 0 ? fallback : args[at + 1]; };
const types = { '.html': 'text/html', '.js': 'text/javascript', '.png': 'image/png' };

const preview = flag('preview'), stills = value('stills'), sheet = value('sheet');
const width = Number(value('width', preview || sheet ? 1280 : 2560)), height = width * 9 / 16;
const fps = Number(value('fps', preview ? 30 : film.fps));
const samples = Number(value('samples', sheet ? 24 : preview ? 20 : 96));
const from = Number(value('from', 0)), to = Number(value('to', film.duration));

function run(tool, list) {
  const done = spawnSync(tool, list, { stdio: ['ignore', 'pipe', 'pipe'], windowsHide: true });
  if (done.status !== 0) throw new Error(`${tool} failed:\n${done.stderr}`);
  return done;
}

/// The page and its pictures, and the way finished frames come back.
function serve(onFrame) {
  const server = http.createServer(async (request, answer) => {
    try {
      const url = new URL(request.url, 'http://localhost');
      if (request.method === 'POST') {
        const parts = [];
        for await (const part of request) parts.push(part);
        await onFrame(url, Buffer.concat(parts));
        answer.end('ok');
        return;
      }
      const file = path.normalize(path.join(root, decodeURIComponent(url.pathname)));
      if (!file.startsWith(root + path.sep) || !fs.existsSync(file)) { answer.writeHead(404).end(); return; }
      answer.writeHead(200, { 'content-type': types[path.extname(file)] || 'application/octet-stream', 'cache-control': 'no-store' });
      fs.createReadStream(file).pipe(answer);
    } catch (error) { console.error(error.message); answer.writeHead(500).end(); }
  });
  return new Promise(resolve => server.listen(0, '127.0.0.1', () => resolve(server)));
}

async function open(server) {
  const options = { headless: true, args: ['--use-angle=d3d11', '--enable-gpu', '--ignore-gpu-blocklist', '--js-flags=--expose-gc'] };
  const browser = await chromium.launch({ ...options, channel: 'chrome' }).catch(() => chromium.launch({ ...options, channel: 'msedge' }));
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
  page.on('console', message => { if (message.type() === 'error' || message.type() === 'warning') console.log('page:', message.text()); });
  page.on('pageerror', error => console.error('page:', error.message));
  page.setDefaultTimeout(0);
  await page.goto(`http://127.0.0.1:${server.address().port}/v3/index.html`);
  const count = await page.evaluate(options => window.Promo.open(options), { width, height, samples });
  console.log(`${count} pictures loaded, ${width}x${height}, ${samples} samples a frame`);
  return { browser, page };
}

// Frames arrive with ten bits a colour. Going down to eight, brightness and colour are both dithered;
// without that the dark walls fall into bands of slightly different hue.
const raw = ['-f', 'rawvideo', '-pix_fmt', 'x2bgr10le', '-s', `${width}x${height}`];
const same = 'rangein=full:matrixin=gbr:primariesin=709:primaries=709:transferin=709:transfer=709';
const toPicture = `format=gbrp10le,zscale=${same}:matrix=gbr:range=full:dither=none,format=gbrp,format=rgb24`;
// Web players read the file as BT.709, so both the conversion and the tags say so.
const toVideo = `format=gbrp10le,zscale=${same}:matrix=709:range=limited:chromal=left:filter=lanczos:dither=ordered,format=yuv420p,setparams=colorspace=bt709:color_primaries=bt709:color_trc=bt709:range=tv`;

/// Opens the page and writes every still it sends as a PNG.
async function saveStills(folder, take) {
  fs.mkdirSync(folder, { recursive: true });
  const server = await serve(async (url, body) => {
    const [name, wide, high] = ['name', 'width', 'height'].map(key => url.searchParams.get(key)), file = path.join(folder, name + '.png');
    const encode = spawn('ffmpeg', ['-v', 'error', '-y', ...raw, '-i', '-', '-frames:v', '1', '-vf', wide ? `${toPicture},crop=${wide}:${high}` : toPicture, file], { windowsHide: true });
    encode.stdin.end(body);
    await new Promise((resolve, reject) => encode.on('close', code => code ? reject(new Error('The still was not written.')) : resolve()));
  });
  const { browser, page } = await open(server);
  await take(page);
  await browser.close();
  server.close();
}

const frames = (times, name) => async page => {
  for (const [index, time] of times.entries()) await page.evaluate(([at, file]) => window.Promo.still(at, file), [time, name(time, index)]);
};

async function main() {
  if (stills) {
    const folder = value('out', path.join(work, 'stills'));
    await saveStills(folder, frames(stills.split(',').map(Number), time => 't' + time.toFixed(3).padStart(6, '0')));
    console.log('Stills in ' + folder);
    return;
  }
  if (flag('pictures')) {
    const folder = value('out', path.join(work, 'pictures'));
    await saveStills(folder, async page => { for (const name of await page.evaluate(() => window.FILM.pictures)) await page.evaluate(name => window.Promo.picture(name), name); });
    console.log('Pictures in ' + folder);
    return;
  }
  if (sheet) {
    const every = Number(sheet), columns = Number(value('columns', 5)), times = [];
    for (let time = from; time < to - 1e-6; time += every) times.push(Number(time.toFixed(4)));
    const folder = path.join(work, 'sheet');
    fs.rmSync(folder, { recursive: true, force: true });
    await saveStills(folder, frames(times, (_, index) => 'f' + String(index).padStart(4, '0')));
    const file = value('out', path.join(work, 'sheet.png')), cell = Number(value('cell', 480));
    run('ffmpeg', ['-v', 'error', '-y', '-i', path.join(folder, 'f%04d.png'), '-vf', `scale=${cell}:-1:flags=lanczos,tile=${columns}x${Math.ceil(times.length / columns)}:padding=6:color=0x3a3a3a`, '-frames:v', '1', file]);
    console.log(`${times.length} frames in ${file}`);
    return;
  }

  fs.mkdirSync(work, { recursive: true });
  const master = flag('master'), sound = path.join(work, 'soundtrack.wav'), silent = master || flag('silent') || !fs.existsSync(sound);
  const out = path.resolve(value('out', master ? path.join(work, 'master.mkv') : path.join(root, preview ? 'cyclearc-promo-v3-preview.mp4' : 'cyclearc-promo-v3.mp4')));
  // Most of the film is a dark wall with soft light on it. Tuned for grain and weighted to the dark, the
  // encoder keeps the dither that makes it smooth; the usual settings are a little smaller and full of steps.
  // A chapter starts on a key frame, so jumping to one is instant.
  const quality = preview ? ['-preset', 'veryfast', '-crf', '20'] : ['-preset', 'veryslow', '-tune', 'grain', '-crf', value('crf', '25'), '-aq-mode', '3', '-aq-strength', '1.5',
    '-refs', '4', '-bf', '4', '-g', String(fps * 2), '-sc_threshold', '0', '-force_key_frames', film.chapters.map(({ at }) => Math.max(0, at - from)).join(',')];
  const encode = spawn('ffmpeg', ['-v', 'error', '-y', ...raw, '-r', String(fps), '-i', '-',
    ...(silent ? [] : ['-ss', String(from), '-t', String(to - from), '-i', sound]),
    ...(master ? ['-pix_fmt', 'gbrp10le', '-c:v', 'ffv1', '-level', '3', '-slices', '16'] : ['-vf', toVideo, '-c:v', 'libx264', '-profile:v', 'high', ...quality]),
    ...(silent ? [] : ['-c:a', 'aac', '-b:a', '256k', '-ar', '48000', '-ac', '2']),
    '-movflags', '+faststart', '-shortest', out], { stdio: ['pipe', 'inherit', 'inherit'], windowsHide: true });
  const finished = new Promise((resolve, reject) => encode.on('close', code => code ? reject(new Error('ffmpeg stopped with ' + code)) : resolve()));
  let count = 0;
  const total = Math.round((to - from) * fps), started = Date.now();
  const server = await serve(async (_, body) => {
    if (!encode.stdin.write(body)) await new Promise(resolve => encode.stdin.once('drain', resolve));
    if (++count % 300 === 0) console.log(`${count}/${total} frames, ${((Date.now() - started) / 1000).toFixed(0)} s`);
  });
  const { browser, page } = await open(server);
  const pace = await page.evaluate(([first, last, rate]) => window.Promo.record(first, last, rate), [Math.round(from * fps), Math.round(to * fps), fps]);
  encode.stdin.end();
  await finished;
  await browser.close();
  server.close();
  console.log(`${total} frames at ${pace.toFixed(0)} ms each${silent ? ', no sound' : ''}: ${out} (${(fs.statSync(out).size / 1e6).toFixed(2)} MB)`);
}

main().catch(error => { console.error(error); process.exit(1); });
