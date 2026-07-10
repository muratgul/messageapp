<template>
  <div class="chat-layout">
    <!-- Sidebar -->
    <div class="sidebar">
      <div class="sidebar-header">
        <div class="user-profile">
          <div class="avatar" style="cursor: pointer;" @click="openSettingsModal" title="Ayarları Aç">
            <img v-if="getUserAvatarUrl(currentUser.id)" :src="getUserAvatarUrl(currentUser.id)" class="avatar-img" />
            <template v-else>{{ ((currentUser as any).fullName || currentUser.username)[0].toUpperCase() }}</template>
          </div>
          <div class="profile-info">
            <span class="profile-name">{{ (currentUser as any).fullName || currentUser.username }}</span>
            <span class="profile-status">
              <span class="spinner" style="width: 8px; height: 8px; border-width: 1px;" v-if="connecting"></span>
              {{ connecting ? 'Bağlanıyor...' : 'Çevrimiçi' }}
            </span>
          </div>
        </div>
        <div class="header-actions">
          <button class="action-btn" :title="theme === 'dark' ? 'Açık Tema' : 'Karanlık Tema'" @click="toggleTheme">
            <Sun v-if="theme === 'dark'" :size="20" />
            <Moon v-else :size="20" />
          </button>
          <button class="action-btn" title="Yeni Birebir Sohbet" @click="showNewChatModal = true">
            <UserPlus :size="20" />
          </button>
          <button class="action-btn" title="Grup Oluştur" @click="openCreateGroupModal">
            <Users :size="20" />
          </button>
          <button class="action-btn" title="Çıkış Yap" @click="handleLogout">
            <LogOut :size="20" />
          </button>
        </div>
      </div>

      <!-- Search / Toggle -->
      <div class="search-box">
        <div class="search-input-wrapper">
          <Search class="search-icon" :size="18" />
          <input
            v-model="searchQuery"
            type="text"
            placeholder="Sohbet veya kullanıcı ara..."
            class="search-input"
          />
        </div>
      </div>

      <!-- Chat List -->
      <div class="chat-list">
        <div 
          v-for="chat in filteredChats" 
          :key="chat.id"
          class="chat-item"
          :class="{ active: activeChat && activeChat.id === chat.id }"
          @click="selectChat(chat)"
        >
          <div style="position: relative;">
            <div class="avatar" :style="chat.type === 'group' ? 'background: linear-gradient(135deg, #a78bfa, #8b5cf6);' : ''">
              <img v-if="chat.type === 'direct' && getUserAvatarUrl(chat.id)" :src="getUserAvatarUrl(chat.id)" class="avatar-img" />
              <template v-else>{{ chat.name[0] }}</template>
            </div>
            <div v-if="chat.type === 'direct' && isUserOnline(chat.id)" class="online-indicator"></div>
          </div>
          <div class="chat-item-details">
            <div class="chat-item-header">
              <span class="chat-item-name">{{ chat.name }}</span>
              <span class="chat-item-time" v-if="chat.lastMessage">{{ formatTime(chat.lastMessage.timestamp) }}</span>
            </div>
            <div class="chat-item-meta">
              <span class="chat-item-preview">
                <span v-if="chat.type === 'group' && chat.lastMessageSenderName" style="color: var(--accent);">
                  {{ chat.lastMessageSenderName }}: 
                </span>
                {{ chat.lastMessagePreview || 'Henüz mesaj yok' }}
              </span>
              <span v-if="chat.unreadCount > 0" class="badge">{{ chat.unreadCount }}</span>
            </div>
          </div>
        </div>
        <div v-if="filteredChats.length === 0" class="empty-state">
          <span>Sohbet bulunamadı</span>
        </div>
      </div>
    </div>

    <!-- Active Chat Window -->
    <div class="chat-window">
      <div v-if="activeChat" class="flex-grow active-chat-wrapper">
        <!-- Header -->
        <div class="chat-window-header">
          <template v-if="!forwardSelectionMode">
            <div class="chat-header-info">
              <div class="avatar" :style="activeChat.type === 'group' ? 'background: linear-gradient(135deg, #a78bfa, #8b5cf6);' : ''">
                <img v-if="activeChat.type === 'direct' && getUserAvatarUrl(activeChat.id)" :src="getUserAvatarUrl(activeChat.id)" class="avatar-img" />
                <template v-else>{{ activeChat.name[0] }}</template>
              </div>
              <div class="chat-header-meta">
                <span class="chat-header-name">{{ activeChat.name }}</span>
                <span class="chat-header-status" :style="{ color: activeChat.type === 'direct' && isUserOnline(activeChat.id) ? 'var(--primary)' : '' }">
                  {{ activeChat.type === 'group' ? 'Grup Sohbeti' : (isUserOnline(activeChat.id) ? 'Çevrimiçi' : 'Çevrimdışı') }}
                </span>
              </div>
            </div>
            <div style="display: flex; align-items: center; gap: 16px;">
              <button 
                v-if="activeChat.type === 'group'" 
                class="action-btn" 
                title="Grup Detayları" 
                @click="openGroupDetails"
              >
                <Info :size="20" />
              </button>
              <div style="display: flex; align-items: center; gap: 8px; color: var(--primary); font-size: 13px; font-weight: 500;">
                <Shield :size="16" />
                <span>Uçtan Uca Şifreli</span>
              </div>
            </div>
          </template>
          
          <template v-else>
            <div style="display: flex; align-items: center; gap: 12px; width: 100%;">
              <button class="action-btn" title="İptal" @click="forwardSelectionMode = false; selectedMessagesToForward = []">
                <X :size="20" />
              </button>
              <span style="font-weight: 500; flex-grow: 1;">{{ selectedMessagesToForward.length }} mesaj seçildi</span>
              <button class="btn-primary" style="padding: 6px 16px;" @click="openForwardModalFromSelection" :disabled="selectedMessagesToForward.length === 0">
                <Send :size="16" style="margin-right: 8px;" /> İlet
              </button>
            </div>
          </template>
        </div>

        <!-- Messages Container -->
        <div class="chat-messages-container" ref="messagesContainer">
          <div class="e2ee-info-pill">
            <Shield :size="14" />
            <span>Mesajlar ve dosyalar uçtan uca şifrelenmiştir. Antigravity sunucuları dahil hiç kimse bunları okuyamaz.</span>
          </div>

          <div 
            v-for="(msg, idx) in decryptedMessages" 
            :key="msg.id"
            class="message-row"
            :class="msg.senderId === currentUser.id ? 'sender-row' : 'receiver-row'"
          >
            <div v-if="forwardSelectionMode && msg.senderId !== currentUser.id" class="message-selection-checkbox">
              <input type="checkbox" :value="msg.id" v-model="selectedMessagesToForward" />
            </div>

            <div
              class="message-wrapper"
              :class="msg.senderId === currentUser.id ? 'sender' : 'receiver'"
            >
              <!-- Show sender name in group chats if it's not us -->
              <span 
                v-if="activeChat.type === 'group' && msg.senderId !== currentUser.id && isGroupSenderNameNeeded(idx)" 
                class="message-sender-name"
              >
                {{ getSenderUsername(msg.senderId) }}
              </span>

            <div class="message-bubble" :class="{ 'single-emoji-bubble': msg.payload && !msg.payload.file && isSingleEmoji(msg.payload.text) }">
              <!-- Forward Indicator -->
              <div v-if="msg.payload && msg.payload.isForwarded" class="forward-indicator">
                <Send :size="12" style="margin-right: 4px;" />
                <span>İletildi: {{ msg.payload.originalSenderName }}</span>
              </div>

              <!-- Attached File Decrypted view -->
              <div v-if="msg.payload && msg.payload.file" class="message-file-attachment-wrapper">
                <!-- Image Attachment -->
                <div 
                  v-if="msg.payload.file.type.startsWith('image/')" 
                  class="message-image-attachment"
                  @click="openImage(msg)"
                >
                  <img 
                    v-if="decryptedFileUrls[msg.id]" 
                    :src="decryptedFileUrls[msg.id]" 
                    class="message-image" 
                    alt="Görsel"
                  />
                  <div v-else class="image-loading">
                    <span class="spinner"></span>
                    <span>Görsel indiriliyor...</span>
                  </div>
                </div>

                <!-- Generic File Attachment -->
                <div v-else class="message-file-attachment">
                  <div class="message-file-icon">
                    <FileText :size="24" />
                  </div>
                  <div class="message-file-details">
                    <span class="message-file-name" :title="msg.payload.file.name">{{ msg.payload.file.name }}</span>
                    <span class="message-file-size">{{ formatFileSize(msg.payload.file.size) }}</span>
                  </div>
                  <button 
                    class="message-file-download-btn" 
                    title="İndir" 
                    @click="downloadGenericFile(msg)"
                  >
                    <Download :size="18" />
                  </button>
                </div>
              </div>

              <!-- Message Text and Meta -->
              <div style="display: flex; flex-direction: column;">
                <div 
                  style="white-space: pre-wrap; word-break: break-word;"
                  :class="{ 'single-emoji-text': msg.payload && !msg.payload.file && isSingleEmoji(msg.payload.text) }"
                  :style="!(msg.payload && !msg.payload.file && isSingleEmoji(msg.payload.text)) ? 'padding-right: 24px;' : 'padding-right: 16px;'"
                >{{ msg.payload ? msg.payload.text : '[Şifreli Mesaj]' }}</div>
                
                <div class="message-meta" :class="{ 'single-emoji-meta': msg.payload && !msg.payload.file && isSingleEmoji(msg.payload.text) }" style="margin-top: -2px; align-self: flex-end; display: flex; align-items: center; gap: 2px;">
                  <span style="font-size: 10px;">{{ formatTime(msg.timestamp) }}</span>
                  <span v-if="msg.senderId === currentUser.id && activeChat?.type === 'direct'" style="display: flex; align-items: center;">
                    <CheckCheck v-if="msg.isRead" :size="14" style="color: #34b7f1;" />
                    <Check v-else :size="14" />
                  </span>
                </div>
              </div>

              <div class="message-actions-dropdown" style="position: absolute; top: 4px; right: 4px; margin: 0;">
                <button class="message-action-btn" @click.stop="toggleMessageDropdown(msg.id)" style="padding: 0;">
                  <ChevronDown :size="14" />
                </button>
                <div v-if="activeDropdownMsgId === msg.id" class="message-dropdown-menu">
                  <button @click="enterForwardSelectionMode(msg.id)">İlet</button>
                  <button @click="deleteMessage(msg.id, false)">Benden Sil</button>
                  <button v-if="msg.senderId === currentUser.id" @click="deleteMessage(msg.id, true)" style="color: #ef4444;">Herkesten Sil</button>
                </div>
              </div>
            </div>
            </div>

            <div v-if="forwardSelectionMode && msg.senderId === currentUser.id" class="message-selection-checkbox">
              <input type="checkbox" :value="msg.id" v-model="selectedMessagesToForward" />
            </div>
          </div>
        </div>

        <!-- Chat Footer -->
        <div class="chat-window-footer">
          <!-- File Preview Bar if a file is selected -->
          <div v-if="selectedFile" class="file-preview-bar">
            <div class="file-preview-info">
              <img 
                v-if="selectedFilePreviewUrl" 
                :src="selectedFilePreviewUrl" 
                class="file-preview-thumbnail" 
                alt="Önizleme"
              />
              <div v-else class="message-file-icon" style="padding: 6px; border-radius: 6px;">
                <FileText :size="20" />
              </div>
              <div class="file-preview-text">
                <span class="file-preview-name">{{ selectedFile.name }}</span>
                <span class="file-preview-size">{{ formatFileSize(selectedFile.size) }}</span>
              </div>
            </div>
            <button class="file-preview-remove" @click="removeSelectedFile">
              <X :size="16" />
            </button>
          </div>

          <div class="input-container">
            <div class="input-actions" style="position: relative;">
              <button class="action-btn" title="Emoji Ekle" @click="showEmojiPicker = !showEmojiPicker" :disabled="sending">
                <Smile :size="20" />
              </button>
              <div v-if="showEmojiPicker" style="position: absolute; bottom: 50px; left: 0; z-index: 100;">
                <EmojiPicker :native="true" @select="onSelectEmoji" :disable-skin-tones="true" :theme="theme" class="custom-emoji-picker" />
              </div>

              <button class="action-btn" title="Dosya Ekle" @click="triggerFileInput" :disabled="sending">
                <Paperclip :size="20" />
              </button>
              <input 
                type="file" 
                ref="fileInput" 
                style="display: none;" 
                @change="handleFileChange" 
              />
            </div>
            <input
              v-model="newMessageText"
              type="text"
              placeholder="Bir mesaj yazın..."
              class="chat-input-field"
              @keyup.enter="sendMessage"
              :disabled="sending"
            />
            <button class="send-btn" @click="sendMessage" :disabled="(!newMessageText.trim() && !selectedFile) || sending">
              <span v-if="sending" class="spinner"></span>
              <Send v-else :size="18" />
            </button>
          </div>
        </div>
      </div>
      <div v-else class="no-chat-selected">
        <div class="no-chat-icon">
          <Shield :size="48" style="color: var(--primary);" />
        </div>
        <h2 class="no-chat-title">WhatsApp Web E2EE</h2>
        <p class="no-chat-desc">
          Birebir veya grup oluşturarak uçtan uca şifreli olarak mesajlaşın. 
          Mesaj göndermek için bir sohbet seçin veya yeni bir sohbet başlatın.
        </p>
      </div>
    </div>

    <!-- Modals -->
    <!-- New Direct Chat Modal -->
    <div v-if="showNewChatModal" class="modal-overlay" @click.self="showNewChatModal = false">
      <div class="modal-content">
        <div class="modal-header">
          <h3 class="modal-title">Yeni Birebir Sohbet Başlat</h3>
          <button class="action-btn" @click="showNewChatModal = false"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <div class="search-input-wrapper" style="margin-bottom: 12px;">
            <Search class="search-icon" :size="18" />
            <input
              v-model="userSearchQuery"
              type="text"
              placeholder="Kullanıcı ara..."
              class="search-input"
            />
          </div>
          <div class="user-select-list">
            <div 
              v-for="user in filteredUsers" 
              :key="user.id" 
              class="user-select-item"
              @click="startDirectChat(user)"
            >
              <div class="user-info">
                <div class="avatar">
                  <img v-if="getUserAvatarUrl(user.id)" :src="getUserAvatarUrl(user.id)" class="avatar-img" />
                  <template v-else>{{ (user.fullName || user.username)[0].toUpperCase() }}</template>
                </div>
                <span>{{ user.fullName || user.username }}</span>
              </div>
            </div>
            <div v-if="filteredUsers.length === 0" class="text-center" style="color: var(--text-secondary); padding: 20px;">
              Kullanıcı bulunamadı.
            </div>
          </div>
        </div>
      </div>
    </div>

    <!-- Create Group Modal -->
    <div v-if="showCreateGroupModal" class="modal-overlay" @click.self="showCreateGroupModal = false">
      <div class="modal-content">
        <div class="modal-header">
          <h3 class="modal-title">Yeni Grup Oluştur</h3>
          <button class="action-btn" @click="showCreateGroupModal = false"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <div class="form-group">
            <label class="form-label">Grup Adı</label>
            <input
              v-model="groupName"
              type="text"
              placeholder="Grup ismi girin..."
              class="form-input"
              required
            />
          </div>
          <div class="form-group">
            <label class="form-label">Grup Açıklaması (İsteğe Bağlı)</label>
            <input
              v-model="groupDescription"
              type="text"
              placeholder="Açıklama yazın..."
              class="form-input"
            />
          </div>
          <div class="form-group">
            <label class="form-label">Grup Üyelerini Seçin</label>
            <div class="user-checklist">
              <div 
                v-for="user in allUsers" 
                :key="user.id" 
                class="user-checklist-item"
                :class="{ selected: selectedGroupMembers.includes(user.id) }"
                @click="toggleGroupMemberSelection(user.id)"
              >
                <div class="checkbox-custom">
                  <span v-if="selectedGroupMembers.includes(user.id)">✓</span>
                </div>
                <div class="user-info">
                  <div class="avatar" style="width: 28px; height: 28px; font-size: 12px;">
                    <img v-if="getUserAvatarUrl(user.id)" :src="getUserAvatarUrl(user.id)" class="avatar-img" />
                    <template v-else>{{ (user.fullName || user.username)[0].toUpperCase() }}</template>
                  </div>
                  <span>{{ user.fullName || user.username }}</span>
                </div>
              </div>
            </div>
          </div>
        </div>
        <div class="modal-footer">
          <button class="btn-secondary" @click="showCreateGroupModal = false">İptal</button>
          <button 
            class="btn-primary" 
            :disabled="!groupName.trim() || selectedGroupMembers.length === 0 || groupCreating"
            @click="handleCreateGroup"
          >
            <span v-if="groupCreating" class="spinner" style="margin-right: 8px;"></span>
            Oluştur
          </button>
        </div>
      </div>
    </div>

    <!-- Group Details Modal -->
    <div v-if="showGroupDetailsModal && activeChat && activeChat.type === 'group'" class="modal-overlay" @click.self="showGroupDetailsModal = false">
      <div class="modal-content">
        <div class="modal-header">
          <h3 class="modal-title">Grup Detayları: {{ activeChat.name }}</h3>
          <button class="action-btn" @click="showGroupDetailsModal = false"><X :size="20" /></button>
        </div>
        <div class="modal-body" style="display: flex; flex-direction: column; gap: 16px;">
          <div v-if="activeChat.description" style="background: rgba(0,0,0,0.1); padding: 12px; border-radius: 10px; font-size: 14px; color: var(--text-secondary);">
            <strong>Grup Açıklaması:</strong> {{ activeChat.description }}
          </div>
          
          <div>
            <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 8px;">
              <label class="form-label" style="margin-bottom: 0;">Grup Üyeleri ({{ activeGroupMembers.length }})</label>
              <button class="btn-primary" style="padding: 6px 12px; font-size: 12px; border-radius: 8px;" @click="openAddGroupMemberModal">
                Üye Ekle
              </button>
            </div>
            
            <div class="user-checklist" style="max-height: 200px;">
              <div 
                v-for="member in activeGroupMembers" 
                :key="member.userId" 
                class="user-checklist-item" 
                style="cursor: default; justify-content: space-between;"
              >
                <div style="display: flex; align-items: center; gap: 12px;">
                  <div class="avatar" style="width: 28px; height: 28px; font-size: 12px;">
                    <img v-if="getUserAvatarUrl(member.userId)" :src="getUserAvatarUrl(member.userId)" class="avatar-img" />
                    <template v-else>{{ (member.fullName || member.username)[0].toUpperCase() }}</template>
                  </div>
                  <span style="font-weight: 500;">
                    {{ member.fullName || member.username }}
                    <span v-if="member.userId === currentUser.id" style="color: var(--accent); font-size: 12px;"> (Siz)</span>
                    <span v-if="member.role === 'Admin'" style="color: var(--primary); font-size: 10px; font-weight: bold; border: 1px solid var(--primary); padding: 1px 4px; border-radius: 4px; margin-left: 6px;">Yönetici</span>
                  </span>
                </div>
                
                <button 
                  v-if="member.userId !== currentUser.id" 
                  class="action-btn text-danger" 
                  title="Gruptan Çıkar"
                  @click="removeGroupMember(member.userId)"
                >
                  <Trash2 :size="16" />
                </button>
              </div>
            </div>
          </div>
        </div>
        <div class="modal-footer">
          <button class="btn-secondary" style="background: rgba(239, 68, 68, 0.1); color: var(--danger); border-color: rgba(239, 68, 68, 0.2);" @click="leaveGroup">
            Gruptan Ayrıl
          </button>
          <button class="btn-secondary" @click="showGroupDetailsModal = false">Kapat</button>
        </div>
      </div>
    </div>

    <!-- Add Group Member Modal -->
    <div v-if="showAddGroupMemberModal" class="modal-overlay" @click.self="showAddGroupMemberModal = false">
      <div class="modal-content">
        <div class="modal-header">
          <h3 class="modal-title">Gruba Üye Ekle</h3>
          <button class="action-btn" @click="showAddGroupMemberModal = false"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <div class="user-checklist">
            <div 
              v-for="user in getUsersAvailableForGroup" 
              :key="user.id" 
              class="user-checklist-item"
              :class="{ selected: selectedNewMembers.includes(user.id) }"
              @click="toggleNewGroupMemberSelection(user.id)"
            >
              <div class="checkbox-custom">
                <span v-if="selectedNewMembers.includes(user.id)">✓</span>
              </div>
              <div class="user-info">
                  <div class="avatar" style="width: 28px; height: 28px; font-size: 12px;">
                    <img v-if="getUserAvatarUrl(user.id)" :src="getUserAvatarUrl(user.id)" class="avatar-img" />
                    <template v-else>{{ (user.fullName || user.username)[0].toUpperCase() }}</template>
                  </div>
                  <span>{{ user.fullName || user.username }}</span>
                </div>
            </div>
            <div v-if="getUsersAvailableForGroup.length === 0" class="text-center" style="color: var(--text-secondary); padding: 20px;">
              Eklenebilecek yeni kullanıcı yok.
            </div>
          </div>
        </div>
        <div class="modal-footer">
          <button class="btn-secondary" @click="showAddGroupMemberModal = false">İptal</button>
          <button 
            class="btn-primary" 
            :disabled="selectedNewMembers.length === 0 || groupMemberAdding"
            @click="handleAddGroupMembers"
          >
            <span v-if="groupMemberAdding" class="spinner" style="margin-right: 8px;"></span>
            Ekle
          </button>
        </div>
      </div>
    </div>

    <!-- Forward Message Modal -->
    <div v-if="showForwardModal" class="modal-overlay" @click.self="showForwardModal = false">
      <div class="modal-content" style="max-width: 440px; padding: 0;">
        <div class="modal-header" style="border-bottom: 1px solid var(--border-color); padding: 20px 24px;">
          <h3 style="font-size: 18px; font-weight: 600; margin: 0;">Kime İletilecek?</h3>
          <button class="action-btn" style="background: var(--bg-hover);" @click="showForwardModal = false"><X :size="20" /></button>
        </div>
        <div class="modal-body" style="padding: 16px 24px;">
          <div class="form-group" style="margin: 0;">
            <div class="user-checklist" style="max-height: 350px; overflow-y: auto; border: none; padding: 0; background: transparent;">
              <div 
                v-for="chat in chats" 
                :key="chat.id" 
                class="user-checklist-item forward-user-item" 
                style="padding: 12px; border-radius: 12px; transition: all 0.2s ease; cursor: pointer; border: 1px solid transparent; margin-bottom: 6px;"
                @click="forwardMessage(chat)"
              >
                <div class="user-info" style="display: flex; align-items: center; gap: 14px;">
                  <div class="avatar" style="width: 48px; height: 48px; font-size: 18px;" :style="chat.type === 'group' ? 'background: linear-gradient(135deg, #a78bfa, #8b5cf6);' : ''">
                    <img v-if="chat.type === 'direct' && getUserAvatarUrl(chat.id)" :src="getUserAvatarUrl(chat.id)" class="avatar-img" />
                    <template v-else>{{ chat.name[0] }}</template>
                  </div>
                  <div style="display: flex; flex-direction: column; justify-content: center;">
                    <span style="font-size: 15px; font-weight: 600; color: var(--text-primary); margin-bottom: 2px;">{{ chat.name }}</span>
                    <span style="font-size: 13px; color: var(--text-secondary);">
                      {{ chat.type === 'group' ? 'Grup Sohbeti' : 'Kişi' }}
                    </span>
                  </div>
                </div>
                <div class="forward-action-icon" style="width: 36px; height: 36px; border-radius: 50%; background: var(--primary); display: flex; align-items: center; justify-content: center; color: white; opacity: 0; transform: scale(0.8); transition: all 0.2s ease;">
                  <Send v-if="!forwarding" :size="16" />
                  <span v-else class="spinner" style="width: 16px; height: 16px; border-color: white; border-top-color: transparent;"></span>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>

    <!-- Image Preview Modal -->
    <div v-if="showImageModal && selectedImageUrl" class="image-modal-overlay" @click.self="showImageModal = false">
      <div class="image-modal-container">
        <button class="image-modal-close" @click="showImageModal = false">
          <X :size="24" />
        </button>
        <img :src="selectedImageUrl" class="image-modal-img" alt="Görsel Önizleme" />
        <div class="image-modal-footer">
          <span class="image-modal-name">{{ selectedImageName }}</span>
          <a :href="selectedImageUrl" :download="selectedImageName" class="btn-primary" style="text-decoration: none; display: inline-flex; align-items: center; gap: 8px; padding: 8px 16px;">
            <Download :size="16" /> İndir
          </a>
        </div>
      </div>
    </div>

    <!-- Settings & Profile Modal -->
    <div v-if="showSettingsModal" class="modal-overlay" @click.self="closeSettingsModal">
      <div class="modal-content" style="max-width: 500px; padding: 0;">
        <div class="modal-header" style="border-bottom: 1px solid var(--border-color); padding: 20px 24px;">
          <h3 style="font-size: 18px; font-weight: 600; margin: 0;">Profil Ayarları</h3>
          <button class="action-btn" style="background: var(--bg-hover);" @click="closeSettingsModal"><X :size="20" /></button>
        </div>
        
        <div class="modal-body" style="padding: 24px;">
          <div style="display: flex; gap: 32px;">
            <!-- Avatar Section -->
            <div style="display: flex; flex-direction: column; align-items: center; gap: 16px;">
              <div class="settings-avatar-wrapper" @click="$refs.newAvatarInput.click()" title="Avatarı Değiştir">
                <img v-if="getUserAvatarUrl(currentUser.id)" :src="getUserAvatarUrl(currentUser.id)" class="avatar-img" />
                <template v-else>{{ ((currentUser as any).fullName || currentUser.username)[0].toUpperCase() }}</template>
                <div class="settings-avatar-overlay">
                  <span style="font-size: 24px;">📷</span>
                </div>
              </div>
              <button class="btn-secondary" style="color: var(--error); border-color: var(--error); width: 120px;" @click="deleteAvatar">Avatarı Sil</button>
              <input type="file" ref="newAvatarInput" style="display: none;" accept="image/*" @change="onAvatarFileSelected" />
            </div>

            <!-- Form Section -->
            <div style="flex: 1; display: flex; flex-direction: column; gap: 16px;">
              <div class="form-group" style="margin: 0;">
                <label class="form-label">Ad Soyad</label>
                <input type="text" v-model="profileForm.fullName" class="form-input" placeholder="Adınız Soyadınız" />
              </div>
              <div class="form-group" style="margin: 0;">
                <label class="form-label">Kullanıcı Adı</label>
                <input type="text" v-model="profileForm.username" class="form-input" readonly disabled style="cursor: not-allowed; opacity: 0.7;" title="Kullanıcı adı değiştirilemez." />
              </div>
              <div class="form-group" style="margin: 0;">
                <label class="form-label">Yeni Şifre (Değiştirmek istemiyorsanız boş bırakın)</label>
                <input type="password" v-model="profileForm.password" class="form-input" placeholder="Yeni şifre" />
              </div>
            </div>
          </div>
        </div>

        <div class="modal-footer" style="padding: 16px 24px; border-top: 1px solid var(--border-color);">
          <button class="btn-secondary" @click="closeSettingsModal">İptal</button>
          <button class="btn-primary" :disabled="profileSaving" @click="saveProfile">
            <span v-if="profileSaving" class="spinner" style="margin-right: 8px;"></span>
            Kaydet
          </button>
        </div>
      </div>
    </div>

    <!-- Cropper Modal -->
    <div v-if="showCropperModal" class="modal-overlay" style="z-index: 1000;">
      <div class="modal-content" style="max-width: 400px; padding: 0;">
        <div class="modal-header" style="border-bottom: 1px solid var(--border-color); padding: 16px 24px;">
          <h3 style="font-size: 16px; font-weight: 600; margin: 0;">Resmi Kırp</h3>
          <button class="action-btn" @click="showCropperModal = false"><X :size="20" /></button>
        </div>
        <div class="modal-body" style="padding: 24px; display: flex; flex-direction: column; align-items: center; gap: 20px;">
          <div 
            class="cropper-container" 
            ref="cropperContainer"
            @mousedown="startPan" 
            @mousemove="onPan" 
            @mouseup="endPan" 
            @mouseleave="endPan"
            @touchstart="startPanTouch"
            @touchmove="onPanTouch"
            @touchend="endPan"
          >
            <img 
              ref="cropperImgRef"
              :src="cropperImageUrl" 
              class="cropper-image"
              :style="{ transform: `translate(calc(-50% + ${panX}px), calc(-50% + ${panY}px)) scale(${cropperZoom})` }"
              @load="onCropperImgLoad"
              draggable="false"
            />
          </div>
          <div style="width: 100%; display: flex; align-items: center; gap: 12px;">
            <span style="font-size: 12px; color: var(--text-secondary);">Yakınlaştır</span>
            <input type="range" v-model.number="cropperZoom" min="0.5" max="3" step="0.05" style="flex: 1; accent-color: var(--primary);" />
          </div>
        </div>
        <div class="modal-footer" style="padding: 16px 24px; border-top: 1px solid var(--border-color);">
          <button class="btn-secondary" @click="showCropperModal = false">İptal</button>
          <button class="btn-primary" @click="saveAvatarCropped" :disabled="avatarUploading">
            <span v-if="avatarUploading" class="spinner" style="margin-right: 8px;"></span>
            Uygula
          </button>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, onBeforeUnmount, nextTick } from 'vue';
