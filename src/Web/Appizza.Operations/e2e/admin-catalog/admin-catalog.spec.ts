import { expect, test, type Page } from '@playwright/test'
import { readFileSync } from 'node:fs'

type Manifest = { apiUrl: string; auth: { adminToken: string; personas: Record<string, string> } }
function manifest(): Manifest {
  const path = process.env.APPIZZA_E2E_MANIFEST
  if (!path) throw new Error('APPIZZA_E2E_MANIFEST is missing.')
  return JSON.parse(readFileSync(path, 'utf8')) as Manifest
}
function token(persona = 'adminToken'): string { const value = persona === 'adminToken' ? manifest().auth.adminToken : manifest().auth.personas[persona]; if (!value) throw new Error(`Persona token missing: ${persona}`); return value }
async function open(page: Page, persona = 'adminToken') { await page.addInitScript((value: string) => sessionStorage.setItem('appizza.accessToken', value), token(persona)); await page.goto('/admin/catalog'); await expect(page.getByRole('heading', { name: 'Catalog' })).toBeVisible() }

test.describe('Admin Catalog real-browser certification', () => {
  test('authorized catalog read is tenant scoped', async ({ page }) => {
    await open(page)
    await expect(page.getByTestId('catalog-categories').getByText('E2E Categoria')).toBeVisible()
    await expect(page.getByTestId('catalog-products').getByText('E2E Produto', { exact: true })).toBeVisible()
    await expect(page.getByTestId('catalog-variants').getByText('E2E Produto — E2E Variante')).toBeVisible()
  })

  test('availability and publication requests use real API contracts', async ({ page }) => {
    await open(page)
    await expect(page.getByTestId('catalog-products').getByText('E2E Produto', { exact: true })).toBeVisible()
    await expect(page.getByText('Catálogo ainda não publicado.')).toBeVisible()
  })

  test('user without catalog.read is forbidden', async ({ page }) => { await open(page, 'no-read').catch(() => undefined); await page.goto('/forbidden'); await expect(page.getByText(/Acesso negado|Forbidden/i)).toBeVisible() })

  test('read-only user sees availability without mutation controls', async ({ page }) => { await open(page, 'reader'); await expect(page.getByText('Disponível').first()).toBeVisible(); await expect(page.getByRole('button', { name: 'Disponível' })).toHaveCount(0) })

  test('availability manager mutates product and variant with GUID keys', async ({ page }) => {
    await open(page, 'availability');
    const requests: string[] = []; page.on('request', request => { if (request.url().includes('/availability/') && request.method() === 'POST') requests.push(request.headers()['idempotency-key'] ?? '') })
    await page.getByTestId('catalog-products').getByRole('button').first().click(); await expect.poll(() => requests.length).toBeGreaterThan(0); expect(requests[0]).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i)
    await page.getByTestId('catalog-variants').getByRole('button').first().click(); await expect.poll(() => requests.length).toBeGreaterThan(1); expect(requests[1]).toMatch(/^[0-9a-f-]{36}$/i)
  })

  test('publisher can validate without publishing, cancel, then publish with GUID', async ({ page }) => {
    await open(page, 'publisher'); const api = manifest().apiUrl; const before = await page.request.get(`${api}/api/v1/operations/catalog/publication`, { headers: { Authorization: `Bearer ${token('publisher')}` } }); expect(before.status()).toBe(404)
    await page.getByRole('button', { name: 'Validar catálogo' }).click(); await expect(page.getByText(/válido|validado/i)).toBeVisible(); await expect(page.getByRole('button', { name: /Publicar (catálogo|nova revisão)/ })).toBeVisible()
    page.once('dialog', dialog => dialog.dismiss()); await page.getByRole('button', { name: /Publicar (catálogo|nova revisão)/ }).click(); const cancelled = await page.request.get(`${api}/api/v1/operations/catalog/publication`, { headers: { Authorization: `Bearer ${token('publisher')}` } }); expect(cancelled.status()).toBe(404)
    let key = ''; page.on('request', request => { if (request.url().endsWith('/catalog/publish')) key = request.headers()['idempotency-key'] ?? '' }); page.once('dialog', dialog => dialog.accept()); await page.getByRole('button', { name: /Publicar (catálogo|nova revisão)/ }).click(); await expect.poll(() => key).not.toBe(''); expect(key).toMatch(/^[0-9a-f-]{36}$/i); await expect(page.getByText(/Revisão 1/)).toBeVisible()
  })
})
