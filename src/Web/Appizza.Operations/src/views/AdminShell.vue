<template>
  <v-container class="admin-shell" fluid>
    <v-card>
      <v-toolbar color="transparent">
        <v-toolbar-title>Admin</v-toolbar-title>
        <v-spacer />
        <span v-if="auth.user" class="text-body-2 mr-4">{{ auth.user.name }}</span>
        <v-btn variant="text" to="/">Operations</v-btn>
      </v-toolbar>
      <v-divider />
      <v-layout>
        <v-navigation-drawer permanent width="220">
          <v-list aria-label="Administração">
            <v-list-item v-if="auth.has('catalog.read')" to="/admin/catalog" title="Catalog" />
            <v-list-item v-if="auth.has('establishments.view')" to="/admin/establishment" title="Estabelecimento" />
            <v-list-item v-if="auth.has('identity.users.view')" to="/admin/users" title="Usuários" />
            <v-list-item v-if="auth.has('establishments.view')" to="/admin/reporting" title="Reporting" />
            <v-list-item v-if="auth.has('devices.view')" to="/admin/devices" title="Devices" />
            <v-list-item v-if="auth.has('tables.view')" to="/admin/tables" title="Mesas" />
          </v-list>
        </v-navigation-drawer>
        <v-main>
          <v-container fluid><router-view /></v-container>
        </v-main>
      </v-layout>
    </v-card>
  </v-container>
</template>

<script setup lang="ts">
import { appAuth as auth } from '../services/auth'
</script>
