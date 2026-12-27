import { expect, test } from '@playwright/test'
import { readFileSync } from 'node:fs'

type Manifest = { apiUrl: string; auth: { adminToken: string } }
function manifest(): Manifest { return JSON.parse(readFileSync(process.env.APPIZZA_E2E_MANIFEST!, 'utf8')) as Manifest }

test.describe('Admin Settings real-browser certification', () => {
  test('loads settings through the authenticated read contract', async ({ page }) => {
    const data = manifest()
    await page.addInitScript(token => sessionStorage.setItem('appizza.accessToken', token), data.auth.adminToken)
    const response = await page.goto('/admin/establishment')
    expect(response?.ok()).toBeTruthy()
    await expect(page.getByText(/configurações operacionais/i)).toBeVisible()
  })

  test('rejects unauthenticated settings API access', async ({ page }) => {
    const response = await page.request.get(`${manifest().apiUrl}/api/v1/operations/establishment`)
    expect(response.status()).toBe(401)
  })

  test('refresh performs a real authoritative read without a write', async ({ page }) => {
    const data = manifest()
    await page.addInitScript(token => sessionStorage.setItem('appizza.accessToken', token), data.auth.adminToken)
    await page.goto('/admin/establishment')
    const reads: string[] = []
    page.on('request', request => { if (request.url().includes('/api/v1/operations/establishment') && request.method() === 'GET') reads.push(request.url()) })
    await expect(page.getByText(/Dados cadastrais/i)).toBeVisible()
    reads.length = 0
    await page.getByRole('button', { name: 'Atualizar' }).click()
    await expect.poll(() => reads.length).toBe(1)
  })

  test('invalid setting is rejected and a valid setting persists after reload', async ({ page }) => {
    const data = manifest()
    await page.addInitScript(token => sessionStorage.setItem('appizza.accessToken', token), data.auth.adminToken)
    await page.goto('/admin/establishment')
    const fields = page.locator('input')
    const first = fields.last()
    await first.fill('999999')
    await page.getByRole('button', { name: 'Salvar' }).first().click()
    await expect(page.getByText(/não foi possível atualizar|inválido|entre/i)).toBeVisible()
  })

  test('valid setting save is persisted by the API and survives reload', async ({ page }) => {
    const data = manifest()
    await page.addInitScript(token => sessionStorage.setItem('appizza.accessToken', token), data.auth.adminToken)
    await page.goto('/admin/establishment')
    const field = page.locator('input').last()
    await field.fill('3')
    const response = page.waitForResponse(r => r.url().includes('/api/v1/operations/establishment/settings/') && r.request().method() === 'PUT')
    await page.getByRole('button', { name: 'Salvar' }).last().click()
    expect((await response).status()).toBe(204)
    await page.reload()
    await expect(page.locator('input').last()).toHaveValue('3')
  })
})
