const DB_NAME = 'E2EEChatDB';
const STORE_NAME = 'PrivateKeys';

function getDB(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, 1);
    request.onupgradeneeded = () => {
      const db = request.result;
      if (!db.objectStoreNames.contains(STORE_NAME)) {
        db.createObjectStore(STORE_NAME);
      }
    };
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

export async function storePrivateKey(userId: string, privateKey: CryptoKey): Promise<void> {
  const db = await getDB();
  return new Promise((resolve, reject) => {
    const tx = db.transaction(STORE_NAME, 'readwrite');
    const store = tx.objectStore(STORE_NAME);
    const request = store.put(privateKey, userId);
    request.onsuccess = () => resolve();
    request.onerror = () => reject(request.error);
  });
}

export async function retrievePrivateKey(userId: string): Promise<CryptoKey | null> {
  const db = await getDB();
  return new Promise((resolve, reject) => {
    const tx = db.transaction(STORE_NAME, 'readonly');
    const store = tx.objectStore(STORE_NAME);
    const request = store.get(userId);
    request.onsuccess = () => resolve(request.result || null);
    request.onerror = () => reject(request.error);
  });
}

// Generate RSA-OAEP Key Pair for E2EE key exchange
export async function generateRsaKeyPair(): Promise<CryptoKeyPair> {
  return window.crypto.subtle.generateKey(
    {
      name: 'RSA-OAEP',
      modulusLength: 2048,
      publicExponent: new Uint8Array([1, 0, 1]),
      hash: 'SHA-256'
    },
    true, // Must be extractable to save in IndexedDB
    ['encrypt', 'decrypt']
  );
}

// Export RSA Public Key as JWK string
export async function exportPublicKey(key: CryptoKey): Promise<string> {
  const jwk = await window.crypto.subtle.exportKey('jwk', key);
  return JSON.stringify(jwk);
}

// Import RSA Public Key from JWK string
export async function importPublicKey(jwkStr: string): Promise<CryptoKey> {
  const jwk = JSON.parse(jwkStr);
  return window.crypto.subtle.importKey(
    'jwk',
    jwk,
    {
      name: 'RSA-OAEP',
      hash: 'SHA-256'
    },
    true,
    ['encrypt']
  );
}

// Generate random AES-GCM Key (for symmetric message encryption)
export async function generateAesKey(): Promise<CryptoKey> {
  return window.crypto.subtle.generateKey(
    {
      name: 'AES-GCM',
      length: 256
    },
    true,
    ['encrypt', 'decrypt']
  );
}

// Encrypt AES key using RSA Public Key
export async function encryptAesKey(aesKey: CryptoKey, rsaPublicKey: CryptoKey): Promise<string> {
  const rawAesKey = await window.crypto.subtle.exportKey('raw', aesKey);
  const encryptedBuffer = await window.crypto.subtle.encrypt(
    { name: 'RSA-OAEP' },
    rsaPublicKey,
    rawAesKey
  );
  return arrayBufferToBase64(encryptedBuffer);
}

// Decrypt AES key using RSA Private Key
export async function decryptAesKey(encryptedKeyBase64: string, rsaPrivateKey: CryptoKey): Promise<CryptoKey> {
  const encryptedBuffer = base64ToArrayBuffer(encryptedKeyBase64);
  const decryptedBuffer = await window.crypto.subtle.decrypt(
    { name: 'RSA-OAEP' },
    rsaPrivateKey,
    encryptedBuffer
  );
  return window.crypto.subtle.importKey(
    'raw',
    decryptedBuffer,
    { name: 'AES-GCM' },
    true,
    ['encrypt', 'decrypt']
  );
}

// Encrypt payload (text/file details) using AES-GCM key
export async function encryptContent(content: string, aesKey: CryptoKey): Promise<{ ciphertext: string; iv: string }> {
  const iv = window.crypto.getRandomValues(new Uint8Array(12));
  const encoder = new TextEncoder();
  const data = encoder.encode(content);
  
  const encryptedBuffer = await window.crypto.subtle.encrypt(
    {
      name: 'AES-GCM',
      iv: iv
    },
    aesKey,
    data
  );

  return {
    ciphertext: arrayBufferToBase64(encryptedBuffer),
    iv: arrayBufferToBase64(iv.buffer)
  };
}

// Decrypt payload using AES-GCM key
export async function decryptContent(ciphertextBase64: string, ivBase64: string, aesKey: CryptoKey): Promise<string> {
  const ciphertext = base64ToArrayBuffer(ciphertextBase64);
  const iv = base64ToArrayBuffer(ivBase64);

  const decryptedBuffer = await window.crypto.subtle.decrypt(
    {
      name: 'AES-GCM',
      iv: iv
    },
    aesKey,
    ciphertext
  );

  const decoder = new TextDecoder();
  return decoder.decode(decryptedBuffer);
}

