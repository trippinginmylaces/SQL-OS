// Letra animada: aparece por cima do papel de parede enquanto a musica toca.
// A letra nao fica aqui: o SQL OS busca na hora e entrega em agora.js.
(() => {
const P = '#ff1d65', H = 1080; let V = 1440, K, L, W;
const paleta = neg => { [K, L, W] = neg ? ['#e4e4e6', '#121213', '#0c0c0d'] : ['#0c0c0d', '#d9d9db', '#f1f1f2']; }; paleta(false);
const cv = document.createElement('canvas'); cv.style.cssText = 'position:fixed;inset:0;width:100%;height:100%;z-index:50;opacity:0;transition:opacity .7s;pointer-events:none'; document.body.appendChild(cv);
const X = cv.getContext('2d'), PI = Math.PI, hand = '"Ink Free","Segoe Print",cursive', fat = '"Arial Black","Segoe UI Black",sans-serif';
const cl = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x)), mix = (a, b, t) => a + (b-a)*t, out = t => 1 - Math.pow(1-cl(t), 3), back = t => { t = cl(t) - 1; return 1 + 2.7*t*t*t + 1.7*t*t; }, io = t => { t = cl(t); return t*t*(3-2*t); };
const rnd = s => { const x = Math.sin(s*127.1 + 11.7)*43758.5453; return x - Math.floor(x); };
let level = 0; window.LETRA_NIVEL = v => { level = level*.7 + v*.3; };

// ---------- bonecos ----------
function limb(x, y, a1, l1, a2, l2, w) { X.lineWidth = w; X.beginPath(); X.moveTo(x, y); const x1 = x + Math.sin(a1)*l1, y1 = y + Math.cos(a1)*l1; X.lineTo(x1, y1); const x2 = x1 + Math.sin(a2)*l2, y2 = y1 + Math.cos(a2)*l2; X.lineTo(x2, y2); X.stroke(); return [x2, y2]; }
// pose: [braco esq, antebraco, braco dir, antebraco, perna esq, canela, perna dir, canela]
function shape(o, g) {
  const p = o.pose || (o.f ? [-.36,-.36,.36,.36,0,0,0,0] : [0,0,0,0,0,0,0,0]); X.lineCap = X.lineJoin = 'round';
  X.beginPath(); X.arc(0, -.405, .086 + g, 0, 2*PI); X.fill();
  const sx = o.f ? .088 : .142, aw = (o.f ? .062 : .072) + 2*g, hl = limb(-sx, -.25, p[0], .16, p[1], .16, aw), hr = limb(sx, -.25, p[2], .16, p[3], .16, aw);
  X.lineWidth = .074 + 2*g; X.beginPath(); X.moveTo(-sx, -.25); X.lineTo(sx, -.25); X.stroke();
  if (o.f) { X.lineWidth = .03 + 2*g; X.beginPath(); X.moveTo(-.055, -.27); X.lineTo(.055, -.27); X.lineTo(.17, .15); X.lineTo(-.17, .15); X.closePath(); X.fill(); X.stroke(); limb(-.052, .15, p[4], .15, p[5], .15, .076 + 2*g); limb(.052, .15, p[6], .15, p[7], .15, .076 + 2*g); }
  else { X.fillRect(-.1 - g, -.26, .2 + 2*g, .32 + g); limb(-.053, .04, p[4], .2, p[5], .2, .094 + 2*g); limb(.053, .04, p[6], .2, p[7], .2, .094 + 2*g); }
  return [hl, hr];
}
function man(x, y, s, c, o = {}) {
  X.save(); X.translate(x, y); X.rotate(o.r || 0); X.scale(s*(o.flip ? -1 : 1), s); let h;
  if (o.line) { X.fillStyle = X.strokeStyle = c; shape(o, .008); X.fillStyle = X.strokeStyle = o.line; h = shape(o, 0); } else { X.fillStyle = X.strokeStyle = c; h = shape(o, 0); }
  X.restore(); return h;
}
function heart(x, y, s, c, r = 0) { X.save(); X.translate(x, y); X.rotate(r); X.scale(s, s); X.fillStyle = c; X.beginPath(); X.moveTo(0, .45); X.bezierCurveTo(-.75, 0, -.5, -.6, 0, -.24); X.bezierCurveTo(.5, -.6, .75, 0, 0, .45); X.fill(); X.restore(); }
function rose(x, y, s, stem, r = 0) {
  X.save(); X.translate(x, y); X.rotate(r); X.scale(s, s); X.lineCap = 'round'; X.strokeStyle = stem; X.fillStyle = stem; X.lineWidth = .06; X.beginPath(); X.moveTo(0, .2); X.quadraticCurveTo(.06, .9, 0, 1.5); X.stroke(); X.beginPath(); X.ellipse(.2, .85, .2, .08, -.6, 0, 2*PI); X.fill();
  X.fillStyle = P; for (let i = 0; i < 5; i++) { const a = i/5*2*PI + .3; X.beginPath(); X.arc(Math.cos(a)*.2, Math.sin(a)*.17, .24, 0, 2*PI); X.fill(); }
  X.strokeStyle = 'rgba(70,0,25,.75)'; X.lineWidth = .035; X.beginPath(); for (let i = 0; i < 60; i++) { const a = i*.24, q = .02 + i*.0052; X.lineTo(Math.cos(a)*q, Math.sin(a)*q*.86); } X.stroke(); X.restore();
}
const petal = (x, y, s, r, c = P) => { X.save(); X.translate(x, y); X.rotate(r); X.scale(s*Math.cos(r*1.7), s); X.fillStyle = c; X.beginPath(); X.moveTo(0, .5); X.quadraticCurveTo(-.6, -.1, 0, -.5); X.quadraticCurveTo(.6, -.1, 0, .5); X.fill(); X.restore(); };
const petals = (T, n, a = 1) => { X.globalAlpha = a; for (let i = 0; i < n; i++) petal(rnd(i)*V*1.1 + Math.sin(T*.8 + i)*40, ((rnd(i+50) + T*(.07 + .06*rnd(i+9))) % 1.15 - .07)*H, 26 + 34*rnd(i+3), T*(.5 + rnd(i)) + i); X.globalAlpha = 1; };