import { HubConnectionBuilder, HubConnection } from '@microsoft/signalr';
import { 
  UserPlus, Users, LogOut, Shield, FileText, Download, Send, Paperclip, X, Search,
  Sun, Moon, Info, Trash2, ChevronDown, Check, CheckCheck, Smile
} from '@lucide/vue';
import EmojiPicker from 'vue3-emoji-picker';
import 'vue3-emoji-picker/css';
import { 
  retrievePrivateKey, 
  storePrivateKey,
  importPublicKey, 
  encryptAesKey, 
  decryptAesKey,
  generateAesKey, 
  encryptContent, 
  decryptContent,
  encryptFile,
  decryptFile
} from '../utils/crypto';

const API_BASE = 'http://localhost:5034';

const props = defineProps<{
  token: string;
  currentUser: { id: string; username: string; publicKey: string };
}>();

const emit = defineEmits<{
  (e: 'logout'): void;
}>();

// State
const connecting = ref(true);
const chats = ref<any[]>([]); // Contains direct users and groups combined
const activeChat = ref<any | null>(null);
const messages = ref<any[]>([]);
const decryptedMessages = ref<any[]>([]);
const allUsers = ref<any[]>([]); // Cache for username lookups and start new chats

const activeDropdownMsgId = ref<string | null>(null);

