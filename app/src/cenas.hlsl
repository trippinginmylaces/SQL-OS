// Cenas do SQL OS Fundo, desenhadas pela placa de video. Cada cena e uma funcao "cena_<nome>".
cbuffer K : register(b0) { float2 res; float t; float amp; float3 cor; float escuro; float4 rel; float tem; float3 nada; };
Texture2D fundo : register(t0); Texture2D hora : register(t1); SamplerState S : register(s0);
struct V { float4 p : SV_Position; float2 uv : TEXCOORD0; };
V vs(uint i : SV_VertexID) { V o; o.uv = float2((i << 1) & 2, i & 2); o.p = float4(o.uv * float2(2, -2) + float2(-1, 1), 0, 1); return o; }

float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y); }
float fbm(float2 p) { float a = .5, s = 0; for (int i = 0; i < 4; i++) { s += a * noise(p); p = p * 2.03 + 17; a *= .5; } return s; }
float3 gira(float3 c, float a) { float3 k = .57735; return c * cos(a) + cross(k, c) * sin(a) + k * dot(k, c) * (1 - cos(a)); }
float4 fim(float3 c, float2 px) { return float4(saturate(c + (hash(px + frac(t) * 91.7) - .5) * .014), 1); }

// a cena pronta (ou o video) com o escurecimento e o relogio por cima
float4 cena_junta(V i) : SV_Target {
  float3 c = fundo.Sample(S, i.uv).rgb * (1 - escuro);
  if (tem > .5) { float2 q = (i.uv - rel.xy) / rel.zw; if (all(q >= 0) && all(q <= 1)) { float4 h = hora.SampleLevel(S, q, 0); c = c * (1 - h.a) + h.rgb; } }
  return float4(c, 1);
}

// Seda: cores que se misturam devagar
float4 cena_seda(V i) : SV_Target {
  float2 p = i.uv * float2(res.x / res.y, 1) * 1.05; float s = t * .045;
  float2 a = float2(fbm(p + s), fbm(p + float2(5.2, 1.3) - s * .8)); float2 b = float2(fbm(p + 2.2 * a + float2(1.7, 9.2) + s * .7), fbm(p + 2.2 * a + float2(8.3, 2.8) - s * .6));
  float f = fbm(p + 2.4 * b); float3 c1 = cor, c2 = gira(cor, .95), c3 = gira(cor, -.85);
  float3 c = lerp(c1 * .42, c1 * 1.08, smoothstep(.22, .60, f)); c = lerp(c, c2 * 1.1, smoothstep(.34, .66, a.y) * .9); c = lerp(c, lerp(c3, float3(1, .55, .62), .45) * 1.1, smoothstep(.42, .70, b.x) * .85);
  float dobra = smoothstep(.0, .5, abs(frac(f * 3.2 + b.y) - .5)); c *= .80 + .26 * dobra + .12 * amp; c += smoothstep(.62, .85, f) * .16;
  return fim(c * (1 - .25 * length(i.uv - .5)), i.p.xy);
}

// Aurora: cortinas de luz sobre um ceu escuro
float4 cena_aurora(V i) : SV_Target {
  float2 uv = i.uv; float a = res.x / res.y; float3 c = lerp(float3(.010, .018, .050), float3(.020, .060, .090), uv.y); float2 g = i.uv * float2(a, 1) * 90; float r = hash(floor(g));
  c += step(.985, r) * smoothstep(.28, 0, length(frac(g) - .5)) * (.35 + .5 * sin(t * (.6 + r) + r * 90) * .5) * (1 - uv.y);
  for (int k = 0; k < 4; k++) {
    float n = k; float x = uv.x * a * (1.0 + n * .22) + n * 3.1; float y0 = .52 - n * .085 + .16 * (noise(float2(x * 1.3 + t * .05, n * 7)) - .5) + .05 * sin(x * 2.1 + t * .16 + n);
    float d = y0 - uv.y; float cort = smoothstep(-.015, .02, d) * exp(-max(d, 0) * (4.2 - n * .4)); float raio = .45 + .55 * noise(float2(x * 16 + t * .22, t * .10 + n)); raio *= .6 + .4 * noise(float2(x * 55 - t * .3, n));
    float3 luz = lerp(cor, gira(cor, 1.1 + n * .15), saturate(d * 2.4)); c += luz * cort * raio * (.62 - n * .09) * (1 + .7 * amp);
  }
  float serra = .86 + .05 * noise(float2(uv.x * a * 3, 2)) + .02 * noise(float2(uv.x * a * 13, 5)); c = lerp(c, float3(.004, .010, .018), smoothstep(serra - .002, serra + .002, uv.y));
  return fim(c, i.p.xy);
}

