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
