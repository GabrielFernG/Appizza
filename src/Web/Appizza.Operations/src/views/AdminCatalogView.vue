<template>
  <v-container class="pa-0" data-testid="admin-catalog-view">
    <div class="d-flex align-center justify-space-between mb-4">
      <div><h1 class="text-h4">Catalog</h1><p class="text-medium-emphasis">Consulta administrativa do catálogo deste estabelecimento.</p></div>
      <v-btn variant="outlined" :loading="loading || availabilityLoading" @click="load">Atualizar</v-btn>
    </div>
    <v-progress-linear v-if="loading" indeterminate class="mb-4" aria-label="Carregando catálogo" />
    <v-alert v-if="error" type="error" class="mb-4" data-testid="catalog-error">{{ error }} <template #append><v-btn variant="text" @click="load">Tentar novamente</v-btn></template></v-alert>
    <v-alert v-if="availabilityError" type="warning" class="mb-4" data-testid="availability-error">{{ availabilityError }} <template #append><v-btn variant="text" @click="loadAvailability">Tentar novamente</v-btn></template></v-alert>
    <v-card class="mb-4" data-testid="catalog-publication">
      <v-card-title>Publicação</v-card-title>
      <v-progress-linear v-if="publicationLoading" indeterminate aria-label="Carregando publicação" />
      <v-card-text v-if="publicationError" class="text-error">{{ publicationError }} <v-btn variant="text" @click="loadPublication">Tentar novamente</v-btn></v-card-text>
      <v-card-text v-else-if="!publicationLoading && !publication">
        <div>Catálogo ainda não publicado.</div>
        <v-btn v-if="auth.has('catalog.read')" :loading="validationLoading" :disabled="validationLoading" class="mt-2" @click="validate">Validar catálogo</v-btn>
        <v-btn v-if="auth.has('catalog.publish')" :loading="publishLoading" :disabled="publishLoading" class="mt-2 ml-2" @click="publish">Publicar catálogo</v-btn>
        <v-alert v-if="validationResult" :type="validationResult.valid ? 'success' : 'warning'" class="mt-3">{{ validationResult.valid ? 'Catálogo válido para publicação.' : 'Catálogo possui erros de validação.' }}<ul v-if="validationResult.errors.length"><li v-for="item in validationResult.errors" :key="item">{{ item }}</li></ul></v-alert>
      </v-card-text>
      <v-card-text v-else>
        <div>Revisão {{ publication?.catalogVersion ?? '—' }} publicada em {{ publication?.publishedAt ?? '—' }}.</div>
        <div class="text-caption">Disponibilidade publicada: {{ publication?.availabilityVersion ?? '—' }}</div>
        <v-alert v-if="validationResult" :type="validationResult.valid ? 'success' : 'warning'" class="mt-3">{{ validationResult.valid ? 'Catálogo válido para publicação.' : 'Catálogo possui erros de validação.' }}<ul v-if="validationResult.errors.length"><li v-for="item in validationResult.errors" :key="item">{{ item }}</li></ul></v-alert>
        <v-btn v-if="auth.has('catalog.read')" :loading="validationLoading" :disabled="validationLoading" class="mt-2" @click="validate">Validar catálogo</v-btn>
        <v-btn v-if="auth.has('catalog.publish')" :loading="publishLoading" :disabled="publishLoading" class="mt-2 ml-2" @click="publish">Publicar nova revisão</v-btn>
      </v-card-text>
    </v-card>
    <v-row>
      <v-col cols="12" md="5"><v-card data-testid="catalog-categories">
        <v-card-title>Categorias ({{ categories.length }})</v-card-title>
        <v-card-text v-if="!loading && !categories.length" class="text-medium-emphasis">Nenhuma categoria cadastrada.</v-card-text>
        <v-list v-else><v-list-item v-for="category in categories" :key="category.id" :title="category.name" :subtitle="`Ordem ${category.displayOrder}`"><template #append><v-chip size="small" :color="statusColor(category.status)">{{ category.status }}</v-chip></template></v-list-item></v-list>
      </v-card></v-col>
      <v-col cols="12" md="7"><v-card data-testid="catalog-products">
        <v-card-title>Produtos ({{ products.length }})</v-card-title>
        <v-card-text v-if="!loading && !products.length" class="text-medium-emphasis">Nenhum produto cadastrado.</v-card-text>
        <v-list v-else><v-list-item v-for="product in products" :key="product.id" :title="product.name" :subtitle="productSubtitle(product)"><template #append><div class="d-flex align-center ga-2"><span v-if="variantsByProduct[product.id]" class="text-caption">{{ variantsByProduct[product.id].length }} variante(s)</span><v-chip size="small" :color="statusColor(product.status)">{{ product.status }}</v-chip><v-btn v-if="auth.has('catalog.availability.manage')" size="small" :loading="pending[product.id]" :disabled="pending[product.id]" @click="changeProduct(product.id, !productAvailability(product.id).explicitlyAvailable)">{{ availabilityLabel(productAvailability(product.id)) }}</v-btn><span v-else class="text-caption">{{ availabilityLabel(productAvailability(product.id)) }}</span></div></template></v-list-item></v-list>
      </v-card></v-col>
    </v-row>
    <v-card v-if="products.some(product => (variantsByProduct[product.id] ?? []).length)" class="mt-4" data-testid="catalog-variants">
      <v-card-title>Variantes</v-card-title>
      <v-list><template v-for="product in products" :key="product.id"><v-list-item v-for="variant in variantsByProduct[product.id] ?? []" :key="variant.id" :title="`${product.name} — ${variant.name}`" :subtitle="`${variant.basePrice}`"><template #append><v-btn v-if="auth.has('catalog.availability.manage')" size="small" :loading="pending[variant.id]" :disabled="pending[variant.id]" @click="changeVariant(variant.id, !variantAvailability(variant.id).explicitlyAvailable)">{{ availabilityLabel(variantAvailability(variant.id)) }}</v-btn><span v-else class="text-caption">{{ availabilityLabel(variantAvailability(variant.id)) }}</span></template></v-list-item></template></v-list>
    </v-card>
  </v-container>
