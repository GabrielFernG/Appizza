<template>
  <div>
    <div class="d-flex align-center mb-4">
      <h1 class="text-h5">Usuários e roles</h1>
      <v-spacer />
      <v-btn variant="outlined" @click="load">Atualizar</v-btn>
    </div>
    <v-progress-linear v-if="loading" indeterminate />
    <v-alert v-else-if="error" type="error">{{ error }}</v-alert>
    <v-alert v-else-if="users.length === 0" type="info">Nenhum usuário encontrado.</v-alert>
    <v-table v-else>
      <thead><tr><th>Nome</th><th>Login</th><th>Status</th><th>Roles</th></tr></thead>
      <tbody>
        <tr v-for="user in users" :key="user.id">
          <td>{{ user.name }}</td><td>{{ user.login }}</td><td>{{ user.status }}</td>
          <td>{{ user.roles.join(', ') || 'Sem role' }}</td>
        </tr>
      </tbody>
    </v-table>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { appAuth } from '../services/auth';
import { AdminFoundationApi, type AdminUser } from '../services/adminFoundationApi';

const api = new AdminFoundationApi(appAuth);
const users = ref<AdminUser[]>([]);
const loading = ref(false);
const error = ref('');

async function load() {
  loading.value = true;
  error.value = '';
  try {
    users.value = await api.getUsers();
  } catch {
    error.value = 'Não foi possível carregar os usuários.';
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>
