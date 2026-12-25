import { expect, test, type Page } from '@playwright/test'
import { readFileSync } from 'node:fs'

type Manifest = {
  apiUrl: string
  auth: { personas: Record<string, string> }
  devices: { deviceA1Id: string; deviceA2Id: string; tableA1Id: string; tableA2Id: string }
}
function manifest(): Manifest {
  const path = process.env.APPIZZA_E2E_MANIFEST
  if (!path) throw new Error('APPIZZA_E2E_MANIFEST is missing.')
  return JSON.parse(readFileSync(path, 'utf8')) as Manifest
}
function token(persona: string): string {
  const value = manifest().auth.personas[persona]
  if (!value) throw new Error(`Persona token missing: ${persona}`)
  return value
}
async function open(page: Page, persona = 'devices-configure') {
  await page.addInitScript((value: string) => sessionStorage.setItem('appizza.accessToken', value), token(persona))
  await page.goto('/admin/devices')
  await expect(page.getByRole('heading', { name: 'Devices e mesas' })).toBeVisible()
  await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A1' }).first()).toBeVisible()
}
async function refresh(page: Page) {
  await page.getByRole('button', { name: 'Atualizar' }).click()
  await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A1' }).first()).toBeVisible()
}

test.describe.configure({ mode: 'serial' })
test.describe('Admin Devices/Tables real-browser certification', () => {
  test('authorized read is tenant scoped and shows relationships', async ({ page }) => {
    await open(page)
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A2' }).first()).toBeVisible()
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Mesa A2' }).first()).toBeVisible()
    await expect(page.getByText('E2E Device B1')).toHaveCount(0)
    await page.getByRole('link', { name: 'Mesas' }).click()
    await expect(page).toHaveURL(/\/admin\/tables$/)
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Mesa A1' }).first()).toBeVisible()
    await expect(page.getByText('E2E Mesa B1')).toHaveCount(0)
  })

  test('read-only persona sees data without bind controls', async ({ page }) => {
    await open(page, 'devices-read-only')
    await expect(page.getByRole('button', { name: 'Vincular mesa' })).toHaveCount(0)
    await expect(page.getByRole('button', { name: 'Desvincular mesa' })).toHaveCount(0)
  })

  test('bind cancel leaves authoritative state unchanged', async ({ page }) => {
    await open(page)
    await page.locator('.v-list-item').filter({ hasText: 'E2E Device A1' }).getByRole('button', { name: 'Vincular mesa' }).click()
    const tableSelect = page.getByRole('combobox', { name: 'Mesa para vínculo' })
    await expect(tableSelect).toBeVisible()
    await expect(tableSelect).toBeEnabled()
    await tableSelect.selectOption({ label: 'E2E Mesa A1' })
    await expect(tableSelect).toHaveValue(manifest().devices.tableA1Id)
    await page.getByRole('button', { name: 'Cancelar' }).click()
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A1' }).getByText('Sem mesa vinculada', { exact: true })).toBeVisible()
  })

  test('bind success refreshes both relationship projections', async ({ page }) => {
    await open(page)
    await page.locator('.v-list-item').filter({ hasText: 'E2E Device A1' }).getByRole('button', { name: 'Vincular mesa' }).click()
    const tableSelect = page.getByRole('combobox', { name: 'Mesa para vínculo' })
    await expect(tableSelect).toBeVisible()
    await tableSelect.selectOption({ label: 'E2E Mesa A1' })
    await expect(tableSelect).toHaveValue(manifest().devices.tableA1Id)
    page.once('dialog', dialog => dialog.accept())
    await page.getByRole('button', { name: 'Confirmar' }).click()
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A1' }).getByText('Mesa: E2E Mesa A1', { exact: true })).toBeVisible()
    await page.getByRole('link', { name: 'Mesas' }).click()
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Mesa A1' }).getByText('Device: E2E Device A1', { exact: true })).toBeVisible()
    await page.reload()
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Mesa A1' }).getByText('Device: E2E Device A1', { exact: true })).toBeVisible()
  })

  test('unbind cancel and success converge after refresh', async ({ page }) => {
    await open(page)
    await page.locator('.v-list-item').filter({ hasText: 'E2E Device A2' }).getByRole('button', { name: 'Desvincular mesa' }).click()
    page.once('dialog', dialog => dialog.dismiss())
    await page.locator('.v-list-item').filter({ hasText: 'E2E Device A2' }).getByRole('button', { name: 'Desvincular mesa' }).click()
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A2' }).getByText('Mesa: E2E Mesa A2', { exact: true })).toBeVisible()
    page.once('dialog', dialog => dialog.accept())
    await page.locator('.v-list-item').filter({ hasText: 'E2E Device A2' }).getByRole('button', { name: 'Desvincular mesa' }).click()
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A2' }).getByText('Sem mesa vinculada', { exact: true })).toBeVisible()
    await page.reload()
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A2' }).getByText('Sem mesa vinculada', { exact: true })).toBeVisible()
  })

  test('stale bind conflict shows failure and authoritative convergence', async ({ page }) => {
    const api = manifest().apiUrl
    const auth = { Authorization: `Bearer ${token('devices-configure')}` }
    await page.request.post(`${api}/api/v1/operations/table-devices/${manifest().devices.deviceA1Id}/unbind`, { headers: auth })
    await open(page)
    await page.locator('.v-list-item').filter({ hasText: 'E2E Device A1' }).getByRole('button', { name: 'Vincular mesa' }).click()
    const tableSelect = page.getByRole('combobox', { name: 'Mesa para vínculo' })
    await expect(tableSelect).toBeVisible()
    await tableSelect.selectOption({ label: 'E2E Mesa A1' })
    await expect(tableSelect).toHaveValue(manifest().devices.tableA1Id)
    const competing = await page.request.post(`${api}/api/v1/operations/table-devices/${manifest().devices.deviceA2Id}/bind`, { headers: { ...auth, 'Content-Type': 'application/json' }, data: { tableId: manifest().devices.tableA1Id } })
    expect(competing.status()).toBe(204)
    page.once('dialog', dialog => dialog.accept())
    const conflictResponse = page.waitForResponse(response => response.url().includes('/operations/table-devices/') && response.url().endsWith('/bind') && response.request().method() === 'POST')
    await page.getByRole('button', { name: 'Confirmar' }).click()
    const bindResponse = await conflictResponse
    expect(bindResponse.status()).toBe(409)
    await expect(page.getByText(/Não foi possível criar o vínculo/)).toBeVisible()
    await expect(page.getByRole('button', { name: 'Cancelar' })).toBeVisible()
    await page.getByRole('button', { name: 'Cancelar' }).click()
    await expect(tableSelect).toBeHidden()
    await refresh(page)
    await expect(page.locator('.v-list-item').filter({ hasText: 'E2E Device A2' }).getByText('Mesa: E2E Mesa A1', { exact: true })).toBeVisible()
  })
})
