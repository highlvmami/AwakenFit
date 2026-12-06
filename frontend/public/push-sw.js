/* G2 — Web Push handlers, imported into the generated service worker. */
self.addEventListener('push', (event) => {
  let data = {}
  try { data = event.data ? event.data.json() : {} } catch { data = { title: 'AwakenFit', body: event.data ? event.data.text() : '' } }
  const title = data.title || 'AwakenFit'
  event.waitUntil((async () => {
    // Skip the banner when a window is already focused: the app shows its own System toast there.
    const wins = await self.clients.matchAll({ type: 'window', includeUncontrolled: true })
    if (wins.some((w) => w.focused)) return
    await self.registration.showNotification(title, {
      body: data.body || '',
      tag: data.tag || undefined,
      icon: '/favicon.svg',
      badge: '/favicon.svg',
      data: { link: data.link || '/notifications' },
    })
  })())
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  const link = (event.notification.data && event.notification.data.link) || '/notifications'
  event.waitUntil((async () => {
    const wins = await self.clients.matchAll({ type: 'window', includeUncontrolled: true })
    for (const w of wins) {
      if ('focus' in w) {
        await w.focus()
        if ('navigate' in w) await w.navigate(link).catch(() => undefined)
        return
      }
    }
    await self.clients.openWindow(link)
  })())
})
