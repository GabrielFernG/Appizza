<template>
  <div>
    <div class="d-flex align-center mb-4"><h1 class="text-h5">Usuários e roles</h1><v-spacer /><v-btn variant="outlined" @click="load">Atualizar</v-btn></div>
    <v-alert v-if="error" type="error" class="mb-3">{{ error }}</v-alert>
    <v-card class="mb-4"><v-card-title>Novo usuário</v-card-title><v-card-text><v-row><v-col cols="12" md="3"><v-text-field v-model="draft.name" label="Nome" /></v-col><v-col cols="12" md="3"><v-text-field v-model="draft.login" label="Login" /></v-col><v-col cols="12" md="3"><v-text-field v-model="draft.password" label="Senha" type="password" /></v-col><v-col cols="12" md="3"><v-btn color="primary" :loading="saving" @click="create">Criar</v-btn></v-col></v-row></v-card-text></v-card>
    <v-card class="mb-4"><v-card-title>Nova role</v-card-title><v-card-text><v-text-field v-model="roleDraft.name" label="Nome da role" /><v-text-field v-model="roleDraft.description" label="Descrição" /><v-btn color="primary" :loading="saving" @click="createRole">Criar role</v-btn></v-card-text></v-card>
    <v-progress-linear v-if="loading" indeterminate />
    <v-table v-else><thead><tr><th>Nome</th><th>Login</th><th>Status</th><th>Roles</th><th>Ações</th></tr></thead><tbody><tr v-for="user in users" :key="user.id"><td><v-text-field v-model="names[user.id]" density="compact" /><v-btn size="small" @click="edit(user)">Salvar nome</v-btn></td><td>{{ user.login }}</td><td>{{ user.status }}</td><td>{{ user.roles.join(', ') || 'Sem role' }}</td><td><v-btn size="small" @click="toggle(user)">{{ user.status === 'active' ? 'Desativar' : 'Ativar' }}</v-btn><v-text-field v-model="passwords[user.id]" type="password" density="compact" label="Nova senha" /><v-btn size="small" @click="reset(user)">Redefinir</v-btn><v-select v-model="selectedRole[user.id]" :items="roles" item-title="name" item-value="id" density="compact" label="Role" @update:model-value="assign(user)" /></td></tr></tbody></v-table>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { appAuth } from '../services/auth'
import { AdminFoundationApi, type AdminRole, type AdminUser } from '../services/adminFoundationApi'
const api = new AdminFoundationApi(appAuth); const users = ref<AdminUser[]>([]); const roles = ref<AdminRole[]>([]); const loading = ref(false); const saving = ref(false); const error = ref(''); const selectedRole = reactive<Record<string, string>>({}); const names = reactive<Record<string, string>>({}); const passwords = reactive<Record<string, string>>({}); const draft = reactive({ name: '', login: '', password: '' }); const roleDraft = reactive({ name: '', description: '' })
async function load() { loading.value = true; error.value = ''; try { [users.value, roles.value] = await Promise.all([api.getUsers(), api.getRoles()]); users.value.forEach(user => { names[user.id] = user.name }) } catch { error.value = 'Não foi possível carregar usuários e roles.' } finally { loading.value = false } }
async function create() { saving.value = true; error.value = ''; try { await api.createUser(draft); draft.name = ''; draft.login = ''; draft.password = ''; await load() } catch { error.value = 'Não foi possível criar o usuário.' } finally { saving.value = false } }
async function createRole() { if (!roleDraft.name.trim()) return; saving.value = true; error.value = ''; try { await api.createRole({ name: roleDraft.name, description: roleDraft.description, permissionIds: [] }); roleDraft.name = ''; roleDraft.description = ''; await load() } catch { error.value = 'Não foi possível criar a role.' } finally { saving.value = false } }
async function toggle(user: AdminUser) { try { await api.changeUserStatus(user.id, user.status === 'active' ? 'inactive' : 'active', user.version ?? 0); await load() } catch { error.value = 'Não foi possível alterar o status.' } }
async function assign(user: AdminUser) { const roleId = selectedRole[user.id]; if (!roleId) return; try { await api.assignRole(user.id, roleId); await load() } catch { error.value = 'Não foi possível atribuir a role.' } }
async function edit(user: AdminUser) { try { await api.updateUser(user.id, { name: names[user.id] ?? user.name, version: user.version ?? 0 }); await load() } catch { error.value = 'Não foi possível editar o usuário.' } }
async function reset(user: AdminUser) { if (!passwords[user.id]) return; try { await api.resetPassword(user.id, passwords[user.id], user.version ?? 0); passwords[user.id] = ''; await load() } catch { error.value = 'Não foi possível redefinir a senha.' } }
onMounted(load)
</script>
