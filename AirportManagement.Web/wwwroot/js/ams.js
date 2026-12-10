/* =====================================================================
   Airport Management — web istemci betiği
   • 10 dil (TR, EN, AR-RTL, ES, IT, FR, RU, DE, NL, KO) — DOM çevirisi, Türkçe kaynak metin
   • 22 para birimi — fiyatlar TRY saklanır, TCMB kuruyla (API: /api/currencies) gösterilir
   • Havalimanı otomatik tamamlama (API: /api/airports?q=)
   • Uçuş sonuç filtreleri, koltuk haritası, canlı pano, yönetim paneli (DevExtreme)
   ===================================================================== */
(() => {
'use strict';
const $ = s => document.querySelector(s), $$ = s => [...document.querySelectorAll(s)];
const esc = v => String(v ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const pad = n => String(n).padStart(2, '0');
const API = (document.body.dataset.api || '').replace(/\/$/, '');
const store = { get: k => { try { return localStorage.getItem(k) } catch { return null } }, set: (k, v) => { try { localStorage.setItem(k, v) } catch {} } };

/* ---------- dil ---------- */
const LANGS = [['tr','Türkçe','TR'],['en','English','EN'],['ar','العربية','AR'],['es','Español','ES'],['it','Italiano','IT'],['fr','Français','FR'],['ru','Русский','RU'],['de','Deutsch','DE'],['nl','Nederlands','NL'],['ko','한국어','KO']];
const LOC = {tr:'tr-TR',en:'en-GB',ar:'ar-u-nu-latn',es:'es-ES',it:'it-IT',fr:'fr-FR',ru:'ru-RU',de:'de-DE',nl:'nl-NL',ko:'ko-KR'};
const CULTURE = {tr:'tr-TR',en:'en-GB',ar:'ar-SA',es:'es-ES',it:'it-IT',fr:'fr-FR',ru:'ru-RU',de:'de-DE',nl:'nl-NL',ko:'ko-KR'};
let LANG = 'tr', CURR = 'TRY';
const loc = () => LOC[LANG];
const DICT = window.__DICT || {};
const EXACT = new Set(['zarif','kapınız.','Dünyaya açılan','Ara']);
const KEYS = Object.keys(DICT).filter(k => k.length > 1 && !EXACT.has(k)).sort((a, b) => b.length - a.length);
const reEsc = s => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
let RX = null;
const rx = () => RX || (RX = new RegExp('(?<![\\p{L}\\p{N}])(' + KEYS.map(reEsc).join('|') + ')(?![\\p{L}\\p{N}])', 'gu'));
const tr = s => {
  if (LANG === 'tr' || s == null) return s;
  const str = String(s), k = str.replace(/\s+/g, ' ').trim();
  if (!k) return str;
  const d = DICT[k];
  if (d && d[LANG] != null) return str.replace(str.trim(), d[LANG]);
  return str.replace(rx(), m => { const e = DICT[m]; return e && e[LANG] != null ? e[LANG] : m });
};
const t = (k, ...a) => tr(k).replace(/\{(\d)\}/g, (_, i) => a[i] ?? '');
window.amsT = t;

const ORIG = new WeakMap(), ATTRS = ['placeholder', 'aria-label', 'title'];
const skip = n => { const p = n.nodeType === 3 ? n.parentElement : n; return !p || !!p.closest('script,style,code,.notr,.dx-widget') };
const trNode = n => {
  if (skip(n)) return;
  if (n.nodeType === 3) {
    if (!ORIG.has(n)) { if (!/[A-Za-zÇĞİÖŞÜçğıöşü]/.test(n.nodeValue)) return; ORIG.set(n, n.nodeValue) }
    const v = tr(ORIG.get(n)); if (n.nodeValue !== v) n.nodeValue = v; return;
  }
  ATTRS.forEach(a => {
    if (!n.hasAttribute(a)) return;
    const key = 'o' + a.replace(/-./g, m => m[1].toUpperCase());
    if (!(key in n.dataset)) n.dataset[key] = n.getAttribute(a);
    const v = tr(n.dataset[key]); if (n.getAttribute(a) !== v) n.setAttribute(a, v);
  });
};
let OBS;
const trTree = root => {
  if (root.nodeType === 3) trNode(root);
  else if (root.nodeType === 1) { trNode(root); const w = document.createTreeWalker(root, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT); let n; while (n = w.nextNode()) trNode(n) }
  OBS && OBS.takeRecords();
};
OBS = new MutationObserver(ms => {
  if (LANG === 'tr') { ms.forEach(m => { if (m.type === 'characterData') ORIG.delete(m.target) }); return }
  for (const m of ms) {
    if (m.type === 'characterData') { ORIG.set(m.target, m.target.nodeValue); trNode(m.target) }
    else m.addedNodes.forEach(n => { if (n.isConnected) trTree(n) });
  }
  OBS.takeRecords();
});
OBS.observe(document.body, { childList: true, subtree: true, characterData: true });

/* ---------- para birimi ---------- */
let RATES = { TRY: 1 }, RATE_DATE = '';
const CURS = ['TRY','USD','EUR','GBP','CHF','JPY','KRW','CNY','RUB','SAR','AED','QAR','KWD','AZN','KZT','CAD','AUD','SEK','NOK','DKK','RON','PKR'];
const money = (tryAmount, opt = {}) => {
  const r = RATES[CURR] || 1, v = tryAmount / r, big = Math.abs(v) >= 1e6 && opt.compact;
  try {
    return new Intl.NumberFormat(loc(), { style: 'currency', currency: CURR, notation: big ? 'compact' : 'standard',
      maximumFractionDigits: big ? 2 : (['JPY','KRW','KZT','PKR'].includes(CURR) || v >= 100 ? 0 : 2), minimumFractionDigits: 0 }).format(v);
  } catch { return v.toFixed(0) + ' ' + CURR }
};
window.amsMoney = money;
const curName = c => { try { return new Intl.DisplayNames([loc()], { type: 'currency' }).of(c) } catch { return c } };
const curSym = c => { try { return new Intl.NumberFormat(loc(), { style: 'currency', currency: c, currencyDisplay: 'narrowSymbol' }).formatToParts(0).find(p => p.type === 'currency').value } catch { return c } };
const country = cc => { try { return new Intl.DisplayNames([loc()], { type: 'region' }).of(cc) } catch { return cc } };
const loadRates = async () => {
  const cached = store.get('ams.rates');
  if (cached) { try { const c = JSON.parse(cached); if (Date.now() - c.at < 6 * 3600e3) { RATES = c.rates; RATE_DATE = c.date; return } } catch {} }
  try {
    const r = await fetch(API + '/api/currencies', { headers: { Accept: 'application/json' } });
    if (!r.ok) return;
    const j = await r.json();
    RATES = Object.fromEntries(j.rates.map(x => [x.code, x.rateToTry])); RATES.TRY = 1;
    RATE_DATE = j.rateDate;
    store.set('ams.rates', JSON.stringify({ at: Date.now(), rates: RATES, date: RATE_DATE }));
  } catch { /* API'ye ulaşılamazsa TRY gösterilir */ }
};

/* ---------- biçimlendirme: fiyat, tarih, süre, ülke ---------- */
const fmtDur = m => `${Math.floor(m / 60)} sa ${m % 60} dk`;
const formatAll = (root = document) => {
  root.querySelectorAll('[data-try]').forEach(el => el.textContent = money(Number(el.dataset.try), { compact: el.hasAttribute('data-compact') }));
  root.querySelectorAll('[data-dt]').forEach(el => {
    const d = new Date(el.dataset.dt); if (isNaN(d)) return;
    const f = el.dataset.fmt || 'dm';
    el.textContent = f === 'hm' ? pad(d.getHours()) + ':' + pad(d.getMinutes())
      : f === 'd' ? d.toLocaleDateString(loc(), { day: 'numeric', month: 'long', weekday: 'long' })
      : f === 'date' ? d.toLocaleDateString(loc(), { day: '2-digit', month: 'short', year: 'numeric' })
      : d.toLocaleDateString(loc(), { day: '2-digit', month: 'short' }) + ' ' + pad(d.getHours()) + ':' + pad(d.getMinutes());
  });
  root.querySelectorAll('[data-min]').forEach(el => el.textContent = fmtDur(Number(el.dataset.min)));
  root.querySelectorAll('[data-cc]').forEach(el => el.textContent = country(el.dataset.cc));
  root.querySelectorAll('[data-num]').forEach(el => el.textContent = Number(el.dataset.num).toLocaleString(loc()));
};

/* ---------- seçiciler ---------- */
const pickers = () => {
  const lb = $('#langBtn'), cb = $('#curBtn'); if (!lb) return;
  lb.innerHTML = `<i class="bi bi-translate"></i><span>${LANGS.find(l => l[0] === LANG)[2]}</span><i class="bi bi-chevron-down"></i>`;
  cb.innerHTML = `<b>${esc(curSym(CURR))}</b><span>${CURR}</span><i class="bi bi-chevron-down"></i>`;
  $('#langMenu').innerHTML = LANGS.map(l => `<button class="notr${l[0] === LANG ? ' on' : ''}" data-lang="${l[0]}" lang="${l[0]}" dir="${l[0] === 'ar' ? 'rtl' : 'ltr'}"><span>${l[1]}</span><small>${l[2]}</small></button>`).join('');
  $('#curMenu').innerHTML = `<div class="pm-h notr">${esc(t('Döviz kurları: TCMB, {0}', RATE_DATE ? new Date(RATE_DATE).toLocaleDateString(loc()) : '—'))}</div>` +
    CURS.filter(c => RATES[c]).map(c => `<button class="notr${c === CURR ? ' on' : ''}" data-cur="${c}"><b>${esc(curSym(c))}</b><span>${esc(curName(c))}</span><small>${c}${c === 'TRY' ? '' : ' · ' + (RATES[c] < 1 ? RATES[c].toFixed(4) : RATES[c].toFixed(2)) + ' ₺'}</small></button>`).join('');
};
const fitNav = () => {
  const n = $('#nav'); if (!n) return; n.classList.remove('tight'); if (innerWidth <= 1240) return;
  const w = n.querySelector('.wrap');
  const need = [...w.children].filter(c => getComputedStyle(c).display !== 'none').reduce((a, c) => a + c.getBoundingClientRect().width, 0) + 48;
  const ov = [...n.querySelectorAll('.links a,.tools .btn')].some(x => x.scrollWidth > x.clientWidth + 1);
  if (ov || need > w.clientWidth || w.scrollWidth > w.clientWidth + 1) n.classList.add('tight');
};
const refresh = () => { formatAll(); document.dispatchEvent(new CustomEvent('ams:refresh')) };
const setLang = (l, quiet) => {
  LANG = l; RX = null; document.documentElement.lang = l; document.documentElement.dir = l === 'ar' ? 'rtl' : 'ltr';
  store.set('ams.lang', l); document.cookie = `ams.lang=${CULTURE[l]};path=/;max-age=31536000;samesite=lax`;
  refresh(); trTree(document.body); pickers(); requestAnimationFrame(fitNav);
  if (window.DevExpress && !quiet) { try { DevExpress.localization.locale(CULTURE[l].slice(0, 2)) } catch {} }
};
const setCur = c => { CURR = c; store.set('ams.cur', c); refresh(); pickers(); toast(t('Fiyatlar {0} olarak gösteriliyor.', curName(c)), 'bi-currency-exchange') };
window.amsCurrent = () => ({ lang: LANG, currency: CURR, locale: loc(), rate: RATES[CURR] || 1 });

/* ---------- toast ---------- */
const toast = (msg, icon = 'bi-info-circle') => {
  const box = $('#toasts'); if (!box) return;
  const el = document.createElement('div'); el.className = 'toast';
  el.innerHTML = `<i class="bi ${icon}"></i><div>${esc(tr(msg))}</div>`;
  box.append(el); setTimeout(() => el.remove(), 5200);
};
window.amsToast = toast;

/* ---------- genel tıklamalar ---------- */
document.addEventListener('click', e => {
  const lb = e.target.closest('#langBtn,#curBtn');
  if (lb) { const m = lb.nextElementSibling, o = !m.classList.contains('on'); $$('.pmenu').forEach(x => x.classList.remove('on')); m.classList.toggle('on', o); lb.setAttribute('aria-expanded', o); return }
  const l = e.target.closest('[data-lang]'); if (l) { $$('.pmenu').forEach(x => x.classList.remove('on')); setLang(l.dataset.lang); return }
  const c = e.target.closest('[data-cur]'); if (c) { $$('.pmenu').forEach(x => x.classList.remove('on')); setCur(c.dataset.cur); return }
  if (!e.target.closest('.pick')) $$('.pmenu').forEach(x => x.classList.remove('on'));
  const tb = e.target.closest('[data-toast]'); if (tb) { e.preventDefault(); toast(tb.dataset.toast) }
  const u = e.target.closest('#uchip'); if (u) { const o = $('#ume').classList.toggle('open'); u.setAttribute('aria-expanded', o); return }
  if (!e.target.closest('#ume')) $('#ume')?.classList.remove('open');
  const eye = e.target.closest('[data-eye]'); if (eye) { const i = document.getElementById(eye.dataset.eye); const sh = i.type === 'password'; i.type = sh ? 'text' : 'password'; eye.innerHTML = `<i class="bi bi-eye${sh ? '-slash' : ''}"></i>` }
  const seg = e.target.closest('.seg[data-radio] button'); if (seg) { const g = seg.parentElement; g.querySelectorAll('button').forEach(b => b.classList.toggle('on', b === seg)); const inp = document.getElementById(g.dataset.radio); if (inp) { inp.value = seg.dataset.value; inp.dispatchEvent(new Event('change')) } }
});
addEventListener('keydown', e => { if (e.key === 'Escape') { $$('.pmenu').forEach(x => x.classList.remove('on')); $('#ume')?.classList.remove('open'); $$('.ov.on').forEach(o => o.classList.remove('on')) } });
$('#burger')?.addEventListener('click', () => $('#nav').classList.toggle('open'));
const navS = () => $('#nav')?.classList.toggle('solid', scrollY > 30 || document.body.classList.contains('page'));
addEventListener('scroll', navS, { passive: true }); addEventListener('resize', () => fitNav());

/* ---------- havalimanı otomatik tamamlama (API) ---------- */
const acWire = inp => {
  const hidden = document.getElementById(inp.dataset.ac);
  const labelInp = inp.dataset.label ? document.getElementById(inp.dataset.label) : null;
  const box = document.createElement('div'); box.className = 'ac'; box.setAttribute('role', 'listbox');
  inp.parentElement.style.position = 'relative'; inp.parentElement.append(box);
  inp.setAttribute('autocomplete', 'off'); inp.setAttribute('role', 'combobox');
  let items = [], ix = -1, timer = 0, seq = 0;
  const close = () => { box.classList.remove('on'); ix = -1 };
  const label = a => `${a.city} (${a.iataCode})`;
  const pick = a => { inp.value = label(a); if (hidden) hidden.value = a.iataCode; if (labelInp) labelInp.value = label(a); close() };
  const draw = () => {
    box.innerHTML = items.length ? items.map((a, i) => `<button type="button" role="option" class="${i === ix ? 'on' : ''}" data-i="${i}"><b>${esc(a.iataCode)}</b><span><em>${esc(a.city)}, ${esc(a.countryCode ? country(a.countryCode) : a.country)}</em><small>${esc(a.name)}</small></span></button>`).join('')
      : `<div class="ac-empty">${esc(t('Havalimanı bulunamadı'))}</div>`;
    box.classList.add('on');
  };
  const search = async q => {
    const my = ++seq;
    try {
      const r = await fetch(`${API}/api/airports?q=${encodeURIComponent(q)}&take=8`);
      if (!r.ok || my !== seq) return;
      items = await r.json(); ix = items.length ? 0 : -1; draw();
    } catch { items = []; draw() }
  };
  inp.addEventListener('input', () => { if (hidden) hidden.value = ''; clearTimeout(timer); const q = inp.value.trim(); if (q.length < 2) { close(); return } timer = setTimeout(() => search(q), 180) });
  inp.addEventListener('focus', () => inp.select());
  inp.addEventListener('keydown', e => {
    if (!box.classList.contains('on')) return;
    if (e.key === 'ArrowDown') { ix = Math.min(items.length - 1, ix + 1); draw(); e.preventDefault() }
    else if (e.key === 'ArrowUp') { ix = Math.max(0, ix - 1); draw(); e.preventDefault() }
    else if (e.key === 'Enter' && ix >= 0) { pick(items[ix]); e.preventDefault() }
  });
  box.addEventListener('mousedown', e => { const b = e.target.closest('[data-i]'); if (b) { e.preventDefault(); pick(items[+b.dataset.i]) } });
  inp.addEventListener('blur', () => setTimeout(close, 150));
};

/* ---------- arama formu ---------- */
const searchForm = () => {
  const f = $('#searchForm'); if (!f) return;
  $$('[data-ac]').forEach(acWire);
  $('#swap')?.addEventListener('click', () => {
    const a = $('#from'), b = $('#to'), ha = $('#fromCode'), hb = $('#toCode');
    [a.value, b.value] = [b.value, a.value]; [ha.value, hb.value] = [hb.value, ha.value];
  });
  f.addEventListener('submit', e => {
    if (!$('#fromCode').value || !$('#toCode').value) { e.preventDefault(); toast('Lütfen listeden geçerli bir havalimanı seçin.', 'bi-exclamation-triangle'); return }
    if ($('#fromCode').value === $('#toCode').value) { e.preventDefault(); toast('Kalkış ve varış havalimanı aynı olamaz.', 'bi-exclamation-triangle') }
  });
};

/* ---------- uçuş sonuçları: filtre + sıralama ---------- */
const results = () => {
  const box = $('#results'); if (!box) return;
  const cards = [...box.querySelectorAll('.fcard')];
  const pr = $('#pr');
  if (cards.length && pr) {
    const ps = cards.map(c => +c.dataset.price);
    const lo = Math.floor(Math.min(...ps) / 100) * 100, hi = Math.ceil(Math.max(...ps) / 100) * 100;
    pr.min = lo; pr.max = hi; pr.step = Math.max(50, Math.round((hi - lo) / 40 / 50) * 50 || 50); pr.value = hi;
  }
  let sortBy = 'price';
  const apply = () => {
    const ts = $$('.ft:checked').map(i => i.value), as = $$('.fa:checked').map(i => i.value), max = +(pr?.value || 1e12), dir = $('#direct')?.checked;
    let shown = 0;
    const sorted = [...cards].sort((a, b) => sortBy === 'price' ? a.dataset.price - b.dataset.price : sortBy === 'time' ? a.dataset.dep - b.dataset.dep : a.dataset.dur - b.dataset.dur);
    sorted.forEach(c => {
      const h = Math.floor(+c.dataset.dep / 60), slot = h < 12 ? 'm' : h < 18 ? 'a' : 'e';
      const ok = ts.includes(slot) && c.dataset.airlines.split('|').every(a => as.includes(a)) && +c.dataset.price <= max && (!dir || c.dataset.stops === '0');
      c.hidden = !ok; if (ok) shown++; box.append(c);
    });
    $('#rCount') && ($('#rCount').innerHTML = `<b>${shown}</b> ${esc(tr('uçuş bulundu'))}`);
    $('#noMatch') && ($('#noMatch').hidden = shown > 0);
    if (pr) $('#pv').textContent = money(+pr.value);
  };
  $$('.ft,.fa,#direct').forEach(i => i.addEventListener('change', apply));
  pr?.addEventListener('input', apply);
  $$('#sortSeg button').forEach(b => b.addEventListener('click', () => { $$('#sortSeg button').forEach(x => x.classList.toggle('on', x === b)); sortBy = b.dataset.s; apply() }));
  document.addEventListener('ams:refresh', apply);
  apply();
};

/* ---------- koltuk haritası ---------- */
const seatMaps = () => {
  $$('.seatmap').forEach((el, leg) => {
    const rows = +el.dataset.rows, per = +el.dataset.per, first = +el.dataset.first, business = +el.dataset.business;
    const taken = new Set(JSON.parse(el.dataset.taken || '[]')), cabin = el.dataset.cabin;
    const letters = 'ABCDEFGHJK'.slice(0, per).split('');
    const aisleAfter = per === 6 ? [2] : per === 9 ? [2, 5] : per === 10 ? [2, 6] : per === 8 ? [1, 5] : per === 7 ? [1, 4] : [Math.floor(per / 2) - 1];
    const cls = r => r <= first ? 'First' : r <= first + business ? 'Business' : 'Economy';
    const input = document.getElementById(el.dataset.input);
    let h = `<div class="smgrid" style="grid-template-columns:28px repeat(${per + aisleAfter.length},34px)">`;
    h += '<span></span>' + letters.map((L, i) => `<span class="smh">${L}</span>${aisleAfter.includes(i) ? '<span></span>' : ''}`).join('');
    for (let r = 1; r <= rows; r++) {
      const c = cls(r);
      h += `<span class="rown">${r}</span>`;
      letters.forEach((L, i) => {
        const id = r + L, tk = taken.has(id), off = c !== cabin;
        h += `<button type="button" class="seat sm-${c}${tk ? ' tk' : ''}${off && !tk ? ' off' : ''}" data-s="${id}" ${tk || off ? 'disabled' : ''} aria-label="${tk ? id + ' dolu' : 'Koltuk ' + id}">${L}</button>`;
        if (aisleAfter.includes(i)) h += '<span class="aisle"></span>';
      });
    }
    el.innerHTML = h + '</div>';
    el.addEventListener('click', e => {
      const s = e.target.closest('.seat:not(.tk):not(.off)'); if (!s) return;
      el.querySelectorAll('.seat.sel').forEach(x => x.classList.remove('sel')); s.classList.add('sel');
      if (input) input.value = s.dataset.s;
      const lbl = document.getElementById(el.dataset.label); if (lbl) lbl.textContent = s.dataset.s;
    });
  });
};

/* ---------- canlı pano ---------- */
const board = () => {
  $$('#boardSeg button').forEach(b => b.addEventListener('click', () => {
    $$('#boardSeg button').forEach(x => x.classList.toggle('on', x === b));
    $$('[data-board]').forEach(tb => tb.hidden = tb.dataset.board !== b.dataset.b);
  }));
  const clock = $('#clock'); if (clock) { const tick = () => clock.textContent = new Date().toLocaleTimeString(loc(), { hour: '2-digit', minute: '2-digit' }); tick(); setInterval(tick, 15000) }
};

/* ---------- kart formu (ödeme) ---------- */
const cardForm = () => {
  const n = $('#cardNumber'); if (!n) return;
  n.addEventListener('input', () => { const d = n.value.replace(/\D/g, '').slice(0, 19); n.value = d.replace(/(.{4})/g, '$1 ').trim(); $('#cardPreviewNo') && ($('#cardPreviewNo').textContent = n.value || '•••• •••• •••• ••••') });
  const ex = $('#expiry'); ex?.addEventListener('input', () => { let d = ex.value.replace(/\D/g, '').slice(0, 4); if (d.length > 2) d = d.slice(0, 2) + '/' + d.slice(2); ex.value = d });
  const h = $('#cardHolder'); h?.addEventListener('input', () => $('#cardPreviewName') && ($('#cardPreviewName').textContent = h.value.toLocaleUpperCase('tr') || 'AD SOYAD'));
  $$('input[name=method]').forEach(r => r.addEventListener('change', () => $('#cardFields').hidden = !(r.value === 'CreditCard' || r.value === 'DebitCard') && r.checked));
  $('#payForm')?.addEventListener('submit', () => { const b = $('#payBtn'); if (b) { b.disabled = true; b.innerHTML = '<span class="spin"></span>' + esc(tr('Ödeme işleniyor…')) } });
};

/* ---------- parola gücü ---------- */
const pwMeter = () => {
  const p = $('#Password'); if (!p || !$('#pwM')) return;
  p.addEventListener('input', () => {
    const v = p.value, r = { len: v.length >= 8, up: /[A-ZÇĞİÖŞÜ]/.test(v), lo: /[a-zçğıöşü]/.test(v), dg: /\d/.test(v) };
    $$('#pwR span').forEach(s => s.classList.toggle('ok', r[s.dataset.r])); $('#pwM').style.width = Object.values(r).filter(Boolean).length * 25 + '%';
  });
};

/* ---------- yönetim paneli: DevExtreme ---------- */
const admin = () => {
  if (!window.DevExpress || !window.jQuery) return;
  const dark = { palette: ['#7C3AED', '#2563EB', '#FFC531', '#F43F5E', '#22C55E', '#06B6D4', '#F97316', '#A78BFA'] };
  const dash = document.getElementById('dash-data');
  if (dash) {
    const d = JSON.parse(dash.textContent);
    const mk = () => {
      jQuery('#chPax').dxChart({ dataSource: d.passengersLast7Days, palette: dark.palette, commonSeriesSettings: { argumentField: 'label', type: 'splinearea' },
        series: [{ valueField: 'value', name: tr('Yolcu'), color: '#2563EB' }], legend: { visible: false }, tooltip: { enabled: true },
        argumentAxis: { label: { font: { color: '#9EA6DE' } } }, valueAxis: { label: { font: { color: '#9EA6DE' } }, grid: { color: 'rgba(255,255,255,.08)' } } });
      jQuery('#chStatus').dxPieChart({ type: 'doughnut', innerRadius: .68, dataSource: d.flightStatusBreakdown, palette: dark.palette,
        series: [{ argumentField: 'label', valueField: 'value', label: { visible: false } }], legend: { horizontalAlignment: 'center', verticalAlignment: 'bottom', font: { color: '#C8CCF0' } }, tooltip: { enabled: true } });
      const rate = RATES[CURR] || 1;
      jQuery('#chRev').dxChart({ dataSource: d.monthlyRevenue.map(p => ({ label: p.label, value: p.value / rate })), palette: dark.palette,
        series: [{ argumentField: 'label', valueField: 'value', type: 'bar', color: '#7C3AED', cornerRadius: 6, name: tr('Aylık gelir') }], legend: { visible: false },
        tooltip: { enabled: true, customizeTooltip: a => ({ text: money(a.value * rate) }) },
        argumentAxis: { label: { font: { color: '#9EA6DE' } } }, valueAxis: { label: { font: { color: '#9EA6DE' }, customizeText: a => money(a.value * rate, { compact: true }) }, grid: { color: 'rgba(255,255,255,.08)' } } });
      jQuery('#chBag').dxPieChart({ dataSource: d.baggageStatusBreakdown, palette: dark.palette, series: [{ argumentField: 'label', valueField: 'value' }],
        legend: { horizontalAlignment: 'right', verticalAlignment: 'top', font: { color: '#C8CCF0' } }, tooltip: { enabled: true } });
    };
    mk(); document.addEventListener('ams:refresh', mk);
  }
  const grid = document.getElementById('grid-data');
  if (grid) {
    const cfg = JSON.parse(grid.textContent);
    const columns = cfg.columns.map(c => ({ dataField: c.field, caption: tr(c.caption), dataType: c.type || undefined, format: c.format || undefined, width: c.width || undefined,
      cellTemplate: c.field === 'status' ? (el, o) => jQuery(el).append(`<span class="st st-${esc(o.value)}">${esc(tr(statusTr(o.value)))}</span>`) :
                    c.field === 'roles' ? (el, o) => jQuery(el).text((o.value || []).join(', ')) : undefined }));
    if (cfg.flightActions) columns.push({ caption: '', width: 120, cellTemplate: (el, o) => jQuery('<button class="btn btn-o btn-sm">').text(tr('Durum')).on('click', () => openStatus(o.data)).appendTo(el) });
    jQuery('#grid').dxDataGrid({
      dataSource: cfg.data, keyExpr: cfg.keyField, columns, showBorders: false, showRowLines: true, rowAlternationEnabled: true, columnAutoWidth: true,
      paging: { pageSize: 20 }, pager: { showPageSizeSelector: true, allowedPageSizes: [20, 50, 100], showInfo: true },
      searchPanel: { visible: true, width: 260, placeholder: tr('Ara') }, filterRow: { visible: true }, headerFilter: { visible: true },
      groupPanel: { visible: true }, export: { enabled: false }, columnChooser: { enabled: true }, sorting: { mode: 'multiple' }, wordWrapEnabled: false
    });
  }
};
const STATUS_TR = { Planned: 'Planlandı', Scheduled: 'Zamanında', Boarding: 'Biniş başladı', Departed: 'Kalktı', Arrived: 'İndi', Delayed: 'Gecikmeli', Cancelled: 'İptal',
  Pending: 'Bekleniyor', Confirmed: 'Onaylandı', Completed: 'Tamamlandı', Paid: 'Ödendi', Refunded: 'İade edildi', PartiallyRefunded: 'Kısmi iade', Failed: 'Başarısız',
  Registered: 'Kayıt edildi', CheckedIn: 'Check-in yapıldı', SecurityChecked: 'Güvenlik kontrolü', Loaded: 'Uçağa yüklendi', InTransit: 'Yolda', Delivered: 'Teslim edildi', Lost: 'Kayıp', Damaged: 'Hasarlı',
  Active: 'Aktif', OnLeave: 'İzinde', Terminated: 'Ayrıldı', Issued: 'Kesildi', Boarded: 'Uçağa bindi', CreditCard: 'Kredi kartı', DebitCard: 'Banka kartı', BankTransfer: 'Havale', Cash: 'Nakit' };
const statusTr = v => STATUS_TR[v] || v;
const openStatus = f => {
  const ov = $('#statusOv'); if (!ov) return;
  $('#stFlight').textContent = `${f.flightNumber} · ${f.route}`;
  $('#statusForm').action = `/admin/flights/${f.id}/status`;
  $('#stStatus').value = f.status; ov.classList.add('on');
};
document.addEventListener('click', e => { if (e.target.closest('[data-close]') || e.target.classList?.contains('ov')) e.target.closest('.ov')?.classList.remove('on') });

/* ---------- başlat ---------- */
const init = async () => {
  const l = store.get('ams.lang'), c = store.get('ams.cur');
  if (c && CURS.includes(c)) CURR = c;
  searchForm(); results(); seatMaps(); board(); cardForm(); pwMeter();
  await loadRates();
  if (!RATES[CURR]) CURR = 'TRY';
  if (l && LOC[l] && l !== 'tr') setLang(l, true); else { refresh(); pickers(); requestAnimationFrame(fitNav) }
  admin(); navS(); document.dispatchEvent(new CustomEvent('ams:admin-ready'));
  const tm = document.getElementById('serverToast'); if (tm) toast(tm.dataset.msg, tm.dataset.icon || 'bi-info-circle');
};
init();
})();

/* =====================================================================
   GERÇEK HAVA TRAFİĞİ (OpenSky Network, API: /api/live/*)
   ===================================================================== */
(() => {
  const box = document.getElementById('live'); if (!box) return;
  const API = (document.body.dataset.api || '').replace(/\/$/, '');
  const T = s => (window.amsT ? amsT(s) : s);
  const esc = v => String(v ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const ap = box.dataset.airport, radius = +box.dataset.radius;
  const fmtUtc = s => { const d = new Date(s); return isNaN(d) ? '—' : d.toISOString().slice(11, 16) };
  let board = null, mode = 'dep';

  const drawRadar = list => {
    const R = 180, c = 200, svg = document.getElementById('radar');
    let g = `<defs><radialGradient id="rg"><stop offset="0" stop-color="rgba(124,58,237,.35)"/><stop offset="1" stop-color="rgba(37,99,235,.04)"/></radialGradient></defs>
      <circle cx="${c}" cy="${c}" r="${R}" fill="url(#rg)" stroke="rgba(160,130,255,.35)"/>`;
    [1/3, 2/3].forEach(k => g += `<circle cx="${c}" cy="${c}" r="${R * k}" fill="none" stroke="rgba(160,130,255,.18)" stroke-dasharray="3 5"/>`);
    g += `<line x1="${c - R}" y1="${c}" x2="${c + R}" y2="${c}" stroke="rgba(160,130,255,.15)"/><line x1="${c}" y1="${c - R}" x2="${c}" y2="${c + R}" stroke="rgba(160,130,255,.15)"/>`;
    g += `<g class="sweep"><path d="M${c} ${c} L${c} ${c - R} A${R} ${R} 0 0 1 ${c + R * Math.sin(.5)} ${c - R * Math.cos(.5)} Z" fill="rgba(255,197,49,.12)"/></g>`;
    g += `<circle cx="${c}" cy="${c}" r="5" fill="#FFC531"/><text x="${c + 8}" y="${c - 8}" font-size="11" fill="#FFC531" font-weight="700">${esc(ap)}</text>`;
    const lat0 = 41.275, lon0 = 28.752;
    list.forEach(a => {
      const dx = (a.longitude - lon0) * 111 * Math.cos(lat0 * Math.PI / 180), dy = (a.latitude - lat0) * 111;
      const x = c + dx / radius * R, y = c - dy / radius * R;
      if (Math.hypot(x - c, y - c) > R) return;
      const col = a.onGround ? '#9EA6DE' : (a.verticalRate || 0) < -2 ? '#22C55E' : (a.verticalRate || 0) > 2 ? '#60A5FA' : '#FFFFFF';
      g += `<g transform="translate(${x.toFixed(1)},${y.toFixed(1)}) rotate(${a.heading || 0})"><path d="M0 -6 L4 5 L0 3 L-4 5 Z" fill="${col}"><title>${esc((a.callsign || a.icao24) + ' · ' + (a.airline || a.originCountry) + ' · ' + Math.round(a.altitudeM || 0) + ' m')}</title></path></g>`;
    });
    svg.innerHTML = g;
  };

  const loadAirspace = async () => {
    try {
      const r = await fetch(`${API}/api/live/airspace?airport=${ap}&radiusKm=${radius}`); const d = await r.json();
      const body = document.getElementById('liveBody');
      document.getElementById('liveStamp').textContent = d.available ? new Date(d.fetchedAtUtc).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' }) : '—';
      document.getElementById('liveCount').textContent = d.count;
      if (!d.available) { body.innerHTML = `<tr><td colspan="5" class="muted">${esc(T(d.message || 'Veri alınamadı.'))}</td></tr>`; drawRadar([]); return }
      drawRadar(d.aircraft);
      const air = d.aircraft.filter(a => !a.onGround).slice(0, 14);
      body.innerHTML = air.length ? air.map(a => `<tr><td data-l="${esc(T('Çağrı kodu'))}"><span class="fno notr">${esc(a.callsign || a.icao24.toUpperCase())}</span></td><td data-l="${esc(T('Havayolu'))}">${esc(a.airline || a.originCountry)}</td>
        <td data-l="${esc(T('İrtifa'))}">${a.altitudeM != null ? Math.round(a.altitudeM).toLocaleString() + ' m' : '—'}</td><td data-l="${esc(T('Hız'))}">${a.speedKmh != null ? a.speedKmh + ' km/h' : '—'}</td><td data-l="${esc(T('Uzaklık'))}">${a.distanceKm} km</td></tr>`).join('')
        : `<tr><td colspan="5" class="muted">${esc(T('Şu an bu alanda uçak yok.'))}</td></tr>`;
    } catch { document.getElementById('liveBody').innerHTML = `<tr><td colspan="5" class="muted">${esc(T('Canlı uçuş verisi şu anda alınamıyor.'))}</td></tr>` }
  };
  const renderBoard = () => {
    const body = document.getElementById('liveBoard'); if (!board) return;
    if (!board.available) { body.innerHTML = `<tr><td colspan="5" class="muted">${esc(T(board.message || 'Veri alınamadı.'))}</td></tr>`; return }
    const list = (mode === 'dep' ? board.departures : board.arrivals).slice(0, 25);
    body.innerHTML = list.length ? list.map(f => `<tr><td data-l="${esc(T('Çağrı kodu'))}"><span class="fno notr">${esc(f.callsign || f.icao24.toUpperCase())}</span></td><td data-l="${esc(T('Havayolu'))}">${esc(f.airline || '—')}</td>
      <td data-l="${esc(T('Nereden'))}">${esc(f.fromCity ? f.fromCity + ' (' + (f.fromIata || f.fromIcao) + ')' : f.fromIcao || '—')}</td><td data-l="${esc(T('Nereye'))}">${esc(f.toCity ? f.toCity + ' (' + (f.toIata || f.toIcao) + ')' : f.toIcao || '—')}</td>
      <td data-l="UTC">${fmtUtc(mode === 'dep' ? f.firstSeenUtc : f.lastSeenUtc)}</td></tr>`).join('')
      : `<tr><td colspan="5" class="muted">${esc(T('Kayıt bulunamadı'))}</td></tr>`;
  };
  const loadBoard = async () => {
    try { const r = await fetch(`${API}/api/live/board?airport=${ap}`); board = await r.json() }
    catch { board = { available: false, message: 'Gerçek uçuş listesi şu anda alınamıyor.' } }
    renderBoard();
  };
  document.querySelectorAll('#liveSeg button').forEach(b => b.addEventListener('click', () => {
    document.querySelectorAll('#liveSeg button').forEach(x => x.classList.toggle('on', x === b)); mode = b.dataset.l; renderBoard();
  }));
  loadAirspace(); loadBoard(); setInterval(loadAirspace, 60000);
})();

/* =====================================================================
   UYGULAMA OLARAK YÜKLEME (PWA)
   Android / Chrome / Edge: "Yükle" düğmesi doğrudan kurulum penceresini açar.
   iPhone / iPad (Safari): Paylaş → "Ana Ekrana Ekle" yönergesi gösterilir.
   ===================================================================== */
(() => {
  const T = s => (window.amsT ? amsT(s) : s);
  if ('serviceWorker' in navigator) addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => {}));
  let deferred = null;
  const standalone = matchMedia('(display-mode: standalone)').matches || navigator.standalone;
  const ios = /iphone|ipad|ipod/i.test(navigator.userAgent);
  const btn = document.getElementById('installBtn');
  const show = () => { if (btn && !standalone) btn.hidden = false };
  addEventListener('beforeinstallprompt', e => { e.preventDefault(); deferred = e; show() });
  if (ios && !standalone) show();
  const install = async () => {
    if (standalone) { window.amsToast?.('Uygulama zaten yüklü.', 'bi-check2-circle'); return }
    if (deferred) { deferred.prompt(); const r = await deferred.userChoice; deferred = null; if (r.outcome === 'accepted') { btn && (btn.hidden = true); window.amsToast?.('Uygulama yüklendi. Ana ekranınızdan açabilirsiniz.', 'bi-phone') } return }
    if (ios) { window.amsToast?.('iPhone/iPad: Safari\'de Paylaş simgesine dokunun ve "Ana Ekrana Ekle"yi seçin.', 'bi-box-arrow-up'); return }
    window.amsToast?.('Tarayıcınızın adres çubuğundaki "Yükle" simgesini veya menüdeki "Uygulamayı yükle" seçeneğini kullanın.', 'bi-download');
  };
  btn?.addEventListener('click', install);
  document.addEventListener('click', e => { if (e.target.closest('[data-install]')) install() });
  addEventListener('appinstalled', () => { btn && (btn.hidden = true) });
})();