const toggleMessageDropdown = (msgId: string) => {
  if (activeDropdownMsgId.value === msgId) {
    activeDropdownMsgId.value = null;
  } else {
    activeDropdownMsgId.value = msgId;
  }
};

const isUserOnline = (userId: string) => {
  const user = allUsers.value.find(u => u.id === userId);
  return user ? user.isOnline : false;
};

const getUserAvatarUrl = (userId: string) => {
  if (userId === props.currentUser.id) return (props.currentUser as any).avatarUrl ? `${API_BASE}${(props.currentUser as any).avatarUrl}` : null;
  const user = allUsers.value.find(u => u.id === userId);
  return user && user.avatarUrl ? `${API_BASE}${user.avatarUrl}` : null;
};
const decryptedFileUrls = ref<Record<string, string>>({}); // Maps messageId -> ObjectUrl

// Modals state
const showNewChatModal = ref(false);
const showNewGroupModal = ref(false);
const showCreateGroupModal = ref(false);
const showGroupDetailsModal = ref(false);
const showImageModal = ref(false);
const showForwardModal = ref(false);
const forwarding = ref(false);

const forwardSelectionMode = ref(false);
const selectedMessagesToForward = ref<string[]>([]);

const selectedImageUrl = ref<string | null>(null);
const selectedImageName = ref<string | null>(null);
const searchQuery = ref('');
const userSearchQuery = ref('');

