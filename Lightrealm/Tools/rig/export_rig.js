// Reads the rig lab (read-only) and prints its animation data as JSON for export_rig.py.
// usage: node export_rig.js "Content/animations/Sprite rig lab.html"
const fs = require('fs');
const src = fs.readFileSync(process.argv[2], 'utf8');
const cut = (from, to) => { const a = src.indexOf(from), b = src.indexOf(to, a); if (a < 0 || b < 0) throw new Error('missing ' + from + ' .. ' + to); return src.slice(a, b); };
// weapons + names, keyframes/guards, timing
const code = cut('const WN=', 'const WZ=') + '\n' + cut('const K=', 'const GUARD=') +
  '\n' + cut('const GUARD=', '\n') + '\n' + cut('const CT=', '\n') + '\n' + cut('const WTEMPO=', '\n');
const R = new Function(code + ';return{WN,WC,WSH,WART,K,REST,eIn,eOut,eS,ANIM,GUARD,burn,CT,UNIT,WTEMPO}')();
const ease = f => f === R.eIn ? 'in' : f === R.eOut ? 'out' : f === R.eS ? 's' : (String(f).replace(/\s/g, '') === 'f=>f' ? 'lin' : (() => { throw new Error('unknown easing ' + f) })());
const key = q => q === R.REST ? 'REST' : (q.rr !== undefined && q.length === R.REST.length && q.every((v, j) => j === 12 || v === R.REST[j])) ? { rr: q.rr } : q.slice();
const anim = {};
for (const [n, a] of Object.entries(R.ANIM)) anim[n] = { t: a.t, off: !!a.off, w: a.w || null, e: a.e ? a.e.map(ease) : null, k: a.k.map(key) };
const ready = {};
for (const c in R.GUARD) { const w2 = R.ANIM[c].k[2], gb = R.burn(R.GUARD[c]); ready[c] = w2.map((v, j) => v * .85 + gb[j] * .15); }
const weapons = {};
for (const n of R.WN) {
  const px = new Map(), put = (x, y, s, ol) => px.set(x + ',' + y, { x, y, s, ol });
  const o = { P: (x, y, s) => put(x, y, s, 1), N: (x, y, s) => put(x, y, s, 0), V: (x, y0, y1, s) => { for (let y = y0; y <= y1; y++) put(x, y, s, 1) }, R: (x0, y0, x1, y1, s) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) put(x, y, s, 1) } };
  R.WART[n].d(o);
  weapons[n] = { two: R.WART[n].two || null, nofist: !!R.WART[n].nofist, px: [...px.values()] };
}
process.stdout.write(JSON.stringify({ WN: R.WN, WC: R.WC, WSH: R.WSH, REST: R.REST, ANIM: anim, GUARD: R.GUARD, READY: ready, CT: R.CT, UNIT: R.UNIT, WTEMPO: R.WTEMPO, weapons }));