</template>
<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { appAuth } from '../services/auth'
import { CatalogApi, type CatalogAvailability, type CatalogAvailabilityRow, type CatalogCategory, type CatalogProduct, type CatalogPublication, type CatalogValidation, type CatalogVariant } from '../services/catalogApi'
import { IntentKey } from '../services/idempotency'
import { ApiProblem } from '../services/problemDetails'

const auth = appAuth; const api = new CatalogApi(auth); const intents = new IntentKey()
const categories = ref<CatalogCategory[]>([]); const products = ref<CatalogProduct[]>([]); const variants = ref<CatalogVariant[]>([])
const availability = ref<CatalogAvailability>({ availabilityVersion: 0, ingredients: [], products: [], variants: [] })
const loading = ref(false); const availabilityLoading = ref(false); const publicationLoading = ref(false); const validationLoading = ref(false); const publishLoading = ref(false); const error = ref(''); const availabilityError = ref(''); const publicationError = ref(''); const validationError = ref(''); const publication = ref<CatalogPublication | null>(null); const validationResult = ref<CatalogValidation | null>(null); const pending = reactive<Record<string, boolean>>({})
const variantsByProduct = computed<Record<string, CatalogVariant[]>>(() => variants.value.reduce<Record<string, CatalogVariant[]>>((groups, variant) => { groups[variant.productId] ??= []; groups[variant.productId].push(variant); return groups }, {}))
const statusColor = (status: string): string => status === 'active' ? 'success' : status === 'archived' ? 'grey' : 'warning'
const productSubtitle = (product: CatalogProduct): string => `${product.productType} · ${categories.value.find(category => category.id === product.primaryCategoryId)?.name ?? 'Sem categoria'}`
const emptyAvailability = (id: string): CatalogAvailabilityRow => ({ productId: id, explicitlyAvailable: true, effectivelyAvailable: true, updatedAt: '', version: 0 })
const productAvailability = (id: string): CatalogAvailabilityRow => availability.value.products.find(row => row.productId === id) ?? emptyAvailability(id)
const variantAvailability = (id: string): CatalogAvailabilityRow => availability.value.variants.find(row => row.productVariantId === id) ?? emptyAvailability(id)
const availabilityLabel = (row: CatalogAvailabilityRow): string => row.effectivelyAvailable ? 'Disponível' : row.derivedReason ?? row.reason ?? 'Indisponível'
const errorMessage = (reason: unknown): string => reason instanceof ApiProblem ? reason.problem.detail ?? reason.problem.title ?? 'Não foi possível carregar o catálogo.' : 'Não foi possível carregar o catálogo.'
async function loadAvailability(): Promise<void> { availabilityLoading.value = true; availabilityError.value = ''; try { availability.value = await api.getAvailability() } catch (reason) { availabilityError.value = errorMessage(reason) } finally { availabilityLoading.value = false } }
async function loadPublication(): Promise<void> { publicationLoading.value = true; publicationError.value = ''; try { publication.value = await api.getPublication() } catch (reason) { publicationError.value = errorMessage(reason) } finally { publicationLoading.value = false } }
async function load(): Promise<void> { loading.value = true; error.value = ''; await Promise.all([loadAvailability(), loadPublication(), (async () => { try { [categories.value, products.value, variants.value] = await Promise.all([api.getCategories(), api.getProducts(), api.getVariants()]) } catch (reason) { error.value = errorMessage(reason) } })()]); loading.value = false }
async function validate(): Promise<void> { validationLoading.value = true; validationError.value = ''; try { validationResult.value = await api.validateCatalog() } catch (reason) { validationError.value = errorMessage(reason) } finally { validationLoading.value = false } }
async function publish(): Promise<void> { if (!window.confirm('Publicar uma nova revisão do catálogo?')) return; publishLoading.value = true; const intent = 'catalog.publish'; try { await api.publishCatalog(intents.for(intent)); intents.clear(intent); await loadPublication(); await loadAvailability() } catch (reason) { publicationError.value = errorMessage(reason); await loadPublication() } finally { publishLoading.value = false } }
async function changeProduct(id: string, available: boolean): Promise<void> { const intent = `catalog.availability.product:${id}`; await change(id, () => api.changeProductAvailability(id, available, intents.for(intent)), intent) }
async function changeVariant(id: string, available: boolean): Promise<void> { const intent = `catalog.availability.variant:${id}`; await change(id, () => api.changeVariantAvailability(id, available, intents.for(intent)), intent) }
async function change(id: string, operation: () => Promise<unknown>, intent: string): Promise<void> { if (pending[id]) return; pending[id] = true; try { await operation(); intents.clear(intent); await loadAvailability() } catch (reason) { availabilityError.value = errorMessage(reason); await loadAvailability() } finally { pending[id] = false } }
onMounted(() => { void load() })
</script>