// Theme & Group Management State
const theme = ref(localStorage.getItem('chat_theme') || 'dark');
const activeGroupMembers = ref<any[]>([]);
const showAddGroupMemberModal = ref(false);
const selectedNewMembers = ref<string[]>([]);
const groupMemberAdding = ref(false);

const getUsersAvailableForGroup = computed(() => {
  const currentMemberIds = activeGroupMembers.value.map(m => m.userId);
  return allUsers.value.filter(u => u.id !== props.currentUser.id && !currentMemberIds.includes(u.id));
});

// Group Creation Form State
const groupName = ref('');
const groupDescription = ref('');
const selectedGroupMembers = ref<string[]>([]); // User IDs
const groupCreating = ref(false);

// New Message Form State
const newMessageText = ref('');
const showEmojiPicker = ref(false);
const onSelectEmoji = (emoji: any) => {
  newMessageText.value += emoji.i;
};
const selectedFile = ref<File | null>(null);
const selectedFilePreviewUrl = ref<string | null>(null);
const fileInput = ref<HTMLInputElement | null>(null);
const sending = ref(false);

const messagesContainer = ref<HTMLDivElement | null>(null);

// SignalR connection
let hubConnection: HubConnection | null = null;
// Keep private key in memory (decrypted once from IDB on load)
let myRsaPrivateKey: CryptoKey | null = null;
// Cache for decrypted group keys (GroupId -> CryptoKey)
const decryptedGroupKeys: Record<string, CryptoKey> = {};

// Helper: Format Dates
const formatTime = (timestampStr: string) => {
  const date = new Date(timestampStr);
  return date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
};

const isSingleEmoji = (text: string | undefined) => {
  if (!text) return false;
  const t = text.trim();
  if (!t) return false;
  try {
    const segmenter = new Intl.Segmenter('en', { granularity: 'grapheme' });
    const segments = Array.from(segmenter.segment(t));
    if (segments.length !== 1) return false;
    return /\p{Extended_Pictographic}/u.test(t);
  } catch(e) {
    // Fallback if Segmenter is not available
    const regex = /^[\p{Extended_Pictographic}\uFE0F\u200D]+$/u;
    return regex.test(t);
  }
};

