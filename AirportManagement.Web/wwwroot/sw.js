/* Airport Management — Service Worker (uygulama olarak yükleme + çevrimdışı destek)
   • Statik dosyalar (CSS, JS, ikonlar) önbellekten hızlı açılır
   • Sayfalar her zaman ağdan istenir (güncel uçuş/fiyat); ağ yoksa son açılan sayfa veya çevrimdışı sayfası gösterilir
   • API, ödeme ve hesap istekleri asla önbelleğe alınmaz */
const VERSION = 'ams-v2';
const STATIC = ['/css/design-system.css', '/css/site.css', '/js/ams.js', '/js/i18n-dict.js', '/js/i18n-extra.js', '/js/scenes.js',
  '/icons/icon-192.png', '/icons/icon-512.png', '/offline.html'];

self.addEventListener('install', e => { e.waitUntil(caches.open(VERSION).then(c => c.addAll(STATIC)).then(() => self.skipWaiting())) });
self.addEventListener('activate', e => {
  e.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(k => k !== VERSION).map(k => caches.delete(k)))).then(() => self.clients.claim()));
});
self.addEventListener('fetch', e => {
  const req = e.request, url = new URL(req.url);
  if (req.method !== 'GET' || url.origin !== location.origin) return;
  if (/^\/(account|booking|admin|yonetim)\b/.test(url.pathname) || url.pathname.endsWith('.pdf') || url.pathname.includes('/pdf') || url.pathname.includes('eticket')) return;
  if (req.mode === 'navigate') {
    e.respondWith(fetch(req).then(res => { const copy = res.clone(); caches.open(VERSION).then(c => c.put(req, copy)); return res })
      .catch(() => caches.match(req).then(r => r || caches.match('/offline.html'))));
    return;
  }
  if (/\.(css|js|png|svg|webmanifest)$/.test(url.pathname)) {
    e.respondWith(caches.match(req).then(hit => hit || fetch(req).then(res => { const copy = res.clone(); caches.open(VERSION).then(c => c.put(req, copy)); return res })));
  }
});
