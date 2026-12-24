// Parte que roda dentro da pagina usada como fundo. Se ela ja tem relogio (#clock), da para mudar o dela sem perder o visual.
window.__sqrel || (window.__sqrel = (() => {
  let c = {}, meu = null, antes = '', folha = null; const R = SQLREL, DELA = '#clock,#clipe .r';
  function desenha(forca) {
    if (!meu) return; const n = new Date(), m = c.relogio_seg === '1' ? Math.floor(n / 1000) : Math.floor(n / 60000); if (!forca && m === antes) return; antes = m;
    const e = R.monta(c, '1vh', n); e.id = 'sqlrel'; e.style.position = 'fixed'; meu.replaceWith(e); meu = e; R.poe(e, c, innerWidth, innerHeight);
  }
  function aplica(novo) {
    c = novo; if (!folha) { folha = document.createElement('style'); document.documentElement.appendChild(folha); } const tema = R.estilo(c) === 'tema'; if (meu) { meu.remove(); meu = null; }
    if (tema) {
      const s = [], k = R.num(c.relogio_tam, 100, 40, 200) / 100, livre = R.livre(c); folha.textContent = '';
      if (livre || c.relogio_tam) { const d = document.querySelector('#clock'), w = d ? d.offsetWidth * k / innerWidth * 50 : 10, h = d ? d.offsetHeight * k / innerHeight * 50 : 20, lim = (v, a) => a >= 50 ? 50 : Math.min(100 - a, Math.max(a, v)); s.push(livre ? `left:${lim(R.num(c.relogio_x, 50, 0, 100), w)}%;top:${lim(R.num(c.relogio_y, 50, 0, 100), h)}%;right:auto;bottom:auto;transform:translate(-50%,-50%) scale(${k})` : `transform:translateY(-50%) scale(${k});transform-origin:left center`); }
      if (c.relogio_fonte) s.push(`font-family:${R.fonte(c)}`); if (c.relogio_opac) s.push(`opacity:${R.num(c.relogio_opac, 100, 15, 100) / 100}`); if (c.relogio_base) s.push(`color:${R.cor(c.relogio_base, '#FFFFFF')}`); if (c.relogio_sombra === '0') s.push('text-shadow:none');
      let t = s.length ? `${DELA}{${s.map(x => x.replace(/;/g, '!important;')).join('!important;')}!important}` : ''; if (c.relogio_cor) t += `#m,#clipe .r u{color:${R.cor(c.relogio_cor, '#FFFFFF')}!important}`; if (c.relogio_peso) t += `#time,#clipe .r b,#clipe .r u{font-weight:${R.num(c.relogio_peso, 700, 200, 900)}!important}`; if (c.relogio_data === '0') t += '#date,#rule,#clipe .r i,#clipe .r s{display:none!important}'; folha.textContent = t; return;
    }
    // na frente do fundo, atras do que a pagina puser em tela cheia
    folha.textContent = `${DELA}{display:none!important}#sqlrel{z-index:40}#clipe.on~#sqlrel{z-index:61}`; if (R.estilo(c) === 'nao') return; meu = document.createElement('div'); document.body.appendChild(meu); desenha(true);
  }
  setInterval(desenha, 500); addEventListener('resize', () => { if (c.relogio || R.livre(c) || c.relogio_tam) aplica(c); }); return aplica;
})());
