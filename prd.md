# Product Requirements Document (PRD): Music Island Ultra-Light (Windows)

## 1. Document Metadata & Overview

| Atribut | Detail |
| :--- | :--- |
| **Nama Produk** | Music Island |
| **Versi Dokumen** | 2.0 (Deep Sapphire Glass + Seek Bar + Thin Handle Auto-Hide) |
| **Platform Target** | Windows 10 (build 19041+) & Windows 11 (x64) |
| **Tech Stack** | C# + WPF (`.NET 8`, `net8.0-windows10.0.19041.0`) + `NAudio.Wasapi` + `H.NotifyIcon.Wpf` |
| **Referensi Desain** | `design.md` (*Deep Sapphire Glass — Monochrome Dark Translucent Glass*) |
| **Status** | Active Implementation |

**Ringkasan Produk:**
Music Island adalah utilitas desktop Windows *ultra-light* bergaya *Deep Sapphire Glass* yang saat diam menyusut menjadi garis kaca tipis (*thin handle*) di tengah atas layar. Pengguna cukup mengklik garis tersebut untuk membuka panel kontrol media ringkas—menjeda/memutar lagu, *scrubbing* posisi lagu, berpindah trek (*Previous/Next*), dan mengatur **volume khusus aplikasi pemutar media** (Brave, Chrome, Spotify, VLC, dll.) tanpa mencuri fokus keyboard.

---

## 2. Problem Statement & Product Goals

### Masalah yang Diselesaikan
1. **Accidental Hover & Tab Clutter:** Dynamic Island konvensional sering terbuka saat kursor lewat atau memakan ruang di atas tab browser. Mode *thin glass handle* (`72×4px`) dengan *strict click-to-open* dan *auto-hide* 5 detik menjaga area atas layar tetap bersih.
2. **Mencuri Fokus (Focus Stealing):** Mengklik kontrol media sering memindahkan fokus keyboard dari editor kode, browser, atau game.
3. **Kontrol Volume & Progres yang Repot:** Melihat durasi/menggeser posisi lagu serta menurunkan volume aplikasi sumber saja (misal YouTube di Brave tanpa mengubah volume Discord/sistem) biasanya mengharuskan berpindah tab atau membuka *Volume Mixer*.

### Tujuan Produk (Product Goals)
* Menghadirkan kontrol media universal (Play/Pause, Prev, Next, Interactive Seek Bar) dan volume per-aplikasi dalam **1–2 klik** di bagian atas layar.
* Menjaga interaksi **100% disengaja** (*strict click-to-open*), **tidak mencuri fokus**, dan otomatis menyusut kembali ke garis tipis saat *idle*.
* Menjaga CPU tetap mendekati **0% saat collapsed** (semua timer & global hook berhenti saat menyusut).

---

## 3. Scope & Non-Goals

### In-Scope (v2.0)
* **Collapsed Thin Glass Handle** (`72×4px` dengan *hit area* tak terlihat `88×14px`) di tengah atas layar dengan *strict click-to-open*.
* **Auto-Hide ke Thin Handle** setelah 5 detik tanpa interaksi, klik di luar panel, atau menekan `Esc`.
* **Expanded Deep Sapphire Glass Island** (`360×114px`, 3 baris):
  1. Baris 1: Judul lagu 1 baris (*ellipsis*) + badge sumber aplikasi (`BRAVE`/`SPOTIFY`, klik untuk ganti sesi).
  2. Baris 2: **Interactive Progress / Seek Bar** dengan timestamp `mm:ss` berjalan & durasi total, mendukung klik dan *drag scrubbing*.
  3. Baris 3: Tombol **Prev / Play-Pause / Next** + **Per-App Volume Slider** (*mute* & *mouse wheel scroll*).
* *Click-through* penuh di area transparan dan *zero focus stealing*.
* Dukungan media universal via Windows GSMTC + volume per-aplikasi via WASAPI (`IMMNotificationClient` untuk pergantian perangkat audio).
* *Smart Multi-Session Priority*, *Fullscreen Auto-Hide*, dan *Minimal System Tray* (Show/Hide, Startup, Exit) + *Single Instance Mutex* + `crash.log`.

### Out of Scope / Non-Goals
* Tidak ada *album art* besar, lirik lagu, atau widget non-media (cuaca, kalender, notifikasi sistem).
* Tidak ada kontrol volume per-tab browser (WASAPI bekerja pada level proses aplikasi).
* Tidak ada mode *hover-to-open* atau integrasi API pihak ketiga (tanpa login/ekstensi browser).

---

## 4. Functional Requirements & Acceptance Criteria

### FR-01: Collapsed Thin Glass Handle (Mode Diam)
* Saat tertutup, *island* menyusut menjadi garis kaca tipis `72px × 4px` (`CornerRadius="2"`, semi-transparan `#88CBE9FD` / `#AA3781FC`) di tengah atas monitor utama.
* Dibungkus *hit target* transparan `88px × 14px` (`#01000000`) agar nyaman diklik tanpa mengganggu tab browser di kiri/kanan.
* Selalu tampil di atas jendela normal (*Always-on-Top*), tersembunyi dari `Alt+Tab` dan Taskbar.