// ---------- texto ----------
function txt(s, x, y, size, font, c, o = {}) { X.save(); X.translate(x, y); X.rotate(o.r || 0); X.globalAlpha *= o.a === undefined ? 1 : o.a; X.font = `${o.w || 400} ${size}px ${font}`; X.textAlign = o.al || 'center'; X.textBaseline = 'middle'; if (o.sx) X.scale(o.sx, o.sy || 1); if (o.stroke) { X.strokeStyle = c; X.lineWidth = o.stroke; X.lineJoin = 'round'; X.strokeText(s, 0, 0); } else { if (o.halo) { X.strokeStyle = o.halo; X.lineWidth = 34; X.lineJoin = 'round'; X.strokeText(s, 0, 0); } X.fillStyle = c; X.fillText(s, 0, 0); } X.restore(); }
const width = (s, size, font) => { X.font = `400 ${size}px ${font}`; return X.measureText(s).width || 1; };
let A = null; const nome = () => (A && A.song || 'musica').toLowerCase();
const said = g => g.words.filter(w => g.T >= w.t - .04);
// frase grande, uma palavra por linha, preenchendo a largura
function wall(g, c, o = {}) {
  const ws = g.words; if (!ws.length) return; const box = o.w || V*.94, sizes = ws.map(w => Math.min(box/width(w.s, 100, fat)*100, H*.82/ws.length*1.12)), sum = sizes.reduce((a, b) => a + b*.86, 0); let y = (o.y || H/2) - sum/2;
  ws.forEach((w, i) => { const k = cl((g.T - w.t + .04)/.22), z = sizes[i]; y += z*.43; if (k > 0) txt(w.s, (o.x || V/2) + (1-out(k))*(i%2 ? 160 : -160), y, z, fat, c, { a: k*(o.a || 1), stroke: o.stroke }); y += z*.43; });
}
const shorn = (g, c) => { const s = said(g).map(w => w.s).join(' '); if (!s) return; const z = Math.min(230, V*.9/width(s, 100, fat)*100), d = 10 + 60*g.p; for (const [q, y0] of [[-1, 0], [1, H/2]]) { X.save(); X.beginPath(); X.rect(0, y0, V, H/2); X.clip(); txt(s, V/2 + q*d, H/2, z, fat, c); X.restore(); } };

