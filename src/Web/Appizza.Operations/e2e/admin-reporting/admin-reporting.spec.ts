import { expect, test } from '@playwright/test'
import { readFileSync } from 'node:fs'

function manifest(): { auth: { adminToken: string } } {
  return JSON.parse(readFileSync(process.env.APPIZZA_E2E_MANIFEST!, 'utf8'))
}

test('admin reporting route loads with real authentication', async ({ page }) => {
  await page.addInitScript(token => sessionStorage.setItem('appizza.accessToken', token), manifest().auth.adminToken)
  const response = await page.goto('/admin/reporting')
  expect(response?.ok()).toBeTruthy()
  await expect(page.getByRole('heading', { name: /report/i })).toBeVisible()
})
