# Product Requirements Document (PRD): Music Island Ultra-Light (Windows)

## 1. Document Metadata & Overview

| Atribut | Detail |
| :--- | :--- |
| **Nama Produk** | Music Island (Working Title) |
| **Versi Dokumen** | 1.0 (MVP Ultra-Light) |
| **Platform Target** | Windows 10 (build 19041+) & Windows 11 (x64) |
| **Tech Stack** | C# + WPF (`.NET 8`, `net8.0-windows10.0.19041.0`) + `NAudio.Wasapi` |
| **Referensi Desain** | `design.md` (*SOFT / SYSTEM — Ivory Surfaces & Cobalt Accents*) |
| **Status** | Approved Scope — Ready for Development |

**Ringkasan Produk:**
Music Island adalah utilitas desktop Windows *ultra-light* berbentuk *pill* tipis di tengah atas layar. Aplikasi ini memungkinkan pengguna menjeda lagu, berpindah trek (*Previous/Next*), dan mengatur **volume khusus aplikasi pemutar media** (seperti Brave, Chrome, Spotify, atau YouTube Music) tanpa membuka *Volume Mixer* dan tanpa mengganggu aktivitas tab browser atau jendela kerja.

---

## 2. Problem Statement & Product Goals

### Masalah yang Diselesaikan
1. **Accidental Hover:** Aplikasi Dynamic Island yang sudah ada umumnya terbuka hanya karena kursor lewat di atasnya, sehingga sering menghalangi tab browser atau tombol jendela di bagian atas layar.
2. **Mencuri Fokus (Focus Stealing):** Mengklik kontrol media sering memindahkan fokus keyboard dari aplikasi utama (editor kode, browser, atau game).
3. **Kontrol Volume yang Repot:** Mengubah volume khusus aplikasi pemutar (misal mengecilkan suara YouTube di Brave tanpa mengecilkan suara Discord/sistem) mengharuskan pengguna membuka *Windows Volume Mixer* atau berpindah tab/aplikasi.

### Tujuan Produk (Product Goals)
* Menghadirkan kontrol media universal (Play/Pause, Prev, Next) dan kontrol volume per-aplikasi yang dapat diakses dalam **1–2 klik** di bagian atas layar.
* Menjaga interaksi tetap **100% disengaja** (*strict click-to-open*) dan **tidak mencuri fokus**.
* Menjaga jejak sistem tetap sangat ringan (*event-driven*, nyaris 0% CPU saat *idle*).

---

## 3. Target User & Core Use Cases

**Target User:** Pengguna Windows yang sering mendengarkan musik/audio dari browser (Brave/Chrome/Edge) atau aplikasi desktop (Spotify/VLC) sambil bekerja, *browsing*, atau *coding*.

### Skenario Utama (Core Use Cases)
* **UC-01 (Pause Cepat):** Pengguna sedang mengetik atau *browsing*, lalu ingin menjeda lagu di tab Brave tanpa pindah tab. Pengguna mengklik *pill* di atas layar → klik tombol **Play/Pause** → klik di luar *island* (atau tekan `Esc`). Fokus keyboard tetap di aplikasi kerja.
* **UC-02 (Atur Volume Aplikasi Sumber):** Suara lagu di Spotify/Brave terlalu keras saat sedang ada panggilan atau fokus bekerja. Pengguna mengklik *pill* → menggeser *slider* volume (atau *scroll* roda mouse di atas *island*) → hanya volume aplikasi sumber yang turun, volume sistem laptop tetap.
* **UC-03 (Ganti Lagu):** Pengguna mengklik *pill* → klik **Next** atau **Previous** untuk berpindah lagu.
* **UC-04 (Menonton/Gaming Fullscreen):** Pengguna membuka video YouTube *fullscreen* atau game *fullscreen* → *island* otomatis bersembunyi agar tidak menghalangi tampilan.

---

## 4. Scope & Non-Goals (Batasan Tegas)

