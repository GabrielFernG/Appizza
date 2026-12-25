<template>
  <div>
    <div class="d-flex align-center mb-4">
      <h1 class="text-h5">Resumo operacional</h1>
      <v-spacer />
      <v-btn variant="outlined" @click="load">Atualizar</v-btn>
    </div>
    <v-row class="mb-4">
      <v-col cols="12" md="4"><v-text-field v-model="from" type="date" label="De" /></v-col>
      <v-col cols="12" md="4"><v-text-field v-model="to" type="date" label="Até" /></v-col>
      <v-col cols="12" md="4" class="d-flex align-center"><v-btn color="primary" @click="load">Aplicar período</v-btn></v-col>
    </v-row>
    <v-progress-linear v-if="loading" indeterminate />
    <v-alert v-else-if="error" type="error">{{ error }}</v-alert>
    <v-alert v-else-if="!data" type="info">Nenhum dado disponível para o período.</v-alert>
    <v-row v-else>
      <v-col v-for="item in metrics" :key="item.label" cols="12" md="4">
        <v-card><v-card-title>{{ item.label }}</v-card-title><v-card-text class="text-h6">{{ item.value.toFixed(2) }}</v-card-text></v-card>
      </v-col>
    </v-row>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { appAuth } from '../services/auth';
import { AdminFoundationApi, type ReportingSummary } from '../services/adminFoundationApi';

const api = new AdminFoundationApi(appAuth);
const data = ref<ReportingSummary | null>(null);
const loading = ref(false);
const error = ref('');
const from = ref('');
const to = ref('');
const metrics = computed(() => data.value ? [
  { label: 'Valor bruto', value: data.value.orderedGross },
  { label: 'Descontos', value: data.value.discounts },
  { label: 'Pagamentos aprovados', value: data.value.approvedPayments },
  { label: 'Refunds concluídos', value: data.value.refunded },
  { label: 'Líquido coletado', value: data.value.netCollected }
] : []);

async function load() {
  loading.value = true;
  error.value = '';
  try {
    data.value = await api.getReportingSummary(from.value || undefined, to.value || undefined);
  } catch {
    error.value = 'Não foi possível carregar o relatório.';
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>
