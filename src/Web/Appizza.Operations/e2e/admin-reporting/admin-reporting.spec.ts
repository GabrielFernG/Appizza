import { expect, test } from '@playwright/test'
import { readFileSync } from 'node:fs'

function manifest(): { apiUrl: string; auth: { adminToken: string } } {
  return JSON.parse(readFileSync(process.env.APPIZZA_E2E_MANIFEST!, 'utf8'))
}

test('admin reporting route loads with real authentication', async ({ page }) => {
  await page.addInitScript(token => sessionStorage.setItem('appizza.accessToken', token), manifest().auth.adminToken)
  const response = await page.goto('/admin/reporting')
  expect(response?.ok()).toBeTruthy()
  await expect(page.getByRole('heading', { name: 'Resumo operacional' })).toBeVisible()
})

test('reporting summary uses the authenticated tenant and date contract', async ({ page }) => {
  const data = manifest()
  const response = await page.request.get(`${data.apiUrl}/api/v1/operations/reporting/summary?from=2026-01-01&to=2026-01-31`, { headers: { Authorization: `Bearer ${data.auth.adminToken}` } })
  expect(response.ok()).toBeTruthy()
  const body = await response.json() as Record<string, unknown>
  expect(body).toEqual(expect.objectContaining({ from: expect.any(String), to: expect.any(String), netCollected: expect.any(Number) }))
  expect(Number(body.orderNet)).toBe(Number(body.orderedGross) - Number(body.discounts))
  expect(Number(body.netCollected)).toBe(Number(body.approvedPayments) - Number(body.refunded))
})