// ---------- texturas ----------
const tile = (w, h, f) => { const c = document.createElement('canvas'); c.width = w; c.height = h; f(c.getContext('2d'), w, h); return c; };
const streak = tile(256, 24, (c, w, h) => { for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const v = 30 + 190*Math.pow(rnd(x*.37 + Math.floor(y/6)*91), 1.6)*(.5 + .5*rnd(Math.floor(x/18) + Math.floor(y/8)*7)); c.fillStyle = `rgb(${v},${v},${v})`; c.fillRect(x, y, 1, 1); } });
const grain = tile(256, 256, (c, w, h) => { const d = c.createImageData(w, h); for (let i = 0; i < d.data.length; i += 4) { d.data[i] = d.data[i+1] = d.data[i+2] = Math.random()*255; d.data[i+3] = 22; } c.putImageData(d, 0, 0); });
const bg = c => { X.fillStyle = c; X.fillRect(-V, -H, V*3, H*3); };
function waves(T, k, c) { X.strokeStyle = c; X.lineWidth = 7; X.lineCap = 'round'; for (const s of [-1, 1]) for (let j = 0; j < 3; j++) { X.beginPath(); const n = Math.floor(60*k); for (let i = 0; i <= n; i++) { const y = s < 0 ? i/60*H : H - i/60*H; X.lineTo(V/2 + s*(V*.33 + j*26) + Math.sin(y*.012 + T*2.2 + j*.25)*26, y); } X.stroke(); } }

