<template>
  <div class="auth-container">
    <div class="auth-card">
      <div class="auth-header">
        <h1 class="auth-logo">Antigravity Chat</h1>
        <p class="auth-subtitle">Uçtan Uca Şifreli Mesajlaşma</p>
      </div>

      <form @submit.prevent="handleSubmit">
        <div class="form-group">
          <label class="form-label" for="username">Kullanıcı Adı</label>
          <input
            id="username"
            v-model="username"
            type="text"
            required
            class="form-input"
            placeholder="Kullanıcı adınızı girin"
            :disabled="loading"
          />
        </div>

        <div class="form-group">
          <label class="form-label" for="password">Şifre</label>
          <input
            id="password"
            v-model="password"
            type="password"
            required
            class="form-input"
            placeholder="••••••••"
            :disabled="loading"
          />
        </div>

        <div v-if="error" class="text-danger text-center" style="margin-bottom: 16px; font-size: 14px;">
          {{ error }}
        </div>

        <div v-if="infoMessage" style="color: #34d399; margin-bottom: 16px; font-size: 14px;" class="text-center">
          {{ infoMessage }}
        </div>

        <button type="submit" class="auth-btn" :disabled="loading">
          <span v-if="loading" class="spinner" style="margin-right: 8px;"></span>
          <span>{{ isRegister ? 'Kayıt Ol' : 'Giriş Yap' }}</span>
        </button>
      </form>

      <div class="auth-footer">
        <p v-if="!isRegister">
          Hesabınız yok mu?
          <a href="#" class="auth-link" @click.prevent="toggleMode">Kayıt Ol</a>
        </p>
        <p v-else>
          Zaten hesabınız var mı?
          <a href="#" class="auth-link" @click.prevent="toggleMode">Giriş Yap</a>
        </p>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue';
import { 
  generateRsaKeyPair, 
  exportPublicKey, 
  storePrivateKey,
  retrievePrivateKey,
  encryptPrivateKeyWithPassword,
  decryptPrivateKeyWithPassword
} from '../utils/crypto';

const API_BASE = 'http://localhost:5034/api';

const emit = defineEmits<{
  (e: 'login-success', data: { token: string; user: { id: string; username: string; publicKey: string } }): void;
}>();

const username = ref('');
const password = ref('');
const isRegister = ref(false);
const loading = ref(false);
const error = ref('');
const infoMessage = ref('');

const toggleMode = () => {
  isRegister.value = !isRegister.value;
  error.value = '';
  infoMessage.value = '';
};

const handleSubmit = async () => {
  error.value = '';
  infoMessage.value = '';
  loading.value = true;

  try {
    if (isRegister.value) {
      // 1. Generate RSA key pair for E2EE
      infoMessage.value = 'E2EE anahtarları oluşturuluyor...';
      const keyPair = await generateRsaKeyPair();
      const publicKeyJwk = await exportPublicKey(keyPair.publicKey);

      // Encrypt private key for backup
      const encryptedPrivateKey = await encryptPrivateKeyWithPassword(keyPair.privateKey, password.value, username.value);

      // 2. Send registration request to backend
      infoMessage.value = 'Sunucuya kaydolunuyor...';
      const response = await fetch(`${API_BASE}/auth/register`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          username: username.value,
          password: password.value,
          publicKey: publicKeyJwk,
          encryptedPrivateKey
        })
      });

      if (!response.ok) {
        const errMsg = await response.text();
        throw new Error(errMsg || 'Kayıt başarısız oldu.');
      }

      // 3. Save RSA Private key locally in IndexedDB
      await storePrivateKey(username.value.toLowerCase(), keyPair.privateKey);

      infoMessage.value = 'Kayıt başarılı! Şimdi giriş yapabilirsiniz.';
      isRegister.value = false;
      password.value = '';
    } else {
      // Login mode
      infoMessage.value = 'Giriş yapılıyor...';
      const response = await fetch(`${API_BASE}/auth/login`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          username: username.value,
          password: password.value
        })
      });

      if (!response.ok) {
        const errMsg = await response.text();
        throw new Error(errMsg || 'Giriş başarısız oldu.');
      }

      const data = await response.json();
      const token = data.token;
      const user = data.user;

      // Check if E2EE private key exists locally
      let localPrivateKey = await retrievePrivateKey(username.value.toLowerCase());
      
      if (!localPrivateKey) {
        // Attempt to restore from backend backup first
        if (user.encryptedPrivateKey) {
          try {
            infoMessage.value = 'Sunucudaki şifreli anahtarınız indiriliyor...';
            const restoredPrivateKey = await decryptPrivateKeyWithPassword(user.encryptedPrivateKey, password.value, username.value);
            await storePrivateKey(username.value.toLowerCase(), restoredPrivateKey);
            localPrivateKey = restoredPrivateKey;
            infoMessage.value = 'Anahtar başarıyla geri yüklendi.';
          } catch (err) {
            console.error('Failed to decrypt backed up key:', err);
            // Fallback: if decryption fails (e.g. password changed?), generate new
          }
        }

        if (!localPrivateKey) {
          // Logged in from a new device/browser and no backup exists (or decryption failed)
          infoMessage.value = 'Yeni cihaz algılandı. Yeni E2EE anahtarları oluşturuluyor...';
          const keyPair = await generateRsaKeyPair();
          const publicKeyJwk = await exportPublicKey(keyPair.publicKey);
          const encryptedPrivateKey = await encryptPrivateKeyWithPassword(keyPair.privateKey, password.value, username.value);

          // Store private key locally
          await storePrivateKey(username.value.toLowerCase(), keyPair.privateKey);

          // Update public key and encrypted backup on backend
          const updateResponse = await fetch(`${API_BASE}/users/public-key`, {
            method: 'PUT',
            headers: {
              'Content-Type': 'application/json',
              'Authorization': `Bearer ${token}`
            },
            body: JSON.stringify({ publicKey: publicKeyJwk, encryptedPrivateKey })
          });

          if (!updateResponse.ok) {
            throw new Error('Yeni cihaz anahtarları sunucuya kaydedilemedi.');
          }

          user.publicKey = publicKeyJwk;
          alert('Yeni bir cihazdan giriş yaptınız. Sunucuda yedeğiniz bulunmadığı için yeni uçtan uca şifreleme anahtarları oluşturuldu ve yedeklendi. Eski mesajlarınız okunamayabilir.');
        }
      }

      // Emit success
      emit('login-success', { token, user });
    }
  } catch (err: any) {
    console.error(err);
    error.value = err.message || 'Bir hata oluştu.';
  } finally {
    loading.value = false;
  }
};
</script>
