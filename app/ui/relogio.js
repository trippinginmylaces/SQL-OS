// Relogio que vale para qualquer papel de parede. O mesmo arquivo desenha na previa dos ajustes e por cima das paginas (o motor manda ele para la).
// c = linhas relogio* do fundo.txt; u = unidade de 1% da altura da tela
const SQLREL = (() => {
  const num = (v, d, a, b) => { const n = parseFloat(v); return Math.min(b, Math.max(a, isFinite(n) ? n : d)); }, p2 = v => String(v).padStart(2, '0'), cor = (v, d) => /^#[0-9a-f]{6}$/i.test(v || '') ? v : d;
  const redonda = c => !c.relogio_fonte || c.relogio_fonte === 'iOS', fonte = c => `"${redonda(c) ? 'Segoe UI' : String(c.relogio_fonte).replace(/[^\w ]/g, '')}","Segoe UI",sans-serif`, estilo = c => c.relogio || 'tema';
  // numeros proprios, de ponta redonda: caractere | largura | caminho. O motor (palco.rs) le esta mesma tabela.
  const DIG = `0|52|M 26 0 C 43 0 52 19 52 50 C 52 81 43 100 26 100 C 9 100 0 81 0 50 C 0 19 9 0 26 0 Z
1|22|M 0 19 L 22 0 L 22 100
2|50|M 1 28 C 1 11 11 0 25 0 C 39 0 49 11 49 27 C 49 38 44 45 36 54 L 0 100 L 50 100
3|51|M 3 20 C 6 7 14 0 26 0 C 39 0 48 10 48 23 C 48 37 39 46 26 46 L 18 46 M 26 46 C 42 46 51 57 51 73 C 51 89 41 100 26 100 C 12 100 3 92 0 78
4|54|M 40 100 L 40 0 L 0 71 L 54 71
5|51|M 46 0 L 9 0 L 5 47 C 10 39 17 35 26 35 C 41 35 51 48 51 66 C 51 87 40 100 25 100 C 12 100 3 92 0 79
6|52|M 47 17 C 43 6 36 0 27 0 C 9 0 0 21 0 55 C 0 84 9 100 26 100 C 42 100 52 87 52 69 C 52 51 42 39 27 39 C 12 39 0 50 0 67
7|49|M 0 0 L 49 0 L 15 100
8|52|M 26 46 C 13 46 4 37 4 23 C 4 10 13 0 26 0 C 39 0 48 10 48 23 C 48 37 39 46 26 46 C 11 46 0 57 0 73 C 0 89 11 100 26 100 C 41 100 52 89 52 73 C 52 57 41 46 26 46 Z
9|52|M 5 83 C 9 94 16 100 25 100 C 43 100 52 79 52 45 C 52 16 43 0 26 0 C 10 0 0 13 0 31 C 0 49 10 61 25 61 C 40 61 52 50 52 33
:|0|M 0 27 L 0 27.1 M 0 73 L 0 73.1`;
  const TAB = {}; for (const l of DIG.split('\n')) { const [a, w, d] = l.trim().split('|'); TAB[a] = [+w, d.split(' ')]; }
  // caminho com a tinta em 0..w por 0..h (100 = altura normal); s = grossura da caneta
  function numeros(t, peso, alto, fixo) {
    const s = 5 + (peso - 200) * 17 / 700, kx = (100 - s) / 100 * 1.2, h = 100 * alto, ky = (h - s) / 100; let x = s / 2, d = '';
    for (const ch of t) { const g = TAB[ch]; if (!g) continue; const cel = fixo && ch !== ':' ? 54 : g[0], dx = x + (cel - g[0]) / 2 * kx; let y = false; for (const k of g[1]) { if (/[A-Z]/.test(k)) d += k; else { d += (y ? k * ky + s / 2 : k * kx + dx).toFixed(2) + ' '; y = !y; } } x += cel * kx + s + 9; }
    return { d, w: x - 9 - s / 2, h, s };
  }
  let serie = 0;
  const risco = (n, c, w) => `<path d="${n.d}" fill="none" stroke="${c}" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round"/>`;
  const brilho = i => `<linearGradient id="${i}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".95"/><stop offset=".5" stop-color="#fff" stop-opacity=".4"/><stop offset="1" stop-color="#fff" stop-opacity=".85"/></linearGradient>`;
  function vidrado(n, c) { const i = 'sqv' + ++serie, r = `x="-5" y="-5" width="${n.w + 10}" height="${n.h + 10}"`; return `<defs><mask id="${i}" maskUnits="userSpaceOnUse" ${r}>${risco(n, '#fff', n.s)}${risco(n, '#000', n.s - 2.4)}</mask>${brilho(i + 'g')}</defs><g opacity=".42">${risco(n, c, n.s)}</g><rect ${r} fill="url(#${i}g)" mask="url(#${i})"/>`; }
  function partes(c, n) {
    const h = c.relogio_12 === '1' ? n.getHours() % 12 || 12 : n.getHours(), d = n.toLocaleDateString('pt-BR', { weekday: 'long' });
    return { h: c.relogio_12 === '1' ? String(h) : p2(h), m: p2(n.getMinutes()), s: p2(n.getSeconds()), dia: d[0].toUpperCase() + d.slice(1), data: n.toLocaleDateString('pt-BR', { day: 'numeric', month: 'long' }) };
  }
  const el = (t, css, x) => { const e = document.createElement(t); e.style.cssText = css; if (x != null) e.textContent = x; return e; };
  function monta(c, u, n) {
    n = n || new Date(); const est = estilo(c) === 'tema' ? 'lado' : estilo(c), k = num(c.relogio_tam, 100, 40, 200) / 100, z = v => `calc(${(v * k).toFixed(3)} * ${u})`, base = cor(c.relogio_base, '#FFFFFF'), tinta = cor(c.relogio_cor, '#FFFFFF'), peso = num(c.relogio_peso, 700, 200, 900), seg = c.relogio_seg === '1', data = c.relogio_data !== '0', q = partes(c, n), centro = est !== 'lado', vidro = c.relogio_vidro === '1', alto = num(c.relogio_alto, 100, 100, 220) / 100, limpo = c.relogio_sombra === '0', luz = f => limpo ? 'none' : `drop-shadow(0 0 ${z(f)} rgba(0,0,0,${vidro ? .3 : .45}))`;
    const e = el('div', `position:absolute;white-space:nowrap;pointer-events:none;font-family:${fonte(c)};font-variant-numeric:tabular-nums;color:${base};opacity:${num(c.relogio_opac, 100, 15, 100) / 100};text-align:${centro ? 'center' : 'left'};text-shadow:${limpo ? 'none' : `0 0 ${z(2.2)} rgba(0,0,0,.5),0 0 ${z(.7)} rgba(0,0,0,.35)`};line-height:1`);
    const grande = (x, t, cr) => {
      if (!redonda(c)) return el('div', `font-size:${z(t)};font-weight:${peso};line-height:.9;letter-spacing:-.045em;color:${cr}`, x);
      const a = numeros(x, peso, alto, seg), f = .0072 * t, b = el('div', `width:${z(a.w * f)};height:${z(a.h * f)};margin:${z(.09 * t)} ${centro ? 'auto' : 0};filter:${luz(.9)}`); b.innerHTML = `<svg viewBox="0 0 ${a.w} ${a.h}" width="100%" height="100%" style="display:block;overflow:visible">${vidro ? vidrado(a, cr) : risco(a, cr, a.s)}</svg>`; return b;
    }, dt = m => el('div', `font-size:${z(2.8)};font-weight:600;margin:${m}`, `${q.dia}, ${q.data}`);
    if (est === 'lado') { e.append(grande(q.h, 17, base), grande(q.m, 17, tinta)); if (seg) e.append(grande(q.s, 17, base)); if (data) e.append(el('div', `font-size:${z(2.7)};font-weight:700;margin:${z(2.6)} 0 0 ${z(.6)};line-height:1.35`, q.dia), el('div', `font-size:${z(2.1)};font-weight:600;margin-left:${z(.6)};line-height:1.35`, q.data)); }
    else if (est === 'ponteiros') {
      // mostrador do widget Relogio: disco, 12 numeros, ponteiros de ponta redonda
      const claro = parseInt(base.slice(1, 3), 16) * .3 + parseInt(base.slice(3, 5), 16) * .59 + parseInt(base.slice(5, 7), 16) * .11 > 128, tin = vidro || !claro ? '#FFFFFF' : '#0B0B0D', dest = cor(c.relogio_cor, '#FF9500'), i = 'sqv' + ++serie;
      const g = (a, r1, r2, w, cr, o) => { const s = Math.sin(a * Math.PI / 180), k = -Math.cos(a * Math.PI / 180); return `<line x1="${50 + s * r1}" y1="${50 + k * r1}" x2="${50 + s * r2}" y2="${50 + k * r2}" stroke="${cr}" stroke-width="${w}" stroke-linecap="round" opacity="${o || 1}"/>`; };
      let t = `<defs>${brilho(i)}</defs><circle cx="50" cy="50" r="50" fill="${base}" opacity="${vidro ? .26 : 1}"/>${vidro ? `<circle cx="50" cy="50" r="49.6" fill="none" stroke="url(#${i})" stroke-width=".8"/>` : ''}`; for (let i = 0; i < 60; i++) t += g(i * 6, 45.4, 47.4, .7, tin, i % 5 ? .3 : .9);
      for (let i = 1; i < 13; i++) { const a = numeros(String(i), 400 + (peso - 200) * .5, 1, false), f = .083; t += `<g transform="translate(${50 + Math.sin(i * Math.PI / 6) * 37.5 - a.w * f / 2} ${50 - Math.cos(i * Math.PI / 6) * 37.5 - 50 * f}) scale(${f})">${risco(a, tin, a.s)}</g>`; }
      const mi = n.getMinutes(), ho = (n.getHours() % 12) * 30 + mi / 2, b = el('div', `width:${z(32)};height:${z(32)};margin:0 auto;filter:${luz(1)}`); for (const [a, r] of [[ho, 25], [mi * 6, 41]]) t += g(a, 0, 9, 1.6, tin) + g(a, 9, r, 4.2, tin); t += `<circle cx="50" cy="50" r="2.5" fill="${tin}"/>`; if (seg) t += g(n.getSeconds() * 6, -8, 45, .9, dest); t += `<circle cx="50" cy="50" r="1.6" fill="${dest}"/>`;
      b.innerHTML = `<svg viewBox="0 0 100 100" width="100%" height="100%" style="display:block;overflow:visible">${t}</svg>`; e.append(b); if (data) e.append(dt(`${z(2.2)} 0 0`));
    } else { const t = grande(`${q.h}:${q.m}${seg ? ':' + q.s : ''}`, 20, tinta); if (data && est === 'linha') e.append(dt(`0 0 ${z(.2)}`)); e.append(t); if (data && est === 'baixo') e.append(dt(`${z(.6)} 0 0`)); }
    return e;
  }
  const livre = c => c.relogio_x != null && c.relogio_x !== '' && c.relogio_y != null && c.relogio_y !== '';
  // lugar: o meio do relogio em % da tela, sem deixar sair pela borda
  function poe(e, c, lw, lh) {
    const w = e.offsetWidth / lw * 100, h = e.offsetHeight / lh * 100, cx = estilo(c) === 'linha' || estilo(c) === 'baixo'; let x, y; if (livre(c)) { x = num(c.relogio_x, 50, 0, 100); y = num(c.relogio_y, 50, 0, 100); } else { const o = c.relogio_pos && c.relogio_pos !== 'livre' ? c.relogio_pos : cx ? 'centro' : 'esq'; x = o === 'dir' ? 96.4 - w / 2 : o === 'centro' ? 50 : 3.6 + w / 2; y = cx ? 9 + h / 2 : 50; }
    x = w >= 100 ? 50 : Math.min(100 - w / 2, Math.max(w / 2, x)); y = h >= 100 ? 50 : Math.min(100 - h / 2, Math.max(h / 2, y)); e.style.left = `${x - w / 2}%`; e.style.top = `${y - h / 2}%`; return [x, y];
  }
  return { monta, poe, livre, estilo, num, cor, fonte };
})();
