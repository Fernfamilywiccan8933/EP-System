import '@testing-library/jest-dom/vitest'
import { afterEach } from 'vitest'

// jsdom exposes dialog markup without the native modal methods.
if (!HTMLDialogElement.prototype.showModal) {
  HTMLDialogElement.prototype.showModal = function () { this.open = true }
  HTMLDialogElement.prototype.close = function () { this.open = false }
}

afterEach(() => {
  localStorage.clear()
  document.documentElement.lang = 'en'
  document.documentElement.removeAttribute('dir')
})