// Import AES key directly from raw base64 (e.g. for group keys)
export async function importAesKey(base64Key: string): Promise<CryptoKey> {
  const rawKey = base64ToArrayBuffer(base64Key);
  return window.crypto.subtle.importKey(
    'raw',
    rawKey,
    { name: 'AES-GCM' },
    true,
    ['encrypt', 'decrypt']
  );
}

// Export AES key as base64 string
export async function exportAesKey(aesKey: CryptoKey): Promise<string> {
  const rawKey = await window.crypto.subtle.exportKey('raw', aesKey);
  return arrayBufferToBase64(rawKey);
}

// Encrypt a file (blob) returning the encrypted blob, and the AES key and IV (both as base64 string)
export async function encryptFile(file: File): Promise<{ encryptedBlob: Blob; keyBase64: string; ivBase64: string }> {
  const aesKey = await generateAesKey();
  const iv = window.crypto.getRandomValues(new Uint8Array(12));
  const fileData = await file.arrayBuffer();

  const encryptedBuffer = await window.crypto.subtle.encrypt(
    {
      name: 'AES-GCM',
      iv: iv
    },
    aesKey,
    fileData
  );

  const keyBase64 = await exportAesKey(aesKey);
  const ivBase64 = arrayBufferToBase64(iv.buffer);
  const encryptedBlob = new Blob([encryptedBuffer], { type: 'application/octet-stream' });

  return { encryptedBlob, keyBase64, ivBase64 };
}

// Decrypt an encrypted ArrayBuffer back into a Blob of the original type
export async function decryptFile(encryptedBuffer: ArrayBuffer, keyBase64: string, ivBase64: string, mimeType: string): Promise<Blob> {
  const aesKey = await importAesKey(keyBase64);
  const iv = base64ToArrayBuffer(ivBase64);

  const decryptedBuffer = await window.crypto.subtle.decrypt(
    {
      name: 'AES-GCM',
      iv: iv
    },
    aesKey,
    encryptedBuffer
  );

  return new Blob([decryptedBuffer], { type: mimeType });
}

// Helper: Convert ArrayBuffer to Base64 String
function arrayBufferToBase64(buffer: ArrayBuffer): string {
  const bytes = new Uint8Array(buffer);
  let binary = '';
  for (let i = 0; i < bytes.byteLength; i++) {
    binary += String.fromCharCode(bytes[i]);
  }
  return window.btoa(binary);
}

// Helper: Convert Base64 String to ArrayBuffer
function base64ToArrayBuffer(base64: string): ArrayBuffer {
  const binaryString = window.atob(base64);
  const bytes = new Uint8Array(binaryString.length);
  for (let i = 0; i < binaryString.length; i++) {
    bytes[i] = binaryString.charCodeAt(i);
  }
  return bytes.buffer;
}

// Derive an AES-GCM key from a user password and salt (username)
export async function deriveKeyFromPassword(password: string, salt: string): Promise<CryptoKey> {
  const enc = new TextEncoder();
  const keyMaterial = await window.crypto.subtle.importKey(
    'raw',
    enc.encode(password),
    { name: 'PBKDF2' },
    false,
    ['deriveBits', 'deriveKey']
  );
  
  return window.crypto.subtle.deriveKey(
    {
      name: 'PBKDF2',
      salt: enc.encode(salt.toLowerCase()),
      iterations: 100000,
      hash: 'SHA-256'
    },
    keyMaterial,
    { name: 'AES-GCM', length: 256 },
    true,
    ['encrypt', 'decrypt']
  );
}

// Encrypt the RSA private key with the user's password
export async function encryptPrivateKeyWithPassword(privateKey: CryptoKey, password: string, salt: string): Promise<string> {
  const exported = await window.crypto.subtle.exportKey('pkcs8', privateKey);
  const derivedKey = await deriveKeyFromPassword(password, salt);
  
  const iv = window.crypto.getRandomValues(new Uint8Array(12));
  const encryptedBuffer = await window.crypto.subtle.encrypt(
    { name: 'AES-GCM', iv },
    derivedKey,
    exported
  );
  
  const resultBuffer = new Uint8Array(iv.length + encryptedBuffer.byteLength);
  resultBuffer.set(iv, 0);
  resultBuffer.set(new Uint8Array(encryptedBuffer), iv.length);
  
  return arrayBufferToBase64(resultBuffer.buffer);
}

// Decrypt the RSA private key using the user's password
export async function decryptPrivateKeyWithPassword(encryptedBase64: string, password: string, salt: string): Promise<CryptoKey> {
  const derivedKey = await deriveKeyFromPassword(password, salt);
  const data = new Uint8Array(base64ToArrayBuffer(encryptedBase64));
  
  const iv = data.slice(0, 12);
  const ciphertext = data.slice(12);
  
  const decryptedBuffer = await window.crypto.subtle.decrypt(
    { name: 'AES-GCM', iv },
    derivedKey,
    ciphertext
  );
  
  return window.crypto.subtle.importKey(
    'pkcs8',
    decryptedBuffer,
    { name: 'RSA-OAEP', hash: 'SHA-256' },
    true,
    ['decrypt']
  );
}
