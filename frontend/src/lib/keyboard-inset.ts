/**
 * Keeps --keyboard-inset at the height an on-screen keyboard covers. iOS lays the keyboard over the page
 * instead of resizing it, which would hide a dialog's buttons. Elsewhere the page shrinks (see
 * interactive-widget in index.html) and this stays 0.
 */
export function trackKeyboardInset() {
  const viewport = window.visualViewport
  if (!viewport) return

  function update() {
    if (!viewport) return
    // Zoomed in, the visible part is smaller for another reason.
    const covered = viewport.scale > 1 ? 0 : window.innerHeight - viewport.height - viewport.offsetTop
    document.documentElement.style.setProperty('--keyboard-inset', `${Math.max(0, Math.round(covered))}px`)
  }

  viewport.addEventListener('resize', update)
  viewport.addEventListener('scroll', update)
  update()
}