// ---------- cenas ----------
const S = {
  titulo(g) { bg(K); petals(g.T, 26); const k = out(g.t/.8); const nm = nome().toUpperCase(), z = Math.min(400, V*.86/width(nm, 100, fat)*100); for (let i = 5; i > 0; i--) txt(nm, V/2, H/2 + i*34*k, z, fat, P, { stroke: 3, a: .5 - i*.08 }); txt(nm, V/2, H/2, z, fat, W, { a: k }); txt(A ? A.artist : '', V/2, H*.80, 90, hand, P, { a: cl(g.t - .6) }); },
  par(g) {
    bg(L); wall(g, K, { a: .13 }); const near = io(g.p*1.4), y = H*.56; for (let i = 0; i < 9; i++) { const k = back((g.t - i*.16)/.4); if (k > 0) heart(V*(.14 + .72*rnd(i+g.n)), H*(.12 + .72*rnd(i*3+g.n)), 210*k*(.6 + .7*rnd(i+4)) + 10*g.beat, P, (rnd(i+7)-.5)*.8); }
    man(V*mix(.22, .40, near), y, H*.82, K, { pose: [0,0,mix(.1,.62,near),mix(.1,.62,near),0,0,0,0] }); man(V*mix(.80, .605, near), y, H*.78, K, { f: 1 }); const ws = said(g); if (ws.length) { const w = ws[ws.length-1]; txt(w.s, V/2, H*.11, Math.min(170, V*.8/width(w.s, 100, fat)*100), fat, P, { a: cl((g.T - w.t)/.12 + .2) }); }
  },
  parte(g) {
    bg(K); const d = io(g.p); shorn(g, 'rgba(241,241,242,.20)');
    for (let i = 0; i < 90; i++) { const a = rnd(i)*2*PI, v = 120 + 520*rnd(i+20), t = out(g.t/2.4), x = V/2 + Math.cos(a)*v*t, y = H*.5 + Math.sin(a)*v*t + 90*g.t*g.t*rnd(i+2); X.save(); X.translate(x, y); X.rotate(a + g.t*(rnd(i+5)-.5)*5); const q = 14 + 36*rnd(i+8), c = 60 + 130*rnd(i+3); X.fillStyle = i % 9 ? `rgb(${c},${c},${c})` : P; X.fillRect(-q/2, -q/2, q, q*(.5 + rnd(i+6))); X.restore(); }
    man(V*mix(.38, .17, d), H*.6, H*.98, W, { r: -.10*d }); man(V*mix(.62, .84, d), H*.63, H*.92, W, { f: 1, r: .12*d }); const ws = said(g); ws.forEach((w, i) => txt(w.s, V/2, H*(.2 + .17*i), 110, hand, W, { a: cl((g.T-w.t)/.2) }));
  },
  chamadas(g) {
    bg(L); for (let i = 0; i < 8; i++) { const k = (g.t - i*.22)/.5; if (k <= 0) continue; const e = back(k), x = V*(.30 + .5*rnd(i*5+g.n)), y = mix(-200, H*(.86 - i*.105), e), r = (rnd(i+g.n)-.5)*.9; X.save(); X.translate(x, y); X.rotate(r); X.shadowColor = 'rgba(0,0,0,.35)'; X.shadowBlur = 24; X.shadowOffsetY = 10; X.fillStyle = '#2a2527'; X.beginPath(); X.roundRect(-300, -48, 600, 96, 48); X.fill(); X.shadowColor = 'transparent'; X.fillStyle = '#8d8d92'; X.beginPath(); X.arc(-250, 0, 32, 0, 2*PI); X.fill(); X.fillStyle = '#d9d9db'; X.beginPath(); X.arc(-250, -8, 11, 0, 2*PI); X.fill(); X.beginPath(); X.ellipse(-250, 18, 19, 11, 0, PI, 0); X.fill(); X.textAlign = 'left'; X.textBaseline = 'middle'; X.fillStyle = W; X.font = '600 30px "Segoe UI"'; X.fillText('Chamada perdida', -200, -2); X.fillStyle = P; X.beginPath(); X.arc(246, 0, 32, 0, 2*PI); X.fill(); X.fillStyle = '#fff'; X.font = '30px "Segoe MDL2 Assets"'; X.textAlign = 'center'; X.fillText('\uE778', 246, 1); X.restore(); }
    man(V*.17, H*.6, H*.8, K, { pose: [0,0,.35,2.5,0,0,0,0] }); said(g).forEach((w, i) => txt(w.s, V*.62, H*(.14 + .15*i), 135, hand, K, { a: cl((g.T-w.t)/.15), w: 700, halo: L }));
  },
  palavras(g) {
    bg(K); const ws = g.line.filter(w => g.T >= w.t), n = Math.max(6, g.line.length); waves(g.T, cl(g.t/1.6), 'rgba(241,241,242,.75)'); if (g.half) man(V/2 + 26, H*.53, H*1.02, W, { line: K });
    ws.forEach((w, i) => { const s = i % 2 ? 1 : -1, row = Math.floor(i/2), k = cl((g.T-w.t)/.3), y = H*(.2 + .62*row/Math.max(1, Math.ceil(n/2)-1)); txt(w.s, V/2 + s*V*.43, y + 20, 150, hand, W, { a: k*.16, w: 700 }); txt(w.s, V/2 + s*(V*.17 + 14*Math.sin(g.T + i)), y, 58, hand, i === ws.length-1 ? P : W, { a: k, r: (rnd(i)-.5)*.12, w: 700 }); });
    man(V/2, H*.54, H*(.60 + .012*g.beat), W); if (!ws.length) heart(V/2 + 32, H*.44, 46 + 16*g.beat, P);
  },
  queda(g) {
    X.imageSmoothingEnabled = true; const sh = (g.T*1.7) % 24; X.drawImage(streak, 0, 0, 256, 24, -40, -H*(1 - sh/24)*3 - H, V + 80, H*3.2); X.drawImage(streak, 0, 0, 256, 24, -40, H*(sh/24)*3 - H*.8, V + 80, H*3.2); X.fillStyle = 'rgba(12,12,13,.28)'; X.fillRect(0, 0, V, H);
    const w = said(g).pop(), b = w ? w.s : nome(), m = b.match(/[aeiouáéíóúãõâêô](?=[^aeiou]*$)/i), i0 = m ? b.lastIndexOf(m[0]) : b.length-1, long = b.slice(0, i0) + b[i0].repeat(26) + b.slice(i0+1);
    [[.07, 190, .9], [.24, 90, .8], [.45, 260, .55], [.72, 80, .9], [.90, 210, .7]].forEach(([x, z, a], i) => txt(long, V*x + Math.sin(g.T*1.3 + i)*14, H*(1.5 - ((g.t*.42 + i*.13) % 1.4)), z, hand, i === 2 ? P : W, { r: -PI/2, a, w: 700, sx: 1.5 }));
    const r = .9 + g.t*.9, f = q => Math.sin(g.T*5 + q)*.35, o = { r, pose: [-1.9+f(0), -2.3+f(1), 1.7+f(2), 2.2+f(3), -.6+f(4), -1.1+f(5), .8+f(1), .2+f(2)] }, br = cl((g.p - .66)/.34), x = V*.5, y = H*.5 + Math.sin(g.T*1.4)*24, s = H*.62;
    if (br <= 0) man(x, y, s, K, o); else for (let i = 0; i < 34; i++) { const a = rnd(i)*2*PI, cx = x + (rnd(i+3)-.5)*s*.75, cy = y + (rnd(i+4)-.5)*s*.85, q = s*.17; X.save(); X.translate(Math.cos(a)*br*330, Math.sin(a)*br*330 - 60*br); X.globalAlpha = 1 - br; X.beginPath(); X.moveTo(cx-q, cy-q*.6); X.lineTo(cx+q*.8, cy-q); X.lineTo(cx+q, cy+q*.7); X.lineTo(cx-q*.5, cy+q); X.clip(); man(x, y, s, K, o); X.restore(); }
  },
  corre(g) {
    bg(P); const ws = said(g), s = (ws.map(w => w.s).join(' ') || nome()) + '   ', c = g.T*430; for (let j = 0; j < 4; j++) { const z = 250, w = width(s, z, fat); for (let x = -(((j%2 ? -c : c)*(1 + j*.15) % w) + w) % w - w; x < V; x += w) txt(s, x, H*(.13 + j*.25), z, fat, '#fff', { al: 'left', stroke: j%2 ? 4 : 0, a: j%2 ? .9 : .95 }); }
    const a = g.T*9, q = Math.sin(a), pose = [.9*q, .9*q+1.2, -.9*q, -.9*q+1.2, -.95*q, -.95*q - .75 - .6*Math.cos(a), .95*q, .95*q - .75 + .6*Math.cos(a)]; X.fillStyle = K; X.fillRect(0, H*.955, V, H); for (let i = 3; i >= 0; i--) { X.globalAlpha = i ? .20 - i*.04 : 1; man(V*.52 - i*110, H*.52 - Math.abs(q)*22, H*.86, K, { r: .16, pose }); } X.globalAlpha = 1;
  },
  multidao(g) {
    bg(L); const z = mix(2.6, 1, io(g.t/2.2)); X.save(); X.translate(V/2, H/2); X.scale(z, z); X.translate(-V/2, -H/2); for (let j = -1; j < 5; j++) for (let i = -1; i < 11; i++) { const me = i === 5 && j === 2; man(V*(i+.0)/10, H*(j + .5)/4 + (me ? 0 : Math.sin(g.T*3 + i + j)*4), H*.23*(me ? 1 + .08*g.beat : 1), me ? P : K, { f: (i+j) % 2 !== 0 && !me }); } X.restore();
    const ws = said(g); ws.forEach((w, i) => { const f = Math.min(200, V*.8/width(w.s, 100, fat)*100), y = H*(.5 + (i - (ws.length-1)/2)*.2), ww = width(w.s, f, fat); X.fillStyle = K; X.globalAlpha = cl((g.T-w.t)/.1); X.fillRect(V/2 - ww/2 - 26, y - f*.5, ww + 52, f*.96); X.globalAlpha = 1; txt(w.s, V/2, y, f, fat, W, { a: cl((g.T-w.t)/.1) }); });
  },
  rosa(g) {
    bg(K); const k = io(g.t/1.2), gone = io((g.p - .35)/.6), x = V*.36, y = H*.60, s = H*.76, a = mix(.1, 1.45, k); man(V*.72 + gone*60, y, s*.95, W, { f: 1, line: K }); X.globalAlpha = gone*.82; X.fillStyle = K; X.fillRect(V*.5, 0, V, H*1.1); X.globalAlpha = 1; petals(g.T, 24, .9);
    const h = man(x, y, s, W, { pose: [0,0,a,a+.35,0,0,0,0] })[1]; rose(x + h[0]*s, y + h[1]*s - 90*k, 95*(.4 + .6*k) + 5*g.beat, W, .12); said(g).forEach((w, i, l) => txt(w.s, V*(.5 + (i - (l.length-1)/2)*.27), H*.13 + (i%2)*26, 118, hand, i === l.length-1 ? P : W, { a: cl((g.T-w.t)/.25), w: 700, r: (rnd(i+2)-.5)*.1 }));
  }
};
const ordem = ['par', 'palavras', 'chamadas', 'queda', 'rosa', 'multidao', 'parte'], chaves = [[/\b(run|ran|running|corr)/i, 'corre'], [/\b(call|phone|text|lig)/i, 'chamadas'], [/\b(fall|fell|die|dead|down|ca[ií])/i, 'queda'], [/\b(rose|flower|rosa)/i, 'rosa'], [/\b(love|heart|kiss|amor)/i, 'par'], [/\b(leave|left|gone|apart|break|broke)/i, 'parte'], [/\b(alone|nobody|everybody|all)\b/i, 'multidao']];