### In-Scope (MVP v1.0)
* *Collapsed Pill* di tengah atas layar dengan *strict click-to-open*.
* *Expanded Control Bar* ringkas: Judul lagu (1 baris), tombol Prev/Play-Pause/Next, dan Volume Slider per-aplikasi (+ *mute* & *scroll* volume).
* *Click-through* di area transparan sekitar *pill* dan *zero focus stealing*.
* Dukungan media universal via Windows GSMTC + volume per-aplikasi via WASAPI.
* *Smart Multi-Session Priority* + perpindahan sumber cepat.
* *Fullscreen Auto-Hide* dan *Minimal System Tray* (Show/Hide, Startup, Exit).

### Out of Scope / Non-Goals (Sengaja Tidak Dibuat di MVP)
* **Tidak ada *progress bar* / *seekbar*** (menghindari *timer* tiap detik agar CPU 0% saat *idle*).
* **Tidak ada *album art* besar, lirik lagu, atau widget tambahan** (timer, notifikasi sistem, cuaca, dll.).
* **Tidak ada kontrol volume per-tab browser** (WASAPI bekerja pada level proses aplikasi, misalnya seluruh `brave.exe`).
* **Tidak ada mode *hover-to-open*** atau *hover-intent*.
* **Tidak ada integrasi API pihak ketiga** (tidak perlu login Spotify/YouTube/ekstensi browser).

---

## 5. Functional Requirements & Acceptance Criteria

### FR-01: Collapsed Pill (Mode Diam)
* **Deskripsi:** Saat tertutup, *island* tampil sebagai *pill* tipis (`110px × 24px`) di tengah atas monitor utama sesuai spesifikasi `design.md` (permukaan *Ivory*, titik status *Cobalt* saat *Playing* / *Mist* saat *Paused*).
* **Acceptance Criteria:**
  * Posisi selalu berada di tengah horizontal, menempel rapi di tepi atas layar.
  * Tampil di atas jendela aplikasi normal (*Always-on-Top*) dan tidak muncul di `Alt+Tab` maupun Taskbar.

### FR-02: Strict Click-to-Open
* **Deskripsi:** *Island* hanya terbuka jika pengguna secara eksplisit mengklik *pill*.
* **Acceptance Criteria:**
  * Mengarahkan kursor (*hover*) atau menyapu kursor melewati *pill* **tidak** membuka *island*.
  * Klik kiri pada *pill* memicu animasi *expand* halus (`220ms`, `CubicEase`).

### FR-03: Expanded Control Bar
* **Deskripsi:** Saat terbuka (`340px × 96px`), *island* menampilkan 2 baris ringkas sesuai `design.md`:
  1. Baris atas: Label aplikasi sumber (UPPERCASE), judul lagu (1 baris, otomatis *ellipsis* `...`), dan tombol **Prev**, **Play/Pause** (aksen *Cobalt*), **Next**.
  2. Baris bawah: Ikon speaker (klik untuk *Mute/Unmute*), *Volume Slider* (*recessed track* + *Cobalt fill*), dan angka persentase volume.
* **Acceptance Criteria:**
  * Semua tombol merespons klik dengan umpan balik visual (*pressed state*).
  * Menggulir roda mouse (*mouse wheel*) di atas *expanded island* mengubah volume aplikasi sumber secara bertahap (misal ±5% per *notch*).

