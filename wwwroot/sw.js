// SignSakay service worker: lets Android install the app (full screen, own icon).
// Network first for everything, so a new version of the app always shows at once.
// The cache is only a fallback when the phone is offline.
const CACHE = "signsakay-v3";
self.addEventListener("install", () => self.skipWaiting());
self.addEventListener("activate", (e) => e.waitUntil(caches.keys().then((ks) =>
  Promise.all(ks.filter((k) => k !== CACHE).map((k) => caches.delete(k)))).then(() => self.clients.claim())));
self.addEventListener("fetch", (e) => {
  const url = new URL(e.request.url);
  if (e.request.method !== "GET" || url.origin !== location.origin) return;
  e.respondWith(fetch(e.request).then((res) => {
    if (res.ok && !e.request.headers.get("range")) {
      const copy = res.clone();
      caches.open(CACHE).then((c) => c.put(e.request, copy));
    }
    return res;
  }).catch(() => caches.match(e.request).then((hit) => hit || (e.request.mode === "navigate"
    ? new Response("<meta name=viewport content='width=device-width'><body style='font-family:sans-serif;padding:24px;background:#1d2433;color:#fff'>" +
        "<h2>No connection</h2><p>SignSakay needs the server to check signboards. Connect to the same Wi-Fi and try again.</p></body>",
        { headers: { "Content-Type": "text/html; charset=utf-8" } })
    : Response.error()))));
});
