import type { AuthContext } from './auth'
import { parseProblem } from './problemDetails'

export interface CatalogCategory {
  id: string
  parentCategoryId: string | null
  name: string
  description: string | null
  displayOrder: number
  status: string
  version: number
}

export interface CatalogProduct {
  id: string
  productType: string
  name: string
  shortName: string | null
  description: string | null
  internalCode: string | null
  primaryCategoryId: string | null
  status: string
  displayOrder: number
  requiresProduction: boolean
  allowsNotes: boolean
  maximumNoteLength: number | null
  version: number
}

export interface CatalogVariant {
  id: string
  productId: string
  name: string
  shortName: string | null
  internalCode: string | null
  barcode: string | null
  basePrice: number
  status: string
  displayOrder: number
  version: number
}

export interface CatalogAvailabilityRow {
  productId?: string
  productVariantId?: string
  explicitlyAvailable: boolean
  effectivelyAvailable: boolean
  reason?: string | null
  derivedReason?: string | null
  updatedAt: string
  version: number
}

export interface CatalogAvailability {
  availabilityVersion: number
  ingredients: CatalogAvailabilityRow[]
  products: CatalogAvailabilityRow[]
  variants: CatalogAvailabilityRow[]
}

export interface AvailabilityChangeResponse {
  changed: boolean
  explicitAvailable: boolean
  effectiveAvailable: boolean
  availabilityVersion: number
}

export interface CatalogPublication {
  id: string
  catalogVersion: number | null
  publishedAt: string | null
  semanticHash: string
  availabilityVersion: number
}

export interface CatalogValidation {
  valid: boolean
  errors: string[]
}

export interface CatalogPublishResult {
  catalogRevisionId: string
  catalogVersion: number
  semanticHash: string
  publishedAt: string
}

export class CatalogApi {
  constructor(private readonly auth: AuthContext, private readonly baseUrl = `${import.meta.env.VITE_APPIZZA_API_URL ?? ''}/api/v1`) {}
  private async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const response = await fetch(`${this.baseUrl}${path}`, { ...init, headers: { Authorization: `Bearer ${this.auth.token ?? ''}`, ...(init.headers ?? {}) } })
    if (!response.ok) throw await parseProblem(response)
    return await response.json() as T
  }
  async getCategories(): Promise<CatalogCategory[]> { return this.request('/operations/catalog/categories') }
  async getProducts(): Promise<CatalogProduct[]> { return this.request('/operations/catalog/products') }
  async getVariants(): Promise<CatalogVariant[]> { return this.request('/operations/catalog/product-variants') }
  async getAvailability(): Promise<CatalogAvailability> { return this.request('/operations/catalog/availability') }
  async getPublication(): Promise<CatalogPublication | null> {
    const response = await fetch(`${this.baseUrl}/operations/catalog/publication`, { headers: { Authorization: `Bearer ${this.auth.token ?? ''}` } })
    if (response.status === 404) return null
    if (!response.ok) throw await parseProblem(response)
    return await response.json() as CatalogPublication
  }
  async validateCatalog(): Promise<CatalogValidation> { return this.request('/operations/catalog/validate', { method: 'POST' }) }
  async publishCatalog(idempotencyKey: string): Promise<CatalogPublishResult> {
    const response = await fetch(`${this.baseUrl}/operations/catalog/publish`, { method: 'POST', headers: { Authorization: `Bearer ${this.auth.token ?? ''}`, 'Idempotency-Key': idempotencyKey } })
    if (!response.ok) throw await parseProblem(response)
    return await response.json() as CatalogPublishResult
  }
  async changeProductAvailability(id: string, available: boolean, idempotencyKey: string): Promise<AvailabilityChangeResponse> {
    return this.changeAvailability(`/operations/catalog/availability/products/${encodeURIComponent(id)}/change`, available, idempotencyKey)
  }
  async changeVariantAvailability(id: string, available: boolean, idempotencyKey: string): Promise<AvailabilityChangeResponse> {
    return this.changeAvailability(`/operations/catalog/availability/variants/${encodeURIComponent(id)}/change`, available, idempotencyKey)
  }
  private async changeAvailability(path: string, available: boolean, idempotencyKey: string): Promise<AvailabilityChangeResponse> {
    const response = await fetch(`${this.baseUrl}${path}`, { method: 'POST', headers: { Authorization: `Bearer ${this.auth.token ?? ''}`, 'Content-Type': 'application/json', 'Idempotency-Key': idempotencyKey }, body: JSON.stringify({ available }) })
    if (!response.ok) throw await parseProblem(response)
    return await response.json() as AvailabilityChangeResponse
  }
}