const formatFileSize = (bytes: number) => {
  if (bytes === 0) return '0 Bytes';
  const k = 1024;
  const sizes = ['Bytes', 'KB', 'MB', 'GB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
};

// Filtered chat list
const filteredChats = computed(() => {
  if (!searchQuery.value.trim()) return chats.value;
  return chats.value.filter(c => c.name.toLowerCase().includes(searchQuery.value.toLowerCase()));
});

// Filtered users for new direct chat modal
const filteredUsers = computed(() => {
  const query = userSearchQuery.value.toLowerCase().trim();
  const existingChatIds = chats.value.filter(c => c.type === 'direct').map(c => c.id);
  
  return allUsers.value.filter(u => 
    u.id !== props.currentUser.id && 
    !existingChatIds.includes(u.id) &&
    u.username.toLowerCase().includes(query)
  );
});

// Group sender helper
const getSenderUsername = (senderId: string) => {
  if (senderId === props.currentUser.id) return 'Siz';
  const user = allUsers.value.find(u => u.id === senderId);
  return user ? (user.fullName || user.username) : 'Bilinmeyen Kullanıcı';
};

const isGroupSenderNameNeeded = (idx: number) => {
  if (idx === 0) return true;
  return decryptedMessages.value[idx].senderId !== decryptedMessages.value[idx - 1].senderId;
};

// Scroll to bottom of chat
const scrollToBottom = () => {
  nextTick(() => {
    if (messagesContainer.value) {
      messagesContainer.value.scrollTop = messagesContainer.value.scrollHeight;
    }
  });
};

const deleteMessage = async (msgId: string, forEveryone: boolean) => {
  activeDropdownMsgId.value = null; // Close dropdown
  try {
    const response = await fetch(`${API_BASE}/api/messages/${msgId}?forEveryone=${forEveryone}`, {
      method: 'DELETE',
      headers: { 'Authorization': `Bearer ${props.token}` }
    });

    if (!response.ok) {
      alert('Mesaj silinemedi.');
      return;
    }

    if (!forEveryone) {
      messages.value = messages.value.filter(m => m.id !== msgId);
      decryptedMessages.value = decryptedMessages.value.filter(m => m.id !== msgId);
      
      // Update last message in chat preview if needed
      if (activeChat.value) {
        if (activeChat.value.lastMessage && activeChat.value.lastMessage.id === msgId) {
          activeChat.value.lastMessagePreview = 'Mesaj silindi';
        }
      }
    }
  } catch (err) {
    console.error('Mesaj silme hatası:', err);
  }
};

// Toggle group creation members list
const toggleGroupMemberSelection = (userId: string) => {
  const index = selectedGroupMembers.value.indexOf(userId);
  if (index > -1) {
    selectedGroupMembers.value.splice(index, 1);
  } else {
    selectedGroupMembers.value.push(userId);
  }
};

const openCreateGroupModal = () => {
  groupName.value = '';
  groupDescription.value = '';
  selectedGroupMembers.value = [];
  showCreateGroupModal.value = true;
};

// Trigger input
const triggerFileInput = () => {
  fileInput.value?.click();
};

// Handle file selection
const handleFileChange = (event: Event) => {
  const target = event.target as HTMLInputElement;
  if (target.files && target.files.length > 0) {
    const file = target.files[0];
    selectedFile.value = file;
    
    if (file.type.startsWith('image/')) {
      selectedFilePreviewUrl.value = URL.createObjectURL(file);
    } else {
      selectedFilePreviewUrl.value = null;
    }
  }
};

// Remove file selection
const removeSelectedFile = () => {
  selectedFile.value = null;
  if (selectedFilePreviewUrl.value) {
    URL.revokeObjectURL(selectedFilePreviewUrl.value);
    selectedFilePreviewUrl.value = null;
  }
  if (fileInput.value) fileInput.value.value = '';
};

// Decrypt message payload
const decryptMessagePayload = async (msg: any): Promise<any | null> => {
  try {
    if (!myRsaPrivateKey) return null;

    let aesKey: CryptoKey;

    if (msg.groupId) {
      // Group message
      // Look up group key
      let cachedKey = decryptedGroupKeys[msg.groupId];
      if (!cachedKey) {
        // If not loaded, check if we have the group's encrypted key in the chats list
        const groupChat = chats.value.find(c => c.id === msg.groupId);
        if (groupChat && groupChat.encryptedGroupKey) {
          cachedKey = await decryptAesKey(groupChat.encryptedGroupKey, myRsaPrivateKey);
          decryptedGroupKeys[msg.groupId] = cachedKey;
        } else {
          return null; // Can't decrypt, missing group key
        }
      }
      aesKey = cachedKey;
    } else {
      // Direct message
      const isSender = msg.senderId === props.currentUser.id;
      const encryptedKeyStr = isSender ? msg.encryptedKeyForSender : msg.encryptedKeyForReceiver;
      if (!encryptedKeyStr) return null;
      
      aesKey = await decryptAesKey(encryptedKeyStr, myRsaPrivateKey);
    }

    // EncryptedContent is JSON string containing { ciphertext, iv }
    const cryptoData = JSON.parse(msg.encryptedContent);
    const decryptedPayloadStr = await decryptContent(cryptoData.ciphertext, cryptoData.iv, aesKey);
    return JSON.parse(decryptedPayloadStr);
  } catch (err) {
    console.error('Mesaj şifresi çözülemedi:', err);
    return { text: '[Şifresi Çözülemedi - Anahtar Hatası]' };
  }
};

// Process file messages (fetch and decrypt files asynchronously)
const processFileMessages = async () => {
  for (const msg of decryptedMessages.value) {
    if (msg.payload && msg.payload.file && !decryptedFileUrls.value[msg.id]) {
      const fileMeta = msg.payload.file;
      
      // Auto-decrypt images
      if (fileMeta.type.startsWith('image/')) {
        // Fetch encrypted blob from static URL in background
        fetch(`${API_BASE}${fileMeta.url}`)
          .then(res => res.arrayBuffer())
          .then(async buffer => {
            const decryptedBlob = await decryptFile(buffer, fileMeta.key, fileMeta.iv, fileMeta.type);
            decryptedFileUrls.value[msg.id] = URL.createObjectURL(decryptedBlob);
          })
          .catch(err => {
            console.error('Resim dosyası indirilemedi/şifresi çözülemedi:', err);
          });
      }
    }
  }
};

// Fetch decrypted file for download
const downloadGenericFile = async (msg: any) => {
  if (!msg.payload || !msg.payload.file) return;
  const fileMeta = msg.payload.file;

  try {
    const response = await fetch(`${API_BASE}${fileMeta.url}`);
    const buffer = await response.arrayBuffer();
    const decryptedBlob = await decryptFile(buffer, fileMeta.key, fileMeta.iv, fileMeta.type);
    
    // Trigger download
    const link = document.createElement('a');
    link.href = URL.createObjectURL(decryptedBlob);
    link.download = fileMeta.name;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  } catch (err) {
    console.error('Dosya indirilemedi:', err);
    alert('Dosya indirilirken veya şifresi çözülürken hata oluştu.');
  }
};

// Large Image Viewer click handler
const openImage = (msg: any) => {
  const url = decryptedFileUrls.value[msg.id];
  if (url) {
    selectedImageUrl.value = url;
    selectedImageName.value = msg.payload.file.name;
    showImageModal.value = true;
  }
};

// Handle selecting a chat
const selectChat = async (chat: any) => {
  activeChat.value = chat;
  chat.unreadCount = 0;
  messages.value = [];
  decryptedMessages.value = [];

  try {
    let url = `${API_BASE}/api/messages/`;
    if (chat.type === 'direct') {
      url += `direct/${chat.id}`;
    } else {
      url += `group/${chat.id}`;
    }

    const response = await fetch(url, {
      headers: { 'Authorization': `Bearer ${props.token}` }
    });

    if (response.ok) {
      messages.value = await response.json();
      
      // Decrypt all messages
      const decMsgs = [];
      for (const msg of messages.value) {
        const payload = await decryptMessagePayload(msg);
        decMsgs.push({
          ...msg,
          payload
        });
      }
      decryptedMessages.value = decMsgs;
      
      // Mark as read
      if (chat.type === 'direct') {
        fetch(`${API_BASE}/api/messages/read/${chat.id}`, {
          method: 'POST',
          headers: { 'Authorization': `Bearer ${props.token}` }
        }).catch(err => console.error('Okundu işaretlenemedi:', err));
      }
      
      // Trigger background decryption of image attachments
      processFileMessages();
      scrollToBottom();
    }
  } catch (err) {
    console.error('Sohbet geçmişi yüklenemedi:', err);
  }
};

// Start a direct chat from modal
const startDirectChat = (user: any) => {
  const newChat = {
    id: user.id,
    name: user.fullName || user.username,
    type: 'direct',
    publicKey: user.publicKey,
    unreadCount: 0,
    lastMessagePreview: ''
  };

  // Add to chats list if not exists
  if (!chats.value.some(c => c.id === user.id)) {
    chats.value.unshift(newChat);
  }

  showNewChatModal.value = false;
  selectChat(newChat);
};

// Create a group
const handleCreateGroup = async () => {
  if (!groupName.value.trim() || selectedGroupMembers.value.length === 0) return;
  
  groupCreating.value = true;
  try {
    // 1. Generate Group Symmetric AES key
    const groupAesKey = await generateAesKey();
    
    // Store group key in cache
    decryptedGroupKeys[groupName.value] = groupAesKey; // Temp map by name until we get Id

    // 2. Encrypt this group key with each member's RSA public key
    const memberKeyPayloads = [];

    // Don't forget to include ourselves!
    const allMemberIds = [...selectedGroupMembers.value, props.currentUser.id];

    for (const memberId of allMemberIds) {
      // Find public key of member
      let pubKeyStr = '';
      if (memberId === props.currentUser.id) {
        pubKeyStr = props.currentUser.publicKey;
      } else {
        const user = allUsers.value.find(u => u.id === memberId);
        pubKeyStr = user?.publicKey || '';
      }

      if (pubKeyStr) {
        const rsaPubKey = await importPublicKey(pubKeyStr);
        const encryptedKey = await encryptAesKey(groupAesKey, rsaPubKey);
        memberKeyPayloads.push({
          userId: memberId,
          encryptedGroupKey: encryptedKey
        });
      }
    }

    // 3. Post to backend
    const response = await fetch(`${API_BASE}/api/groups`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'Authorization': `Bearer ${props.token}`
      },
      body: JSON.stringify({
        name: groupName.value,
        description: groupDescription.value,
        members: memberKeyPayloads
      })
    });

    if (!response.ok) {
      throw new Error('Grup oluşturulamadı.');
    }

    const createdGroup = await response.json();
    
    // Map decrypted key to correct Group ID
    decryptedGroupKeys[createdGroup.id] = groupAesKey;

    const newGroupChat = {
      id: createdGroup.id,
      name: createdGroup.name,
      type: 'group',
      encryptedGroupKey: memberKeyPayloads.find(m => m.userId === props.currentUser.id)?.encryptedGroupKey,
      unreadCount: 0,
      lastMessagePreview: 'Grup oluşturuldu'
    };

    chats.value.unshift(newGroupChat);
    showCreateGroupModal.value = false;
    selectChat(newGroupChat);

  } catch (err) {
    console.error(err);
    alert('Grup oluşturulurken hata oluştu.');
  } finally {
    groupCreating.value = false;
  }
};

// Forward Message
const enterForwardSelectionMode = (msgId: string) => {
  activeDropdownMsgId.value = null;
  forwardSelectionMode.value = true;
  selectedMessagesToForward.value = [msgId];
};

const openForwardModalFromSelection = () => {
  if (selectedMessagesToForward.value.length === 0) return;
  showForwardModal.value = true;
};