// Ondas: camadas suaves, uma na frente da outra
float4 cena_ondas(V i) : SV_Target {
  float a = res.x / res.y; float2 uv = i.uv; float3 topo = lerp(gira(cor, -.55), 1, .42), c = lerp(topo, lerp(cor, 1, .20), uv.y * 1.1); c += .10 * smoothstep(.42, 0, distance(uv * float2(a, 1), float2(.74 * a, .22)));
  for (int k = 0; k < 6; k++) {
    float n = k, x = uv.x * a; float y = .30 + n * .118 + .040 * sin(x * (1.5 + n * .22) + t * (.16 + n * .045) + n * 1.9) + .022 * sin(x * (3.4 - n * .2) - t * (.21 + n * .02) + n * 4.1) * (1 + 1.5 * amp);
    float d = uv.y - y; float3 m = lerp(lerp(cor, 1, .16), gira(cor, .55) * .24, (n + 1) / 6.5); m += .16 * exp(-max(d, 0) * 26); c *= 1 - .22 * exp(-max(-d, 0) * 34) * step(d, 0); c = lerp(c, m, smoothstep(-.0012, .0012, d));
  }
  return fim(c, i.p.xy);
}

// Chuva: noite, luzes fora de foco e gotas caindo
float4 cena_chuva(V i) : SV_Target {
  float a = res.x / res.y; float2 uv = i.uv, q = uv * float2(a, 1); float3 c = lerp(float3(.012, .022, .040), float3(.030, .050, .075), uv.y);
  float ch = .72; float esp = uv.y > ch ? 2 * ch - uv.y : uv.y; float2 l = float2(q.x + (uv.y > ch ? (noise(float2(q.x * 9, uv.y * 60 - t * .9)) - .5) * .06 : 0), esp); float forca = uv.y > ch ? .40 * (1 - (uv.y - ch) * 1.8) : 1;
  for (int k = 0; k < 16; k++) { float n = k; float2 o = float2(hash(float2(n, 1.7)) * a, .30 + .38 * hash(float2(n, 5.1))); float r = .018 + .042 * hash(float2(n, 9.3)); float3 m = gira(lerp(cor, float3(1, .62, .30), step(.45, hash(float2(n, 3.3)))), (hash(float2(n, 6.1)) - .5) * .9);
    float d = distance(l, o); c += m * forca * (smoothstep(r, r * .82, d) * .20 + exp(-d * 13) * .10) * (.75 + .25 * sin(t * .5 + n * 2.3) + .5 * amp); }
  for (int j = 0; j < 4; j++) { float n = j, z = 26 + n * 22; float2 g = float2((q.x + uv.y * .06) * z, uv.y * (1.7 + n * .55) + t * (2.3 - n * .28) + hash(float2(floor((q.x + uv.y * .06) * z), n)) * 9); float r = hash(floor(g) + n * 17); float2 f = frac(g);
    c += lerp(float3(.62, .76, .92), cor, .25) * step(.52, r) * smoothstep(.10, 0, abs(f.x - .5)) * smoothstep(.0, .55, f.y) * smoothstep(.62, .55, f.y) * (.26 - n * .045); }
  if (uv.y > ch) { float2 g = float2(q.x * 15, (uv.y - ch) * 34), id = floor(g); float r = hash(id), v = frac(t * (.6 + .5 * r) + r * 7); float2 f = (frac(g) - .5) * float2(1, 1.5); float d = length(f); c += .16 * smoothstep(.05, 0, abs(d - v * .42)) * (1 - v) * step(.35, r); }
  return fim(c * (1 - .35 * dot(uv - .5, uv - .5)), i.p.xy);
}

