const fs = require('fs');
const d = __dirname;
let tpl = fs.readFileSync(d + '/index.tpl.html', 'utf8');
const rd = (f) => fs.readFileSync(f, 'utf8');
const wasm = fs.readFileSync(d + '/../solver/solver.wasm').toString('base64');
const data = rd(d + '/../gen/data.json').trim();
// niente "</script" dentro ai blocchi inline
const safe = (s) => s.replace(/<\/script/gi, '<\\/script');
tpl = tpl
  .replace('/*__CSS__*/', () => rd(d + '/style.css'))
  .replace('/*__ENGINE__*/', () => safe(rd(d + '/engine2.js')))
  .replace('/*__WASM__*/', () => wasm)
  .replace('/*__DATA__*/', () => data)
  .replace('/*__APP__*/', () => safe(rd(d + '/app.js')));
fs.writeFileSync(d + '/index.html', tpl);
console.log('index.html', (tpl.length / 1024).toFixed(1), 'KB');
