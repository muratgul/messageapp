<template>
  <div class="app-root">
    <Chat 
      v-if="token && currentUser" 
      :token="token" 
      :currentUser="currentUser" 
      @logout="handleLogout"
    />
    <Login 
      v-else 
      @login-success="handleLoginSuccess"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted } from 'vue';
import Login from './components/Login.vue';
import Chat from './components/Chat.vue';

interface User {
  id: string;
  username: string;
  publicKey: string;
}

const token = ref<string | null>(null);
const currentUser = ref<User | null>(null);

const handleLoginSuccess = (data: { token: string; user: User }) => {
  token.value = data.token;
  currentUser.value = data.user;
  
  // Persist session
  localStorage.setItem('chat_token', data.token);
  localStorage.setItem('chat_user', JSON.stringify(data.user));
};

const handleLogout = () => {
  token.value = null;
  currentUser.value = null;
  
  // Clear persistent session
  localStorage.removeItem('chat_token');
  localStorage.removeItem('chat_user');
};

onMounted(() => {
  // Restore persistent session if exists
  const persistedToken = localStorage.getItem('chat_token');
  const persistedUser = localStorage.getItem('chat_user');
  
  if (persistedToken && persistedUser) {
    try {
      token.value = persistedToken;
      currentUser.value = JSON.parse(persistedUser);
    } catch (e) {
      console.error('Failed to parse persisted session:', e);
      handleLogout();
    }
  }
});
</script>

<style>
.app-root {
  min-height: 100vh;
  width: 100vw;
  margin: 0;
  padding: 0;
  overflow: hidden;
}
</style>