const forwardMessage = async (recipientChat: any) => {
  if (selectedMessagesToForward.value.length === 0 || forwarding.value) return;
  
  forwarding.value = true;
  try {
    for (const msgId of selectedMessagesToForward.value) {
      const msgToForward = decryptedMessages.value.find(m => m.id === msgId);
      if (!msgToForward || !msgToForward.payload) continue;

      const originalSenderName = msgToForward.payload.isForwarded 
        ? msgToForward.payload.originalSenderName 
        : getSenderUsername(msgToForward.senderId);

      const rawPayload = {
        ...msgToForward.payload,
        isForwarded: true,
        originalSenderName: originalSenderName
      };
      const payloadStr = JSON.stringify(rawPayload);

      let encryptedContent = '';
      let encKeyForSender = null;
      let encKeyForReceiver = null;

      if (recipientChat.type === 'direct') {
        const aesKey = await generateAesKey();
        const encryptedData = await encryptContent(payloadStr, aesKey);
        encryptedContent = JSON.stringify(encryptedData);

        const senderPubKey = await importPublicKey(props.currentUser.publicKey);
        encKeyForSender = await encryptAesKey(aesKey, senderPubKey);

        const user = allUsers.value.find(u => u.id === recipientChat.id);
        if (user && user.publicKey) {
          const receiverPubKey = await importPublicKey(user.publicKey);
          encKeyForReceiver = await encryptAesKey(aesKey, receiverPubKey);
        }
      } else {
        // Group message
        if (!recipientChat.encryptedGroupKey) {
          throw new Error("Grup anahtarı bulunamadı.");
        }
        const groupKey = await decryptAesKey(recipientChat.encryptedGroupKey, await retrievePrivateKey(props.currentUser.id));
        const encryptedData = await encryptContent(payloadStr, groupKey);
        encryptedContent = JSON.stringify(encryptedData);
      }

      const payloadObj = {
        receiverId: recipientChat.type === 'direct' ? recipientChat.id : null,
        groupId: recipientChat.type === 'group' ? recipientChat.id : null,
        encryptedContent,
        encryptedKeyForSender: encKeyForSender,
        encryptedKeyForReceiver: encKeyForReceiver
      };

      await fetch(`${API_BASE}/api/messages`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'Authorization': `Bearer ${props.token}`
        },
        body: JSON.stringify(payloadObj)
      });
    }

    showForwardModal.value = false;
    forwardSelectionMode.value = false;
    selectedMessagesToForward.value = [];
    selectChat(recipientChat);
  } catch (err) {
    console.error(err);
    alert('Mesajlar iletilirken hata oluştu.');
  } finally {
    forwarding.value = false;
  }
};

// Profile Settings & Cropper Logic
const showSettingsModal = ref(false);
const profileForm = ref({ username: props.currentUser.username, password: '', fullName: (props.currentUser as any).fullName || '' });
const profileSaving = ref(false);

const openSettingsModal = () => {
  profileForm.value.username = props.currentUser.username;
  profileForm.value.password = '';
  profileForm.value.fullName = (props.currentUser as any).fullName || '';
  showSettingsModal.value = true;
};
const closeSettingsModal = () => {
  showSettingsModal.value = false;
};

const deleteAvatar = async () => {
  if (!confirm('Avatarınızı silmek istediğinize emin misiniz?')) return;
  try {
    const response = await fetch(`${API_BASE}/api/users/avatar`, {
      method: 'DELETE',
      headers: { 'Authorization': `Bearer ${props.token}` }
    });
    if (response.ok) {
      (props.currentUser as any).avatarUrl = null;
      const savedUser = JSON.parse(localStorage.getItem('chat_user') || '{}');
      savedUser.avatarUrl = null;
      localStorage.setItem('chat_user', JSON.stringify(savedUser));
    }
  } catch (err) {
    console.error(err);
  }
};

const saveProfile = async () => {
  profileSaving.value = true;
  try {
    const response = await fetch(`${API_BASE}/api/users/profile`, {
      method: 'PUT',
      headers: { 
        'Authorization': `Bearer ${props.token}`,
        'Content-Type': 'application/json'
      },
      body: JSON.stringify({
        password: profileForm.value.password,
        fullName: profileForm.value.fullName
      })
    });

    if (!response.ok) {
      const errorText = await response.text();
      alert(`Profil güncellenemedi: ${errorText}`);
      return;
    }

    const data = await response.json();
    
    // Update local user data
    (props.currentUser as any).fullName = data.fullName;
    
    const savedUser = JSON.parse(localStorage.getItem('chat_user') || '{}');
    savedUser.fullName = data.fullName;
    
    localStorage.setItem('chat_user', JSON.stringify(savedUser));
    alert('Profiliniz başarıyla güncellendi.');
    
  } catch (err) {
    console.error('Profile update error:', err);
    alert('Profil güncellenirken hata oluştu.');
  } finally {
    profileSaving.value = false;
  }
};

const showCropperModal = ref(false);
const cropperImageUrl = ref<string>('');
const cropperZoom = ref(1);
const cropperContainer = ref<HTMLElement | null>(null);
const cropperImgRef = ref<HTMLImageElement | null>(null);
const avatarUploading = ref(false);

const panX = ref(0);
const panY = ref(0);
let isPanning = false;
let startMouseX = 0;
let startMouseY = 0;
let initialPanX = 0;
let initialPanY = 0;

const onAvatarFileSelected = (event: any) => {
  const file = event.target.files[0];
  if (!file) return;
  const url = URL.createObjectURL(file);
  cropperImageUrl.value = url;
  cropperZoom.value = 1;
  panX.value = 0;
  panY.value = 0;
  showCropperModal.value = true;
};

const onCropperImgLoad = (e: any) => {
  const img = e.target;
  const containerSize = 250;
  const aspect = img.naturalWidth / img.naturalHeight;
  if (aspect > 1) {
    img.style.height = `${containerSize}px`;
    img.style.width = `${containerSize * aspect}px`;
  } else {
    img.style.width = `${containerSize}px`;
    img.style.height = `${containerSize / aspect}px`;
  }
};

const startPan = (e: MouseEvent) => {
  isPanning = true;
  startMouseX = e.clientX;
  startMouseY = e.clientY;
  initialPanX = panX.value;
  initialPanY = panY.value;
};
const onPan = (e: MouseEvent) => {
  if (!isPanning) return;
  panX.value = initialPanX + (e.clientX - startMouseX);
  panY.value = initialPanY + (e.clientY - startMouseY);
};
const startPanTouch = (e: TouchEvent) => {
  isPanning = true;
  startMouseX = e.touches[0].clientX;
  startMouseY = e.touches[0].clientY;
  initialPanX = panX.value;
  initialPanY = panY.value;
};
const onPanTouch = (e: TouchEvent) => {
  if (!isPanning) return;
  e.preventDefault();
  panX.value = initialPanX + (e.touches[0].clientX - startMouseX);
  panY.value = initialPanY + (e.touches[0].clientY - startMouseY);
};
const endPan = () => {
  isPanning = false;
};

const saveAvatarCropped = async () => {
  if (!cropperImgRef.value) return;
  avatarUploading.value = true;
  
  const canvas = document.createElement('canvas');
  canvas.width = 400;
  canvas.height = 400;
  const ctx = canvas.getContext('2d')!;
  
  ctx.fillStyle = '#000';
  ctx.fillRect(0, 0, 400, 400);

  const containerSize = 250;
  const ratio = 400 / containerSize;
  
  const imgWidth = cropperImgRef.value.clientWidth;
  const imgHeight = cropperImgRef.value.clientHeight;
  
  ctx.translate(200, 200);
  ctx.scale(cropperZoom.value * ratio, cropperZoom.value * ratio);
  ctx.translate(panX.value, panY.value);
  ctx.drawImage(cropperImgRef.value, -imgWidth / 2, -imgHeight / 2, imgWidth, imgHeight);
  
  canvas.toBlob(async (blob) => {
    if (!blob) {
      avatarUploading.value = false;
      return;
    }
    
    const formData = new FormData();
    formData.append('file', blob, 'avatar.jpg');

    try {
      const response = await fetch(`${API_BASE}/api/users/avatar`, {
        method: 'POST',
        headers: { 'Authorization': `Bearer ${props.token}` },
        body: formData
      });

      if (response.ok) {
        const data = await response.json();
        (props.currentUser as any).avatarUrl = data.avatarUrl;
        
        const savedUser = JSON.parse(localStorage.getItem('chat_user') || '{}');
        savedUser.avatarUrl = data.avatarUrl;
        localStorage.setItem('chat_user', JSON.stringify(savedUser));
        
        showCropperModal.value = false;
      }
    } catch (err) {
      console.error('Avatar upload error:', err);
    } finally {
      avatarUploading.value = false;
    }
  }, 'image/jpeg', 0.9);
};

