import '@testing-library/jest-dom/vitest'
import { afterEach } from 'vitest'

afterEach(() => {
  localStorage.clear()
  document.documentElement.lang = 'en'
  document.documentElement.removeAttribute('dir')
})
