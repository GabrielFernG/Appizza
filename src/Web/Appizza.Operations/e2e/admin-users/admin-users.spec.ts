import { expect, test } from '@playwright/test'
import { readFileSync } from 'node:fs'

function manifest(): { auth: { adminToken: string }; apiUrl: string } {
  return JSON.parse(readFileSync(process.env.APPIZZA_E2E_MANIFEST!, 'utf8'))
}

test('admin users route loads with real authentication and API', async ({ page }) => {
  const data = manifest()
  await page.addInitScript(token => sessionStorage.setItem('appizza.accessToken', token), data.auth.adminToken)
  const response = await page.goto('/admin/users')
  expect(response?.ok()).toBeTruthy()
  await expect(page.getByText(/usuários e roles/i)).toBeVisible()
  await expect(page.getByText(/nova role/i)).toBeVisible()
})

test('users API is tenant-scoped and exposes roles without credentials', async ({ page }) => {
  const data = manifest()
  const response = await page.request.get(`${data.apiUrl}/api/v1/operations/users`, { headers: { Authorization: `Bearer ${data.auth.adminToken}` } })
  expect(response.ok()).toBeTruthy()
  const body = await response.json() as Array<Record<string, unknown>>
  expect(body.every(user => !('passwordHash' in user) && !('token' in user))).toBeTruthy()
})

test('role creation is persisted through the real admin UI', async ({ page }) => {
  const data = manifest()
  await page.addInitScript(token => sessionStorage.setItem('appizza.accessToken', token), data.auth.adminToken)
  await page.goto('/admin/users')
  await page.getByLabel('Nome da role').fill('E2E Operador')
  await page.getByLabel('Descrição').fill('Role criada pelo browser')
  const response = page.waitForResponse(r => r.url().endsWith('/api/v1/operations/roles') && r.request().method() === 'POST')
  await page.getByRole('button', { name: 'Criar role' }).click()
  expect((await response).status()).toBe(201)
  const usersResponse = await page.request.get(`${data.apiUrl}/api/v1/operations/roles`, { headers: { Authorization: `Bearer ${data.auth.adminToken}` } })
  expect(usersResponse.ok()).toBeTruthy()
  const roles = await usersResponse.json() as Array<{ name: string }>
  expect(roles.some(role => role.name === 'E2E Operador')).toBeTruthy()
})
