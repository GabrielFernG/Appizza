<template>
  <div>
    <div class="d-flex align-center mb-4"><div><h1 class="text-h5">Estabelecimento</h1><p class="text-body-2">Dados cadastrais e configurações atuais</p></div><v-spacer /><v-btn variant="outlined" :loading="loading" @click="load">Atualizar</v-btn></div>
    <v-progress-linear v-if="loading" indeterminate />
    <v-alert v-else-if="error" type="error">{{ error }} <v-btn variant="text" @click="load">Tentar novamente</v-btn></v-alert>
    <template v-else-if="data">
      <v-row>
        <v-col cols="12" md="6"><v-card><v-card-title>Dados cadastrais</v-card-title><v-card-text><strong>{{ data.establishment.tradeName }}</strong><p>Código: {{ data.establishment.publicCode }}</p><p>Status: {{ data.establishment.status }}</p><p>Fuso horário: {{ data.establishment.timezone }}</p><p>Moeda: {{ data.establishment.currencyCode }}</p></v-card-text></v-card></v-col>
        <v-col cols="12" md="6"><v-card><v-card-title>Endereço</v-card-title><v-card-text v-if="data.address">{{ data.address.street }}{{ data.address.number ? `, ${data.address.number}` : '' }}<br>{{ data.address.city }} - {{ data.address.state }}</v-card-text><v-card-text v-else>Endereço não cadastrado.</v-card-text></v-card></v-col>
        <v-col cols="12" md="6"><v-card><v-card-title>Horários</v-card-title><v-card-text v-if="data.businessHours.length"><v-list><v-list-item v-for="hour in data.businessHours" :key="hour.id">Dia {{ hour.dayOfWeek }}: {{ hour.openingTime }} - {{ hour.closingTime }}</v-list-item></v-list></v-card-text><v-card-text v-else>Nenhum horário configurado.</v-card-text></v-card></v-col>
        <v-col cols="12"><v-card><v-card-title>Configurações operacionais</v-card-title><v-card-text v-if="data.settings.length"><v-row v-for="setting in data.settings" :key="setting.key" align="center"><v-col cols="12" md="5"><strong>{{ setting.key }}</strong></v-col><v-col cols="12" md="5"><v-text-field v-model="drafts[setting.key]" density="compact" :disabled="saving" /></v-col><v-col cols="12" md="2"><v-btn size="small" :loading="savingKey === setting.key" @click="save(setting)">Salvar</v-btn></v-col></v-row></v-card-text><v-card-text v-else>Nenhuma configuração disponível.</v-card-text></v-card></v-col>
      </v-row>
    </template>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { appAuth } from '../services/auth'
import { AdminEstablishmentApi, type AdminEstablishment, type AdminEstablishmentSetting } from '../services/adminEstablishmentApi'

const api = new AdminEstablishmentApi(appAuth)
const data = ref<AdminEstablishment | null>(null)
const loading = ref(false)
const saving = ref(false)
const savingKey = ref('')
const error = ref('')
const drafts = reactive<Record<string, string>>({})

async function load() {
  loading.value = true; error.value = ''
  try { data.value = await api.get(); data.value.settings.forEach(setting => { drafts[setting.key] = setting.value === null ? '' : String(setting.value) }) }
  catch { error.value = 'Não foi possível carregar o estabelecimento.' }
  finally { loading.value = false }
}

async function save(setting: AdminEstablishmentSetting) {
  saving.value = true; savingKey.value = setting.key; error.value = ''
  try { await api.updateSetting(setting.key, drafts[setting.key] ?? '', setting.version); await load() }
  catch { error.value = 'Não foi possível atualizar a configuração.' }
  finally { saving.value = false; savingKey.value = '' }
}

onMounted(load)
</script>