// divide a musica em cenas curtas, no tempo das palavras
function roteiro(A) {
  const seg = [], end = A.len > 5 ? A.len : 126, ls = A.lines || [], pausa = (a, b) => { let n = Math.max(1, Math.round((b-a)/3.4)), d = (b-a)/n; for (let i = 0; i < n; i++) seg.push({ a: a + i*d, b: a + (i+1)*d, words: [], line: [] }); };
  if (!ls.length || ls[0].t > 1.2) pausa(0, ls.length ? ls[0].t : end);
  ls.forEach((l, i) => {
    const a = l.t, b = i+1 < ls.length ? ls[i+1].t : Math.max(end, a+2), w = l.s.replace(/[♪()]/g, '').split(/\s+/).filter(Boolean); if (b - a < .15) return; if (!w.length) return pausa(a, b);
    const sing = Math.min(b-a, w.length*.72 + .5), ws = w.map((s, k) => ({ s: s.toLowerCase().replace(/[,.;:"]+$/, ''), t: a + sing*k/w.length })), n = Math.max(1, Math.round(w.length/3)), at = k => Math.round(k*w.length/n);
    for (let k = 0; k < n; k++) { const c = ws.slice(at(k), at(k+1)), e = k+1 < n ? ws[at(k+1)].t : Math.min(b, a + sing + 1.4); if (c.length) seg.push({ a: c[0].t, b: e, words: c, line: ws }); } if (a + sing + 1.4 < b - .6) pausa(a + sing + 1.4, b); else if (seg.length) seg[seg.length-1].b = b;
  });
  let c = 0, prev = '', tit = 0; seg.forEach((s, i) => { const tx = s.words.map(w => w.s).join(' '), k = chaves.find(q => q[0].test(tx)); let n = !s.words.length && !tit ? (tit = 1, 'titulo') : k && k[1] !== prev ? k[1] : ordem[c++ % ordem.length]; if (n === prev) n = ordem[c++ % ordem.length]; s.scene = prev = n; s.half = s.a > end/2; });
  return seg;
}
function size() { const k = Math.min(1, 1200/innerHeight), w = Math.round(innerWidth*k), h = Math.round(innerHeight*k); if (cv.width !== w || cv.height !== h) { cv.width = w; cv.height = h; } V = H*w/h; }
let fil = '';
function frame(T, seg) {
  size(); let i = seg.findIndex(s => T >= s.a && T < s.b); if (i < 0) i = T < seg[0].a ? 0 : seg.length-1; const s = seg[i], t = Math.max(0, T - s.a), d = s.b - s.a, pulse = Math.pow(1 - (T*2.2 % 1), 2), z = (1 + .07*(1-out(t/.35)))*(1 + .035*t/Math.max(2, d));
  X.setTransform(1, 0, 0, 1, 0, 0); X.globalAlpha = 1; paleta(s.half && i % 2 && s.scene !== 'corre' && s.scene !== 'queda');   // preto e branco trocados na segunda metade, o rosa fica
  const k = cv.height/H; X.setTransform(k*z, 0, 0, k*z, cv.width/2*(1-z), cv.height/2*(1-z)); S[s.scene]({ T, t, p: cl(t/d), n: i, words: s.words, line: s.line, half: s.half, beat: Math.max(pulse*.6, Math.min(1, level)) });
  X.setTransform(1, 0, 0, 1, 0, 0); X.globalAlpha = 1;
  if (t < .16) { X.globalAlpha = .35*(1 - t/.16); X.drawImage(cv, 14, 0); X.drawImage(cv, -14, 0); X.globalAlpha = 1; }   // rastro curto no corte
  X.fillStyle = X.createPattern(grain, 'repeat'); X.save(); const gx = Math.random()*256; X.translate(-gx, -gx); X.fillRect(0, 0, cv.width + 256, cv.height + 256); X.restore();
}
window.LETRA = { frame, roteiro, cv, cenas: Object.keys(S) };

// ---------- o que esta tocando (escrito pelo SQL OS) ----------
let key = '', seg = null, on = false, last = 0;
window.AGORA = d => { A = d; const k = d.song + '|' + d.artist + '|' + (d.lines || []).length + '|' + Math.round(d.len || 0); if (k !== key) { key = k; seg = d.song && d.lines.length ? roteiro(d) : null; } window.TOCANDO = d.playing ? d.song : ''; };
const old = () => { const s = document.createElement('script'); s.src = 'agora.js?' + Date.now(); s.onload = s.onerror = () => s.remove(); document.head.appendChild(s); };
function poll() { fetch('agora.js', { cache: 'no-store' }).then(r => r.ok ? r.text() : '').then(t => { const a = t.indexOf('{'); if (a >= 0) AGORA(JSON.parse(t.slice(a, t.lastIndexOf('}') + 1))); }).catch(old); }
if (!window.LETRA_TESTE) { poll(); setInterval(poll, 700); requestAnimationFrame(function draw(now) {
  requestAnimationFrame(draw); const go = !!(A && A.playing && seg && seg.length && (Date.now() - A.start)/1000 < (A.len > 5 ? A.len : 240) + 4); if (go !== on) { on = go; cv.style.opacity = go ? 1 : 0; window.LETRA_LIGADA = go; } if (!go || now - last < 32) return; last = now; frame((Date.now() - A.start)/1000, seg);
}); }
})();