const sendMessage = async () => {
  if (!activeChat.value) return;
  if ((!newMessageText.value.trim() && !selectedFile.value) || sending.value) return;

  showEmojiPicker.value = false;
  sending.value = true;
  try {
    let payloadFile = null;

    // 1. If a file is selected, encrypt and upload it first
    if (selectedFile.value) {
      const file = selectedFile.value;
      
      // Encrypt file bytes
      const { encryptedBlob, keyBase64, ivBase64 } = await encryptFile(file);

      // Upload encrypted payload to backend
      const formData = new FormData();
      formData.append('file', encryptedBlob, file.name);

      const uploadResponse = await fetch(`${API_BASE}/api/messages/upload`, {
        method: 'POST',
        headers: { 'Authorization': `Bearer ${props.token}` },
        body: formData
      });

      if (!uploadResponse.ok) {
        throw new Error('Dosya yükleme hatası.');
      }

      const uploadData = await uploadResponse.json();

      // Embed file metadata + decryption key in message payload
      payloadFile = {
        url: uploadData.fileUrl,
        name: file.name,
        type: file.type,
        size: file.size,
        key: keyBase64,
        iv: ivBase64
      };
    }

    // 2. Build complete message payload (unencrypted JSON)
    const rawPayload = {
      text: newMessageText.value,
      file: payloadFile
    };
    const payloadStr = JSON.stringify(rawPayload);

    let encryptedContent = '';
    let encKeyForSender = null;
    let encKeyForReceiver = null;

    if (activeChat.value.type === 'direct') {
      // Birebir E2EE message encryption
      const chatAesKey = await generateAesKey();
      
      // Encrypt text payload with AES
      const encryptedData = await encryptContent(payloadStr, chatAesKey);
      encryptedContent = JSON.stringify(encryptedData);

      // Encrypt AES key for Sender (us)
      const myRsaPubKey = await importPublicKey(props.currentUser.publicKey);
      encKeyForSender = await encryptAesKey(chatAesKey, myRsaPubKey);

      // Encrypt AES key for Receiver (other user)
      const receiverRsaPubKey = await importPublicKey(activeChat.value.publicKey);
      encKeyForReceiver = await encryptAesKey(chatAesKey, receiverRsaPubKey);
    } else {
      // Group E2EE message encryption
      let groupAesKey = decryptedGroupKeys[activeChat.value.id];
      if (!groupAesKey) {
        groupAesKey = await decryptAesKey(activeChat.value.encryptedGroupKey, myRsaPrivateKey!);
        decryptedGroupKeys[activeChat.value.id] = groupAesKey;
      }

      const encryptedData = await encryptContent(payloadStr, groupAesKey);
      encryptedContent = JSON.stringify(encryptedData);
    }

    // 3. Post E2EE message details to backend
    const response = await fetch(`${API_BASE}/api/messages`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'Authorization': `Bearer ${props.token}`
      },
      body: JSON.stringify({
        receiverId: activeChat.value.type === 'direct' ? activeChat.value.id : null,
        groupId: activeChat.value.type === 'group' ? activeChat.value.id : null,
        encryptedContent: encryptedContent,
        encryptedKeyForSender: encKeyForSender,
        encryptedKeyForReceiver: encKeyForReceiver
      })
    });

    if (response.ok) {
      newMessageText.value = '';
      removeSelectedFile();
      scrollToBottom();
    } else {
      throw new Error('Mesaj gönderilemedi.');
    }

  } catch (err) {
    console.error(err);
    alert('Mesaj gönderilemedi.');
  } finally {
    sending.value = false;
  }
};

// Initial data load
const loadInitialData = async () => {
  try {
    // 1. Get E2EE Private key from local DB
    myRsaPrivateKey = await retrievePrivateKey(props.currentUser.username.toLowerCase());
    if (!myRsaPrivateKey) {
      console.error('Kritik Hata: Yerel E2EE özel anahtarı bulunamadı.');
      alert('Güvenlik Hatası: Yerel cihaz şifreleme anahtarınız bulunamadı. Lütfen tekrar oturum açın.');
      handleLogout();
      return;
    }

    // 2. Get Users
    const usersResponse = await fetch(`${API_BASE}/api/users`, {
      headers: { 'Authorization': `Bearer ${props.token}` }
    });
    if (usersResponse.ok) {
      allUsers.value = await usersResponse.json();
    }

    // 3. Get My Groups
    const groupsResponse = await fetch(`${API_BASE}/api/groups/my-groups`, {
      headers: { 'Authorization': `Bearer ${props.token}` }
    });
    const loadedGroups = groupsResponse.ok ? await groupsResponse.json() : [];

    // Pre-decrypt group keys so we can quickly decrypt group messages
    for (const group of loadedGroups) {
      try {
        const decryptedKey = await decryptAesKey(group.encryptedGroupKey, myRsaPrivateKey);
        decryptedGroupKeys[group.id] = decryptedKey;
      } catch (err) {
        console.error(`Grup ${group.name} anahtarı çözülemedi:`, err);
      }
    }

    // 4. Load Direct Chat Lists (Combine users who have conversations + groups)
    // First retrieve conversations to construct chat list
    // To make it easy, we will treat any user as a potential chat. 
    // We can pull all users we already have messages with.
    // Let's populate the initial chats with the list of groups, and users who already have messages.
    const directChats = allUsers.value.map(u => ({
      id: u.id,
      name: u.fullName || u.username,
      type: 'direct',
      publicKey: u.publicKey,
      unreadCount: 0,
      lastMessagePreview: ''
    }));

    const groupChats = loadedGroups.map((g: any) => ({
      id: g.id,
      name: g.name,
      type: 'group',
      encryptedGroupKey: g.encryptedGroupKey,
      unreadCount: 0,
      lastMessagePreview: ''
    }));

    // Combine them
    chats.value = [...groupChats, ...directChats];

    // For each chat, fetch last message to show preview
    // We can do this in the background
    for (const chat of chats.value) {
      let url = `${API_BASE}/api/messages/`;
      if (chat.type === 'direct') {
        url += `direct/${chat.id}`;
      } else {
        url += `group/${chat.id}`;
      }

      fetch(url, { headers: { 'Authorization': `Bearer ${props.token}` } })
        .then(res => res.json())
        .then(async msgs => {
          if (msgs.length > 0) {
            const lastMsg = msgs[msgs.length - 1];
            // Temporarily decrypt payload for preview
            const decryptedPayload = await decryptMessagePayload(lastMsg);
            chat.lastMessage = lastMsg;
            if (decryptedPayload) {
              if (decryptedPayload.file) {
                chat.lastMessagePreview = decryptedPayload.file.type.startsWith('image/') ? '📷 Fotoğraf' : '📁 Dosya';
              } else {
                chat.lastMessagePreview = decryptedPayload.text;
              }
            } else {
              chat.lastMessagePreview = '[Şifreli Mesaj]';
            }
            if (chat.type === 'group') {
              chat.lastMessageSenderName = getSenderUsername(lastMsg.senderId);
            }
          }
        })
        .catch(err => console.error(err));
    }

  } catch (err) {
    console.error('Veri yükleme hatası:', err);
  }
};

