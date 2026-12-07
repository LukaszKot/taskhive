import { afterEach, describe, expect, it, vi } from 'vitest'
import { apiBaseUrl } from './config.ts'

describe('apiBaseUrl', () => {
  afterEach(() => {
    vi.unstubAllEnvs()
  })

  it('returns VITE_API_BASE_URL', () => {
    vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test')

    expect(apiBaseUrl()).toBe('https://api.example.test')
  })

  it('throws when VITE_API_BASE_URL is not set', () => {
    vi.stubEnv('VITE_API_BASE_URL', '')

    expect(() => apiBaseUrl()).toThrow(/VITE_API_BASE_URL/)
  })
})