/* =====================================================================
   YÖNETİM: satır işlemleri (değerlendirme onayı, başvuru yanıtı) ve canlı bildirim akışı
   ===================================================================== */
(() => {
  const T = s => (window.amsT ? amsT(s) : s);
  const esc = v => String(v ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const cfgEl = document.getElementById('grid-data');
  document.addEventListener('ams:admin-ready', () => { if (cfgEl && window.jQuery && window.DevExpress) {
    const cfg = JSON.parse(cfgEl.textContent);
    const grid = jQuery('#grid').dxDataGrid('instance');
    if (grid && cfg.kind === 'reviews') {
      grid.addColumn({ caption: '', width: 190, cellTemplate: (el, o) => {
        const mk = (txt, st, cls) => jQuery(`<button class="btn ${cls} btn-sm" style="margin-inline-end:6px">`).text(T(txt)).on('click', () => {
          const f = document.getElementById('rvForm'); f.action = `/admin/reviews/${o.data.id}`; document.getElementById('rvStatus').value = st; f.submit() });
        if (o.data.status !== 'Approved') mk('Yayımla', 'Approved', 'btn-p').appendTo(el);
        if (o.data.status !== 'Rejected') mk('Reddet', 'Rejected', 'btn-o').appendTo(el);
      } });
    }
    if (grid && cfg.kind === 'feedback') {
      grid.addColumn({ caption: '', width: 110, cellTemplate: (el, o) => jQuery('<button class="btn btn-p btn-sm">').text(T('Yanıtla')).on('click', () => {
        document.getElementById('fbForm').action = `/admin/feedback/${o.data.id}`;
        document.getElementById('fbTitle').textContent = `${o.data.referenceNumber} · ${o.data.subject}`;
        document.getElementById('fbMsg').innerHTML = `<b>${esc(o.data.name)} &lt;${esc(o.data.email)}&gt;</b><p>${esc(o.data.message)}</p>`;
        document.getElementById('fbStatus').value = o.data.status === 'New' ? 'InProgress' : o.data.status;
        document.getElementById('fbResponse').value = o.data.response || '';
        document.getElementById('fbOv').classList.add('on');
      }).appendTo(el) });
    }
  } });
  // Canlı bildirim: yönetim panelindeyken 30 sn'de bir yeni bildirimler toast olarak gösterilir
  if (document.body.classList.contains('in-admin')) {
    const seen = new Set(JSON.parse(sessionStorage.getItem('ams.seen') || '[]'));
    let first = !sessionStorage.getItem('ams.seen');
    const poll = async () => {
      try {
        const r = await fetch('/admin/notifications/feed', { headers: { Accept: 'application/json' } }); if (!r.ok) return;
        const list = await r.json();
        const fresh = list.filter(n => !seen.has(n.id));
        fresh.forEach(n => seen.add(n.id));
        sessionStorage.setItem('ams.seen', JSON.stringify([...seen].slice(-300)));
        if (!first) fresh.slice(0, 4).reverse().forEach(n => window.amsToast?.(`${n.title} — ${n.message}`, n.type === 'Security' ? 'bi-shield-exclamation' : n.type === 'Feedback' ? 'bi-envelope-paper' : n.type === 'Review' ? 'bi-star-fill' : 'bi-bell'));
        first = false;
        const badge = document.getElementById('bellCount'); if (badge) { badge.textContent = list.length; badge.hidden = list.length === 0 }
      } catch {}
    };
    poll(); setInterval(poll, 30000);
  }
})();

/* =====================================================================
   YARDIM ASİSTANI (yapay zekâ) — /assistant/chat → API /api/assistant/chat
   ===================================================================== */
(() => {
  const fab = document.getElementById('aiFab'); if (!fab) return;
  const panel = document.getElementById('aiPanel'), log = document.getElementById('aiLog'), form = document.getElementById('aiForm'), input = document.getElementById('aiInput');
  const T = s => (window.amsT ? amsT(s) : s);
  const esc = v => String(v ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const history = JSON.parse(sessionStorage.getItem('ams.chat') || '[]');
  const lang = () => (window.amsCurrent ? amsCurrent().lang : 'tr');
  const add = (role, html) => { const d = document.createElement('div'); d.className = 'msg ' + (role === 'user' ? 'me' : 'bot'); d.innerHTML = html; log.append(d); log.scrollTop = log.scrollHeight; return d };
  const fmt = t => esc(t).replace(/\n/g, '<br>');
  history.forEach(m => add(m.role, fmt(m.content)));
  const toggle = open => { panel.hidden = !open; fab.setAttribute('aria-expanded', open); fab.classList.toggle('on', open); if (open) setTimeout(() => input.focus(), 50) };
  fab.addEventListener('click', () => toggle(panel.hidden));
  document.getElementById('aiClose').addEventListener('click', () => toggle(false));
  const send = async text => {
    text = text.trim(); if (!text) return;
    add('user', fmt(text)); history.push({ role: 'user', content: text }); input.value = '';
    const typing = add('bot', '<span class="dots"><i></i><i></i><i></i></span>');
    try {
      const r = await fetch('/assistant/chat', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ messages: history.slice(-12), language: lang(), page: location.pathname }) });
      const d = await r.json();
      typing.innerHTML = fmt(d.reply) + (d.links?.length ? `<div class="ai-links">${d.links.map(l => `<a href="${esc(l.url)}">${esc(T(l.text))} →</a>`).join('')}</div>` : '');
      document.getElementById('aiSrc').textContent = T(d.source === 'ai' ? 'Yapay zekâ (Claude) · 7/24' : 'Yerleşik bilgi bankası · 7/24');
      history.push({ role: 'assistant', content: d.reply });
      if (d.suggestions?.length) document.getElementById('aiSugs').innerHTML = d.suggestions.map(s => `<button>${esc(s)}</button>`).join('');
    } catch { typing.textContent = T('Asistana şu anda ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.'); history.pop() }
    sessionStorage.setItem('ams.chat', JSON.stringify(history.slice(-20)));
  };
  form.addEventListener('submit', e => { e.preventDefault(); send(input.value) });
  document.getElementById('aiSugs').addEventListener('click', e => { const b = e.target.closest('button'); if (b) send(b.textContent) });
})();
