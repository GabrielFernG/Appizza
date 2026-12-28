import { expect, test, type Page } from '@playwright/test'
import { readFileSync } from 'node:fs'

type Manifest = { apiUrl: string; auth: { adminToken: string; personas: Record<string, string> } }
function manifest(): Manifest {
  const path = process.env.APPIZZA_E2E_MANIFEST
  if (!path) throw new Error('APPIZZA_E2E_MANIFEST is missing.')
  return JSON.parse(readFileSync(path, 'utf8')) as Manifest
}
function token(persona = 'adminToken'): string {
  const value = persona === 'adminToken' ? manifest().auth.adminToken : manifest().auth.personas[persona]
  if (!value) throw new Error(`Persona token missing: ${persona}`)
  return value
}
async function open(page: Page, persona = 'establishment-viewer') {
  await page.addInitScript((value: string) => sessionStorage.setItem('appizza.accessToken', value), token(persona))
  await page.goto('/admin/establishment')
}

test.describe('Admin Establishment real-browser certification', () => {
  test('authorized read renders real establishment data without establishment edit controls', async ({ page }) => {
    await open(page)
    await expect(page.getByRole('heading', { name: 'Estabelecimento' })).toBeVisible()
    await expect(page.getByText('Appizza E2E', { exact: true })).toBeVisible()
    await expect(page.getByText(/C[oó]digo:\s*APPIZZA-DEV/i)).toBeVisible()
    await expect(page.getByText(/Nenhum hor[aá]rio configurado\./i)).toBeVisible()
    await expect(page.getByText('Nenhuma configuraÃ§Ã£o disponÃ­vel.')).toHaveCount(0)
    await expect(page.getByRole('button', { name: /editar estabelecimento/i })).toHaveCount(0)
  })

  test('tenant context is fixed by the authenticated token', async ({ page }) => {
    await open(page)
    await expect(page.getByText('Appizza E2E', { exact: true })).toBeVisible()
    await expect(page.getByText('Appizza E2E Other', { exact: true })).toHaveCount(0)
    await expect(page.getByText('APPIZZA-E2E-', { exact: false })).toHaveCount(0)
  })

  test('authenticated user without establishments.view is forbidden by UI and API', async ({ page }) => {
    const response = await page.request.get(`${manifest().apiUrl}/api/v1/operations/establishment`, { headers: { Authorization: `Bearer ${token('establishment-no-read')}` } })
    expect(response.status()).toBe(403)
    await open(page, 'establishment-no-read')
    await expect(page).toHaveURL(/\/forbidden$/)
  })

  test('optional address and hours render explicit empty states', async ({ page }) => {
    await open(page)
    await expect(page.getByText(/Endere[cç]o n[aã]o cadastrado\./i)).toBeVisible()
    await expect(page.getByText(/Nenhum hor[aá]rio configurado\./i)).toBeVisible()
  })

  test('refresh performs a second authoritative GET without write requests', async ({ page }) => {
    await open(page)
    await expect(page.getByText('Appizza E2E', { exact: true })).toBeVisible()
    const gets: string[] = []
    const writes: string[] = []
    page.on('request', request => {
      if (!request.url().includes('/operations/establishment')) return
      if (request.method() === 'GET') gets.push(request.url())
      else writes.push(request.method())
    })
    await page.getByRole('button', { name: 'Atualizar' }).click()
    await expect.poll(() => gets.length).toBe(1)
    expect(writes).toEqual([])
    await expect(page.getByText(/C[oó]digo:\s*APPIZZA-DEV/i)).toBeVisible()
  })

  test('unauthenticated route redirects and API returns 401', async ({ page, context }) => {
    const response = await page.request.get(`${manifest().apiUrl}/api/v1/operations/establishment`)
    expect(response.status()).toBe(401)
    await context.clearCookies()
    await page.goto('/admin/establishment')
    await expect(page).toHaveURL(/\/$/)
  })
})
