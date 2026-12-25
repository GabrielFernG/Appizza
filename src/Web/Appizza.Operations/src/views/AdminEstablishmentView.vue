<template>
  <div>
    <div class="d-flex align-center mb-4"><div><h1 class="text-h5">Estabelecimento</h1><p class="text-body-2 text-medium-emphasis">Dados cadastrais e configurações atuais</p></div><v-spacer /><v-btn variant="outlined" :loading="loading" @click="load">Atualizar</v-btn></div>
    <v-progress-linear v-if="loading" indeterminate />
    <v-alert v-else-if="error" type="error">{{ error }} <v-btn variant="text" @click="load">Tentar novamente</v-btn></v-alert>
    <template v-else-if="data">
      <v-row>
        <v-col cols="12" md="6"><v-card><v-card-title>Dados cadastrais</v-card-title><v-card-text><p><strong>{{ data.establishment.tradeName }}</strong></p><p>Código: {{ data.establishment.publicCode }}</p><p v-if="data.establishment.legalName">Razão social: {{ data.establishment.legalName }}</p><p>Status: {{ data.establishment.status }}</p><p>Fuso horário: {{ data.establishment.timezone }}</p><p>Moeda: {{ data.establishment.currencyCode }}</p></v-card-text></v-card></v-col>
        <v-col cols="12" md="6"><v-card><v-card-title>Endereço</v-card-title><v-card-text v-if="data.address"><p>{{ data.address.street }}{{ data.address.number ? `, ${data.address.number}` : '' }}</p><p v-if="data.address.complement">{{ data.address.complement }}</p><p>{{ data.address.city }} - {{ data.address.state }}</p><p v-if="data.address.postalCode">CEP: {{ data.address.postalCode }}</p></v-card-text><v-card-text v-else>Endereço não cadastrado.</v-card-text></v-card></v-col>
        <v-col cols="12" md="6"><v-card><v-card-title>Horários</v-card-title><v-card-text v-if="data.businessHours.length"><v-list><v-list-item v-for="hour in data.businessHours" :key="hour.id">Dia {{ hour.dayOfWeek }}: {{ hour.openingTime }} - {{ hour.closingTime }}<span v-if="!hour.active"> (inativo)</span></v-list-item></v-list></v-card-text><v-card-text v-else>Nenhum horário configurado.</v-card-text></v-card></v-col>
        <v-col cols="12" md="6"><v-card><v-card-title>Configurações</v-card-title><v-card-text v-if="data.settings.length"><v-list><v-list-item v-for="setting in data.settings" :key="setting.key"><v-list-item-title>{{ setting.key }}</v-list-item-title><v-list-item-subtitle>{{ setting.value === null ? 'Não configurado' : String(setting.value) }}</v-list-item-subtitle></v-list-item></v-list></v-card-text><v-card-text v-else>Nenhuma configuração disponível.</v-card-text></v-card></v-col>
      </v-row>
    </template>
  </div>
</template>
<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { appAuth } from '../services/auth'
import { AdminEstablishmentApi, type AdminEstablishment } from '../services/adminEstablishmentApi'
const api = new AdminEstablishmentApi(appAuth)
const data = ref<AdminEstablishment | null>(null); const loading = ref(false); const error = ref('')
async function load() { loading.value = true; error.value = ''; try { data.value = await api.get() } catch { error.value = 'Não foi possível carregar o estabelecimento.' } finally { loading.value = false } }
onMounted(load)
</script>