### FR-04: Click-Through & Auto-Dismiss
* **Deskripsi:** Area transparan di luar bentuk *pill*/*island* tidak memblokir klik, dan *island* mudah ditutup kembali.
* **Acceptance Criteria:**
  * Klik pada area transparan di sekitar *pill* menembus langsung ke tab browser atau tombol jendela di bawahnya.
  * Klik di mana saja di luar area *expanded island* atau menekan tombol `Esc` langsung menutup *island* kembali ke mode *Collapsed Pill*.

### FR-05: Zero Focus Stealing
* **Deskripsi:** Interaksi dengan *island* tidak memindahkan fokus jendela aktif.
* **Acceptance Criteria:**
  * Saat pengguna sedang mengetik di Notepad/VS Code/Browser, mengklik *pill* lalu menekan *Play/Pause* atau menggeser volume **tidak** menghilangkan kursor ketik dari aplikasi tersebut.

### FR-06: Universal Media Control (GSMTC)
* **Deskripsi:** Membaca metadata dan mengontrol media dari semua aplikasi yang mendukung Windows SMTC (Brave, Chrome, Edge, Spotify, Apple Music, VLC, dll.).
* **Acceptance Criteria:**
  * Judul lagu dan status *Playing/Paused* otomatis diperbarui secara *real-time* saat lagu berganti atau dijeda dari aplikasi sumber.
  * Tombol *Play/Pause*, *Next*, dan *Previous* berhasil mengendalikan aplikasi sumber tanpa ekstensi atau login.

### FR-07: Per-App Volume Control (WASAPI)
* **Deskripsi:** Mengatur volume khusus pada proses aplikasi sumber yang sedang aktif di GSMTC, bukan *master volume* laptop.
* **Acceptance Criteria:**
  * Menggeser *slider* saat sumber adalah Brave hanya mengubah volume `brave.exe` di Windows Volume Mixer; volume aplikasi lain (misal Discord/Spotify) dan volume sistem tidak berubah.
  * Jika perangkat output berubah (misal mencolok/mencabut headset atau berpindah ke Bluetooth), kontrol volume otomatis menyesuaikan ke perangkat output *default* yang baru.

### FR-08: Smart Multi-Session Priority
* **Deskripsi:** Menangani kondisi ketika lebih dari satu aplikasi media terbuka bersamaan (misal Spotify + YouTube di Brave).
* **Acceptance Criteria:**
  * Otomatis memprioritaskan sesi yang berstatus `Playing`. Jika ada dua yang sama-sama `Playing`, pilih yang paling baru aktif.
  * Jika semua `Paused`, tampilkan sesi terakhir yang aktif.
  * Pengguna dapat mengklik label nama sumber aplikasi di *expanded island* untuk berpindah (*cycle*) ke sesi media aktif lainnya secara manual.

### FR-09: Fullscreen Auto-Hide
* **Deskripsi:** Menyembunyikan *island* otomatis saat ada aplikasi *fullscreen* di monitor yang sama.
* **Acceptance Criteria:**
  * Saat game *exclusive fullscreen* atau video browser *fullscreen* (YouTube F11 / tombol *fullscreen*) aktif di monitor tempat *island* berada, *island* otomatis disembunyikan.
  * Saat keluar dari mode *fullscreen*, *island* muncul kembali sebagai *Collapsed Pill*.

### FR-10: Minimal System Tray & Single Instance
* **Deskripsi:** Manajemen aplikasi ringan melalui ikon *System Tray*.
* **Acceptance Criteria:**
  * Aplikasi hanya bisa berjalan 1 *instance* (dicegah dengan global `Mutex`).
  * Klik kanan ikon *tray* menampilkan 3 menu: **Show / Hide Island**, **Run at Windows Startup** (*checkbox*, menulis/menghapus Registry `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`), dan **Exit**.

---

## 6. Non-Functional Requirements (NFR)

| Kategori | Target |
| :--- | :--- |
| **Penggunaan CPU (Idle)** | `< 0.5%` (target `0%` karena berbasis *event*, tanpa *polling timer*). |
| **Penggunaan RAM (Idle)** | `≤ 45 MB` (target realistis WPF `.NET 8`: `20–40 MB`). |
| **Latensi Interaksi** | Respon klik buka/tutup dan *Play/Pause* `< 50 ms`. |
| **Kestabilan DPI** | *Per-Monitor DPI Aware v2* — tampilan tetap tajam di skala `100%`, `125%`, `150%`, hingga `200%`. |
| **Ukuran Distribusi** | Ringan (`~5–10 MB` *framework-dependent* atau 1 file `.exe` *self-contained*). |

---

## 7. Technical Architecture & OS Constraints

1. **Window Overlay & Click-Through (WPF + Win32):**
   * `WindowStyle="None"`, `AllowsTransparency="True"`, `Background="Transparent"`, `Topmost="True"`, `ShowInTaskbar="False"`.
   * Menambahkan *extended style* `WS_EX_NOACTIVATE` (cegah curi fokus) dan `WS_EX_TOOLWINDOW` (sembunyi dari `Alt+Tab`).
   * Karena `WS_EX_NOACTIVATE` membuat `Deactivated` dan `KeyDown` tidak terpanggil, deteksi klik luar dan tombol `Esc` menggunakan *global hook* (`WH_MOUSE_LL` & `WH_KEYBOARD_LL`) yang **hanya dipasang saat Expanded dan langsung dilepas saat Collapsed**.
2. **Kontrol Media (GSMTC):**
   * Menggunakan `Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager`.
   * Berlangganan event `SessionsChanged`, `MediaPropertiesChanged`, dan `PlaybackInfoChanged`.
3. **Volume Per-Aplikasi (WASAPI via `NAudio.Wasapi`):**
   * Mengakses `MMDeviceEnumerator` → `GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)` → `AudioSessionManager` → `ISimpleAudioVolume`.
   * Mencocokkan `SourceAppUserModelId` dari GSMTC dengan nama proses (`Process.ProcessName`) dari tiap sesi audio WASAPI (termasuk menangani multi-sesi pada Chromium/Brave dengan mengubah semua sesi yang cocok).
   * Mendaftarkan `IMMNotificationClient` untuk mendeteksi pergantian perangkat audio *default*.
4. **Deteksi Fullscreen:**
   * Kombinasi `SetWinEventHook` (`EVENT_SYSTEM_FOREGROUND` & `EVENT_OBJECT_LOCATIONCHANGE`), `SHQueryUserNotificationState`, serta perbandingan `GetWindowRect` terhadap `GetMonitorInfo().rcMonitor` (dengan mengabaikan Desktop `Progman`/`WorkerW` dan Taskbar `Shell_TrayWnd`).

---

## 8. Edge Cases & Risks

| Edge Case / Risiko | Mitigasi |
| :--- | :--- |
| **Tidak ada media aktif sama sekali** | *Collapsed Pill* tetap tampil sangat minimal dengan indikator *Mist* (atau opsional disembunyikan otomatis jika tidak ada sesi). Saat diklik, menampilkan teks `"No media playing"` dan kontrol nonaktif. |
| **Browser (Brave/Chrome) punya banyak proses/sesi audio** | Saat *slider* digeser, ubah volume pada **semua** sesi WASAPI yang memiliki nama proses sama (`brave`) agar tab mana pun yang berbunyi ikut berubah. |
| **Format `SourceAppUserModelId` berbeda (UWP/Store vs Win32)** | Buat pemetaan normalisasi string (misal `SpotifyAB.SpotifyMusic_...` → `spotify`, `Brave` → `brave`, `Chrome` → `chrome`) agar pencocokan dengan `ProcessName` WASAPI selalu akurat. |
| **Aplikasi tidak melapor ke GSMTC** | Di luar jangkauan API Windows (batasan OS); dokumentasikan bahwa aplikasi sumber harus mendukung *Windows Media Transport Controls*. |
| **Layar di-lock / Sleep-Wake** | Tangani *exception* COM saat perangkat audio sementara tidak tersedia dan inisialisasi ulang sesi WASAPI saat *island* dibuka kembali. |

---

## 9. Success Metrics (Kriteria Keberhasilan MVP)

* **Zero Accidental Opens:** 0 kali *island* terbuka sendiri saat kursor menyapu area tab browser.
* **Zero Focus Loss:** Pengguna dapat mengetik tanpa terputus setelah menekan *Play/Pause* atau mengubah volume di *island*.
* **Akurasi Volume Per-App:** 100% berhasil mengontrol volume terpisah pada Brave (YouTube/YT Music), Chrome, dan aplikasi Spotify Desktop tanpa mengubah volume sistem.
* **Efisiensi Sumber Daya:** Konsumsi CPU `0%` saat *idle* di Task Manager selama pemantauan 10 menit.