// SignalR Events setup
const setupSignalR = () => {
  hubConnection = new HubConnectionBuilder()
    .withUrl(`${API_BASE}/chathub`, {
      accessTokenFactory: () => props.token
    })
    .withAutomaticReconnect()
    .build();

  hubConnection.on('ReceiveMessage', async (msg: any) => {
    // Only add if it's not a duplicate
    if (!messages.value.find(m => m.id === msg.id)) {
      // Check if this message belongs to active chat
      const isActiveDirect = activeChat.value && activeChat.value.type === 'direct' && 
                             ((msg.senderId === props.currentUser.id && msg.receiverId === activeChat.value.id) ||
                              (msg.senderId === activeChat.value.id && msg.receiverId === props.currentUser.id));
      
      const isActiveGroup = activeChat.value && activeChat.value.type === 'group' && msg.groupId === activeChat.value.id;

      const payload = await decryptMessagePayload(msg);
      const decryptedMsg = { ...msg, payload };
      
      if (isActiveDirect || isActiveGroup) {
        messages.value.push(msg);
        decryptedMessages.value.push(decryptedMsg);
        
        if (isActiveDirect && msg.senderId !== props.currentUser.id) {
          fetch(`${API_BASE}/api/messages/read/${msg.senderId}`, {
            method: 'POST',
            headers: { 'Authorization': `Bearer ${props.token}` }
          }).catch(err => console.error('Okundu işaretlenemedi:', err));
        }

        processFileMessages();
        scrollToBottom();
      } else {
        // Increase unread count
        const chat = chats.value.find(c => c.id === (msg.groupId || msg.senderId));
        if (chat) {
          chat.unreadCount++;
        }
      }
      
      // Update last message in chats list
      const chatToUpdate = chats.value.find(c => c.id === (msg.groupId || (msg.senderId === props.currentUser.id ? msg.receiverId : msg.senderId)));
      if (chatToUpdate) {
        chatToUpdate.lastMessage = msg;
        if (payload) {
          if (payload.file) {
            chatToUpdate.lastMessagePreview = payload.file.type.startsWith('image/') ? '📷 Fotoğraf' : '📁 Dosya';
          } else {
            chatToUpdate.lastMessagePreview = payload.text;
          }
        } else {
          chatToUpdate.lastMessagePreview = '[Şifreli Mesaj]';
        }
        if (chatToUpdate.type === 'group') {
          chatToUpdate.lastMessageSenderName = getSenderUsername(msg.senderId);
        }
        
        // Move chat to top of list
        const index = chats.value.indexOf(chatToUpdate);
        if (index > -1) {
          chats.value.splice(index, 1);
          chats.value.unshift(chatToUpdate);
        }
      }
    }
  });

  hubConnection.on('MessagesRead', (readerId: string) => {
    if (activeChat.value && activeChat.value.type === 'direct' && activeChat.value.id === readerId) {
      for (const msg of messages.value) {
        if (msg.senderId === props.currentUser.id) {
          msg.isRead = true;
        }
      }
      for (const msg of decryptedMessages.value) {
        if (msg.senderId === props.currentUser.id) {
          msg.isRead = true;
        }
      }
    }
  });

  hubConnection.on('MessageDeleted', (msgId: string) => {
    messages.value = messages.value.filter(m => m.id !== msgId);
    decryptedMessages.value = decryptedMessages.value.filter(m => m.id !== msgId);
    
    // Update last message in chat preview if needed
    if (activeChat.value && activeChat.value.lastMessage && activeChat.value.lastMessage.id === msgId) {
      activeChat.value.lastMessagePreview = 'Mesaj silindi';
    }
  });

  hubConnection.on('ReceiveGroupCreated', async (group: any) => {
    try {
      const response = await fetch(`${API_BASE}/api/groups/my-groups`, {
        headers: { 'Authorization': `Bearer ${props.token}` }
      });
      if (response.ok) {
        const loadedGroups = await response.json();
        const freshGroup = loadedGroups.find((g: any) => g.id === group.id);
        
        if (freshGroup) {
          const decryptedKey = await decryptAesKey(freshGroup.encryptedGroupKey, myRsaPrivateKey!);
          decryptedGroupKeys[freshGroup.id] = decryptedKey;

          const groupChat = {
            id: freshGroup.id,
            name: freshGroup.name,
            type: 'group',
            encryptedGroupKey: freshGroup.encryptedGroupKey,
            unreadCount: 1,
            lastMessagePreview: 'Grup oluşturuldu'
          };

          if (!chats.value.some(c => c.id === group.id)) {
            chats.value.unshift(groupChat);
          }
        }
      }
    } catch (err) {
      console.error('Yeni grup SignalR işlemi hatası:', err);
    }
  });

  hubConnection.on('UserRegistered', (user: any) => {
    if (!allUsers.value.some(u => u.id === user.id)) {
      allUsers.value.push(user);
      
      // Auto-add new user to chats so they can start chatting
      if (!chats.value.some(c => c.id === user.id && c.type === 'direct')) {
        chats.value.push({
          id: user.id,
          name: user.fullName || user.username,
          type: 'direct',
          publicKey: user.publicKey,
          unreadCount: 0,
          lastMessagePreview: ''
        });
      }
    }
  });

  hubConnection.on('UserPublicKeyUpdated', (data: any) => {
    console.log('Received UserPublicKeyUpdated:', data);
    const user = allUsers.value.find(u => u.id === data.id);
    if (user) {
      user.publicKey = data.publicKey;
      
      // Update existing chat object if needed
      const chat = chats.value.find(c => c.id === data.id);
      if (chat) {
        chat.publicKey = data.publicKey;
      }
    }
    if (activeChat.value && activeChat.value.id === data.id && activeChat.value.type === 'direct') {
      activeChat.value.publicKey = data.publicKey;
    }
  });

  hubConnection.on('UserOnline', (userId: string) => {
    const user = allUsers.value.find(u => u.id === userId);
    if (user) user.isOnline = true;
  });

  hubConnection.on('UserOffline', (userId: string) => {
    const user = allUsers.value.find(u => u.id === userId);
    if (user) user.isOnline = false;
  });

  hubConnection.on('UserAvatarUpdated', (data: any) => {
    const { userId, avatarUrl } = data;
    const user = allUsers.value.find(u => u.id === userId);
    if (user) user.avatarUrl = avatarUrl;
  });

  hubConnection.on('UserFullNameUpdated', (data: any) => {
    const { userId, fullName } = data;
    const user = allUsers.value.find(u => u.id === userId);
    if (user) {
      user.fullName = fullName;
      
      const chat = chats.value.find(c => c.id === userId && c.type === 'direct');
      if (chat) {
        chat.name = fullName || user.username;
      }
      
      if (activeChat.value && activeChat.value.id === userId && activeChat.value.type === 'direct') {
        activeChat.value.name = fullName || user.username;
      }

      chats.value.forEach(c => {
        if (c.type === 'group' && c.lastMessage && c.lastMessage.senderId === userId) {
          c.lastMessageSenderName = fullName || user.username;
        }
      });
    }
  });

  hubConnection.on('ReceiveGroupRemoved', (data: any) => {
    const { groupId, userId } = data;
    if (userId === props.currentUser.id) {
      chats.value = chats.value.filter(c => c.id !== groupId);
      if (activeChat.value && activeChat.value.id === groupId) {
        activeChat.value = null;
        messages.value = [];
        decryptedMessages.value = [];
      }
      alert('Bu gruptan çıkarıldınız veya ayrıldınız.');
    } else {
      if (activeChat.value && activeChat.value.id === groupId) {
        fetchGroupMembers();
      }
    }
  });

  hubConnection.on('ReceiveGroupUpdated', (data: any) => {
    const { groupId } = data;
    if (activeChat.value && activeChat.value.id === groupId) {
      fetchGroupMembers();
    }
  });

  hubConnection.start()
    .then(() => {
      connecting.value = false;
      console.log('SignalR WebSocket bağlantısı kuruldu.');
    })
    .catch(err => {
      connecting.value = false;
      console.error('SignalR WebSocket bağlantı hatası:', err);
    });
};

// Theme and Group Management Functions
const toggleTheme = () => {
  theme.value = theme.value === 'dark' ? 'light' : 'dark';
  applyTheme();
};

const applyTheme = () => {
  if (theme.value === 'light') {
    document.documentElement.classList.add('light-theme');
  } else {
    document.documentElement.classList.remove('light-theme');
  }
  localStorage.setItem('chat_theme', theme.value);
};

const openGroupDetails = async () => {
  if (!activeChat.value || activeChat.value.type !== 'group') return;
  await fetchGroupMembers();
  showGroupDetailsModal.value = true;
};

const fetchGroupMembers = async () => {
  if (!activeChat.value || activeChat.value.type !== 'group') return;
  try {
    const response = await fetch(`${API_BASE}/api/groups/${activeChat.value.id}/members`, {
      headers: { 'Authorization': `Bearer ${props.token}` }
    });
    if (response.ok) {
      activeGroupMembers.value = await response.json();
    }
  } catch (err) {
    console.error('Grup üyeleri yüklenemedi:', err);
  }
};

const removeGroupMember = async (userId: string) => {
  if (!activeChat.value || activeChat.value.type !== 'group') return;
  
  const isSelf = userId === props.currentUser.id;
  const confirmMsg = isSelf 
    ? 'Bu gruptan ayrılmak istediğinize emin misiniz?' 
    : 'Bu üyeyi gruptan çıkarmak istediğinize emin misiniz?';
    
  if (!confirm(confirmMsg)) return;

  try {
    const response = await fetch(`${API_BASE}/api/groups/${activeChat.value.id}/members/${userId}`, {
      method: 'DELETE',
      headers: { 'Authorization': `Bearer ${props.token}` }
    });

    if (response.ok) {
      if (isSelf) {
        showGroupDetailsModal.value = false;
        chats.value = chats.value.filter(c => c.id !== activeChat.value.id);
        activeChat.value = null;
        messages.value = [];
        decryptedMessages.value = [];
        alert('Gruptan ayrıldınız.');
      } else {
        await fetchGroupMembers();
      }
    } else {
      alert('Üye gruptan çıkarılamadı.');
    }
  } catch (err) {
    console.error(err);
    alert('Bir hata oluştu.');
  }
};

const leaveGroup = async () => {
  await removeGroupMember(props.currentUser.id);
};

const openAddGroupMemberModal = () => {
  selectedNewMembers.value = [];
  showAddGroupMemberModal.value = true;
};

const toggleNewGroupMemberSelection = (userId: string) => {
  const index = selectedNewMembers.value.indexOf(userId);
  if (index > -1) {
    selectedNewMembers.value.splice(index, 1);
  } else {
    selectedNewMembers.value.push(userId);
  }
};

const handleAddGroupMembers = async () => {
  if (!activeChat.value || selectedNewMembers.value.length === 0) return;
  groupMemberAdding.value = true;

  try {
    let groupAesKey = decryptedGroupKeys[activeChat.value.id];
    if (!groupAesKey) {
      groupAesKey = await decryptAesKey(activeChat.value.encryptedGroupKey, myRsaPrivateKey!);
      decryptedGroupKeys[activeChat.value.id] = groupAesKey;
    }

    const memberKeyPayloads = [];
    for (const memberId of selectedNewMembers.value) {
      const user = allUsers.value.find(u => u.id === memberId);
      const pubKeyStr = user?.publicKey || '';

      if (pubKeyStr) {
        const rsaPubKey = await importPublicKey(pubKeyStr);
        const encryptedKey = await encryptAesKey(groupAesKey, rsaPubKey);
        memberKeyPayloads.push({
          userId: memberId,
          encryptedGroupKey: encryptedKey
        });
      }
    }

    const response = await fetch(`${API_BASE}/api/groups/${activeChat.value.id}/members`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'Authorization': `Bearer ${props.token}`
      },
      body: JSON.stringify(memberKeyPayloads)
    });

    if (response.ok) {
      showAddGroupMemberModal.value = false;
      await fetchGroupMembers();
      alert('Yeni grup üyeleri başarıyla eklendi.');
    } else {
      alert('Grup üyeleri eklenemedi.');
    }
  } catch (err) {
    console.error(err);
    alert('Grup üyeleri eklenirken hata oluştu.');
  } finally {
    groupMemberAdding.value = false;
  }
};

const handleLogout = () => {
  if (hubConnection) {
    hubConnection.stop();
  }
  emit('logout');
};

// Lifecycle
onMounted(async () => {
  applyTheme();
  await loadInitialData();
  setupSignalR();
  document.addEventListener('click', (e) => {
    if (!(e.target as HTMLElement).closest('.message-actions-dropdown')) {
      activeDropdownMsgId.value = null;
    }
  });
});

onBeforeUnmount(() => {
  if (hubConnection) {
    hubConnection.stop();
  }
  Object.values(decryptedFileUrls.value).forEach(url => URL.revokeObjectURL(url));
});
</script>

<style scoped>
.message-file-attachment-wrapper {
  margin-bottom: 4px;
}
</style>