### FR-02: Strict Click-to-Open & Idle Auto-Hide
* Mengarahkan kursor (*hover*) di atas garis tipis hanya mencerahkan tampilannya secara halus dan **tidak** membuka *island*.
* Klik kiri pada garis tipis membuka panel kaca penuh (`220ms`, `CubicEase`).
* Jika tidak ada interaksi selama **5 detik**, atau saat pengguna mengklik di luar panel / menekan `Esc`, panel otomatis menyusut kembali ke garis tipis (timer di-reset saat kursor berinteraksi dan dijeda selama *slider* sedang di-*drag*).

### FR-03: Expanded Deep Sapphire Glass Bar (3 Baris)
* **Baris 1:** Judul lagu (1 baris `CharacterEllipsis`, `#FFFFFF`) di kiri + badge sumber aplikasi (`BRAVE`/`SPOTIFY`, `#B3CBE9FD`) di kanan.
* **Baris 2:** *Interactive Progress / Seek Bar* dengan waktu berjalan (`mm:ss`) di kiri dan total durasi (`mm:ss`) di kanan.
* **Baris 3:** Tombol **Prev**, **Play/Pause** (Sapphire Glass Glow), **Next** di kiri + ikon speaker (*Mute/Unmute*), *Per-App Volume Slider*, dan persentase volume di kanan.
* Menggulir roda mouse (*mouse wheel*) di atas panel mengubah volume aplikasi sumber ±5% per *notch*.

### FR-04: Interactive Progress / Seek Bar & Efisiensi Timer
* Membaca `TimelineProperties` (`StartTime`, `EndTime`, `Position`, `LastUpdatedTime`) dari sesi GSMTC aktif dan menghitung posisi berjalan secara dinamis: `Position + (DateTimeOffset.Now - LastUpdatedTime)` saat *Playing*.
* Klik langsung atau *drag* pada slider mengirim `TryChangePlaybackPositionAsync(targetTicks)` ke aplikasi sumber.
* `DispatcherTimer` (interval `500ms`) **hanya aktif saat island terbuka dan media sedang Playing**; langsung dihentikan saat *collapsed* atau *paused* agar CPU *idle* tetap ~0%.

### FR-05: Click-Through, Auto-Dismiss & Zero Focus Stealing
* `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`, dan `WM_MOUSEACTIVATE` → `MA_NOACTIVATE` memastikan klik tombol maupun *scrubbing* slider tidak pernah memindahkan fokus keyboard dari aplikasi aktif.
* Global hook (`WH_MOUSE_LL` & `WH_KEYBOARD_LL`) hanya dipasang saat *expanded* dan langsung dilepas saat *collapsed*.

### FR-06: Universal Media Control (GSMTC) & Smart Multi-Session
* Memprioritaskan sesi `Playing` paling baru aktif, lalu sesi `Paused` paling baru aktif.
* Klik badge sumber di Baris 1 memutar (*cycle*) antar sesi media aktif.

### FR-07: Per-App Volume Control (WASAPI)
* Mencocokkan `SourceAppUserModelId` GSMTC ke proses WASAPI dan menerapkan perubahan volume/mute ke **semua** sesi audio proses tersebut (penting untuk Brave/Chrome/Edge).
* Menangani pergantian perangkat output audio via `IMMNotificationClient` tanpa crash.

### FR-08: Fullscreen Auto-Hide
* Menggunakan `SetWinEventHook` + `SHQueryUserNotificationState` (`QUNS_RUNNING_D3D_FULL_SCREEN` / `QUNS_PRESENTATION_MODE`) + perbandingan `GetWindowRect` vs `rcMonitor` sambil menolak jendela ber-`WS_CAPTION`/`WS_THICKFRAME` (mencegah *false positive* pada jendela maximized dengan taskbar *auto-hide*) serta mengabaikan `Progman`, `WorkerW`, `Shell_TrayWnd`, dan seluruh jendela milik proses `MusicIsland`.

### FR-09: System Tray, Single Instance & Crash Logging
* Hanya 1 *instance* berjalan (global `Mutex`).
* Ikon tray bertema *Deep Sapphire Glass* dengan menu klik kanan: **Show / Hide Island**, **Run at Windows Startup** (`HKCU\...\Run`), dan **Exit**.
* Global exception logger menulis error tak tertangani ke `crash.log` di sebelah executable.

---

## 5. Non-Functional Requirements (NFR)

| Kategori | Target |
| :--- | :--- |
| **CPU (Idle / Collapsed)** | `~0%` (semua timer & global hook berhenti saat collapsed). |
| **Latensi Interaksi** | Respon klik buka/tutup, *Play/Pause*, dan *Seek* `< 50 ms`. |
| **DPI Scaling** | *Per-Monitor DPI Aware v2* (`100%`–`200%`). |