// Estrelas: ceu com poeira e estrela cadente
float4 cena_estrelas(V i) : SV_Target {
  float a = res.x / res.y; float2 uv = i.uv, q = uv * float2(a, 1); q += float2(t * .0016, 0); float2 m = float2(q.x * .82 + q.y * .57, -q.x * .57 + q.y * .82);
  float faixa = exp(-pow((m.y - .02 - .10 * fbm(m * 1.6)) * 2.7, 2)); float po = fbm(m * 3.1 + 4), es = fbm(m * 5.3 + 11); float3 c = float3(.008, .011, .030) + cor * .05 * (1 - uv.y);
  c += lerp(cor, gira(cor, .8), po) * faixa * pow(po, 1.6) * .62; c *= 1 - .75 * faixa * smoothstep(.46, .66, es); c += float3(1, .86, .72) * faixa * pow(po, 3.5) * .35;
  for (int k = 0; k < 3; k++) { float z = 46 + k * 48; float2 g = q * z, id = floor(g); float r = hash(id + k * 13.7); float2 o = .5 + (float2(hash(id + 2.1), hash(id + 8.8)) - .5) * .6; float b = step(.90 - .05 * k - .10 * faixa, r); float d = length(frac(g) - o);
    float br = .45 + .55 * hash(id + 5); c += lerp(float3(.75, .85, 1), float3(1, .84, .70), hash(id + 9)) * b * smoothstep(.16, 0, d) * br * (.72 + .28 * sin(t * (.8 + 2 * r) + r * 60)) * (1 - .22 * k); }
  float n = floor(t / 7), v = frac(t / 7) * 7; if (v < 1) { float2 ini = float2(hash(float2(n, 1)) * a * .7 + .15 * a, .08 + .30 * hash(float2(n, 2))), dir = normalize(float2(1, .42)); float2 e = uv * float2(a, 1) - ini; float s = dot(e, dir), h = abs(dot(e, float2(-dir.y, dir.x))), cab = v * .75; c += smoothstep(.0022, 0, h) * smoothstep(cab - .20, cab, s) * step(s, cab) * (1 - v) * 1.4; }
  float mt = .90 + .04 * noise(float2(uv.x * a * 2.4, 3)) + .014 * noise(float2(uv.x * a * 9, 7)); c = lerp(c, float3(.004, .005, .012), smoothstep(mt - .0015, mt + .0015, uv.y));
  return fim(c * (1 + .35 * amp), i.p.xy);
}

// Fogo: chamas de desenho e brasas
float3 fogo(float h) { float3 c = lerp(float3(.10, .01, 0), float3(.80, .13, .03), smoothstep(.12, .42, h)); c = lerp(c, float3(.98, .42, .06), smoothstep(.40, .62, h)); return lerp(c, float3(1, .86, .38), smoothstep(.62, .86, h)); }
float4 cena_fogo(V i) : SV_Target {
  float a = res.x / res.y; float2 uv = i.uv; float2 q = float2(uv.x * a, uv.y); float up = t * (.55 + .35 * amp); float2 f = float2(q.x * 4.6, q.y * 2.5 + up * 1.3); float wa = fbm(f * .8 + 3), n = fbm(float2(f.x + wa * 2.4 + sin(q.y * 9 - t * 1.4) * .22, f.y + wa));
  float cr = 1 - abs(2 * frac(n * 2.6) - 1); float3 c = fogo(.24 + .62 * pow(max(cr, 0), 1.8) * (.75 + .5 * q.y) + .10 * amp); c *= .22 + .95 * smoothstep(-.10, 1.05, uv.y + (n - .5) * .7);
  for (int k = 0; k < 3; k++) { float s = 11 + k * 7.0; float2 g = float2(uv.x * a + sin(uv.y * 5 + t * .7 + k) * .03, uv.y + t * (.10 + .035 * k) * (1 + .5 * amp)) * s, id = floor(g); float r = hash(id + k * 31.0); float2 o = (float2(hash(id + 3.1), hash(id + 7.7)) - .5) * .6;
    c += float3(1, .55, .16) * step(.86, r) * smoothstep(.075, 0, length(frac(g) - .5 - o)) * (.55 + .45 * sin(t * 6 + r * 40)) * (.35 + uv.y); }
  return fim(c * (1 - .32 * smoothstep(.93, 1, uv.y)), i.p.xy);
}
