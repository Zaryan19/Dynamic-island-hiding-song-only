# Design System: SOFT / SYSTEM (Music Island Edition)

Dokumen ini adalah spesifikasi desain yang diturunkan dari studi antarmuka **SOFT / SYSTEM** (*Ivory Surfaces & Cobalt Accents*), diadaptasi secara khusus untuk aplikasi **Windows Dynamic Island Ultra-Light** (Click-to-Open, Play/Pause, Prev/Next, dan Per-App Volume).

---

## 1. Filosofi Visual
* **Cleaner, Kinder, Brighter:** Permukaan terang dan hangat (*warm off-white*) yang terasa ramah di mata, jauh dari kesan kaku atau *dark-mode* berat yang umum dipakai utilitas Windows.
* **Refined Soft UI (Tactile, bukan Neumorphism buram):** Menggunakan elevasi lembut dengan sumber cahaya konsisten dari **kiri-atas ($135^\circ$)**—menghasilkan *highlight* putih tipis di tepi atas/kiri dan bayangan hangat lembut di tepi bawah/kanan, namun tetap menjaga kontras tinggi agar mudah dibaca sekilas.
* **Focal Accent:** Warna **Cobalt** hanya digunakan untuk aksi utama (*Play/Pause*) dan indikator aktif (*Volume Fill*, *Playing Dot*) agar mata langsung menangkap status media dalam sepersekian detik.

---

## 2. Color Palette & Design Tokens

Berdasarkan 5 warna inti pada palet **SOFT / SYSTEM**, berikut token warna beserta pemetaan perannya:

| Nama | Hex | RGB / Alpha | Peran & Penggunaan |
| :--- | :--- | :--- | :--- |
| **Cobalt** | `#1459F5` | `rgb(20, 89, 245)` | Aksi utama (tombol Play/Pause), isi aktif (*active fill*) pada Volume Slider, indikator lagu sedang diputar (*Playing*). |
| **Cobalt Light** *(Gradasi Atas)* | `#266BFF` | `rgb(38, 107, 255)` | *Top-left highlight* halus pada tombol Cobalt agar terasa membulat 3D. |
| **Cobalt Deep** *(Gradasi Bawah)* | `#0D46CC` | `rgb(13, 70, 204)` | *Bottom-right depth* halus pada tombol Cobalt & *pressed state*. |
| **Sky** | `#5798FA` | `rgb(87, 152, 250)` | Aksen sekunder, *hover state* lembut, atau badge sumber aplikasi (Brave/Spotify). |
| **Mist** | `#CFD5DF` | `rgb(207, 213, 223)` | Status *inactive/paused*, trek slider yang kosong, garis pemisah halus, latar ikon netral. |
| **Ivory** *(Surface)* | `#F4F2EC` | `rgb(244, 242, 236)` | Warna utama tubuh Island (*Collapsed Pill* & *Expanded Container*), tombol sekunder, dan *thumb* slider. |
| **Ivory Highlight** | `#FAF9F5` | `rgb(250, 249, 245)` | Tepi atas-kiri (*inner/outer bevel*) untuk efek timbul (*extruded*). |
| **Ivory Recessed** | `#EAE7DF` | `rgb(234, 231, 223)` | Permukaan cekung (*inset*) seperti trek volume atau latar tombol saat ditekan (*pressed*). |
| **Charcoal** | `#1F252D` | `rgb(31, 37, 45)` | Teks utama (Judul lagu), ikon kontrol utama (Prev, Next, Volume). |
| **Charcoal Muted** | `#68707A` | `rgb(104, 112, 122)` | Teks sekunder (nama aplikasi sumber, persentase volume, label mikro). |

---

## 3. Tipografi

Menggunakan *geometric humanist sans-serif* yang bersih dan modern.
* **Font Utama (Windows Native):** `Segoe UI Variable Display` / `Segoe UI Variable Text` (bawaan Windows 11, 0 MB tambahan).
* **Font Alternatif (Bundled):** `Plus Jakarta Sans` atau `Inter` (paling mendekati karakter huruf `Aa` pada referensi).

| Token | Ukuran | Weight | Letter Spacing | Warna | Penggunaan |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `Text.Title` | `13px` | SemiBold (`600`) | `-0.01em` | Charcoal (`#1F252D`) | Judul lagu (1 baris, `TextTrimming="CharacterEllipsis"`). |
| `Text.Caption` | `10px` | Medium (`500`) | `+0.10em` | Charcoal Muted (`#68707A`) | Nama sumber aplikasi (UPPERCASE, misal `BRAVE` / `SPOTIFY`). |
| `Text.Numeric` | `11px` | Medium (`500`) | `0em` | Charcoal Muted (`#68707A`) | Angka volume opsional (misal `72%`, *tabular numerals*). |

---

## 4. Elevasi, Cahaya & Bentuk (Geometry)

Kunci kemiripan dengan **SOFT / SYSTEM** ada pada perlakuan *bevel* (tepi cahaya) dan *shadow* (bayangan):

### A. Permukaan Timbul (*Extruded* — Island, Tombol Sekunder, Slider Thumb)
* **Fill:** Gradasi vertikal sangat tipis dari `#F7F5F0` (atas) ke `#F1EFE8` (bawah).
* **Bevel Rim (`1px` Border):** Gradasi diagonal $135^\circ$ dari `#FFFFFF` (opasitas 90%, kiri-atas) ke `#DDD8CE` (opasitas 60%, kanan-bawah).
* **Drop Shadow:** Bayangan lembut ke arah bawah-kanan (`Direction: 300`, `ShadowDepth: 6`, `BlurRadius: 18`, warna `#8A8275` dengan opasitas `22%`).

### B. Permukaan Cekung (*Recessed* — Track Volume Slider)
* **Fill:** `#E6E3DA` (atau `#D8DCE3` untuk kontras lebih sejuk seperti *Mist*).
* **Efek Inset:** Border atas tipis `#CFCBC0` (opasitas 60%) dan border bawah tipis `#FFFFFF` (opasitas 80%) untuk menciptakan ilusi alur cekung.

### C. Permukaan Aksen (*Primary Cobalt* — Tombol Play/Pause)
* **Fill:** Gradasi vertikal `#266BFF` (atas) → `#1459F5` (tengah) → `#0E4AD8` (bawah).
* **Glow Shadow:** Bayangan berwarna Cobalt (`#1459F5`, opasitas `28%`, `BlurRadius: 12`, `ShadowDepth: 3`) agar tombol terasa "mengambang" dan lembut.

### D. Border Radius
* **Collapsed Pill:** `Full Pill` (setengah dari tinggi, misal tinggi `24px` → `CornerRadius="12"`).
* **Expanded Island:** `20px` (membulat penuh dan lembut seperti *Notification Card* & *Bottom Navigation* pada referensi).
* **Tombol Kontrol & Thumb Slider:** `Full Circle` (`CornerRadius="999"`).
* **Track Volume Slider:** `Full Pill` (`CornerRadius="3"` untuk tinggi `6px`).

---

## 5. Blueprint Komponen Dynamic Island

### State 1: Collapsed (Pill Tertutup di Tengah Atas)
* **Ukuran:** `110px × 24px` (cukup ringkas agar tidak menutup tab browser, namun nyaman diklik).
* **Tampilan:**
  * Permukaan **Ivory Extruded** dengan *rim* putih tipis.
  * **Kiri:** Titik indikator status (`7px × 7px`): **Cobalt** (`#1459F5`) saat *Playing*, **Mist** (`#CFD5DF`) saat *Paused*.
  * **Tengah/Kanan:** Mikro-teks atau 3 batang *mini-waveform* statis/halus berwarna **Charcoal Muted**.
* **Interaksi:**
  * *Hover:* Tidak membuka island. Opsional: tepi *rim* sedikit lebih terang untuk memberi umpan balik bahwa pill bisa diklik.
  * *Click:* Memicu animasi *expand*.

### State 2: Expanded (Panel Kontrol Ultra-Light)
* **Ukuran:** `340px × 96px` (padding dalam `14px 18px`).
* **Layout (2 Baris Ringkas):**
  1. **Baris Atas (Info + Kontrol Media):**
     * **Kiri:**
       * Label sumber (`10px`, UPPERCASE, Charcoal Muted — misal `BRAVE`)
       * Judul lagu (`13px`, SemiBold, Charcoal, *ellipsis* otomatis)
     * **Kanan (Grup Tombol Kontrol, jarak antar tombol `8px`):**
       * **Prev:** Tombol bulat `30px × 30px`, permukaan *Ivory Extruded*, ikon `Prev` Charcoal (`12px`).
       * **Play / Pause:** Tombol bulat `36px × 36px`, permukaan **Primary Cobalt** dengan *blue glow*, ikon putih bersih (`14px`).
       * **Next:** Tombol bulat `30px × 30px`, permukaan *Ivory Extruded*, ikon `Next` Charcoal (`12px`).
  2. **Baris Bawah (Per-App Volume Slider — meniru komponen *Tabs & Slider*):**
     * **Kiri:** Ikon speaker kecil Charcoal Muted (`13px`) — klik untuk *Mute/Unmute* aplikasi sumber.
     * **Tengah:** Slider kustom:
       * Track tinggi `6px`, warna *Ivory Recessed* / *Mist* (`#E4E2DA`).
       * Active Fill: **Cobalt** (`#1459F5`).
       * Thumb: Lingkaran `16px × 16px` berwarna putih/Ivory (`#FAF9F5`) dengan *drop shadow* lembut.
     * **Kanan:** Angka persentase volume (`11px`, Charcoal Muted, lebar tetap `30px` rata kanan, misal `72%`).

---

## 6. Animasi & Motion
* **Prinsip:** Cepat, lembut, dan tidak memantul berlebihan (*calm & tactile*).
* **Expand / Collapse:** Durasi `220ms` menggunakan `CubicEase` (`EasingMode.EaseOut`) pada `Width`, `Height`, dan `Opacity` konten dalam.
* **Button Press:** Skala turun halus ke `0.94` selama `80ms` agar terasa seperti tombol fisik yang empuk.

---

## 7. Catatan Implementasi Khusus WPF (.NET 8)
Agar tampilan WPF benar-benar identik dengan **SOFT / SYSTEM** tanpa membebani GPU/RAM:
1. **Window Margin untuk Shadow:** Karena `AllowsTransparency="True"` memotong bayangan yang keluar dari batas `Window`, beri `Margin="24"` di sekeliling `<Border>` utama Island agar `DropShadowEffect` tidak terpotong (*clipped*). Area margin transparan tersebut otomatis *click-through*.
2. **Simulasi Dual-Shadow (Highlight + Shadow):** Gunakan `<Border>` dengan `BorderThickness="1"` dan `BorderBrush` berupa `LinearGradientBrush` (`StartPoint="0,0"` ke `EndPoint="1,1"`) dari `#E6FFFFFF` ke `#66D1CCC0`, dipadukan dengan `DropShadowEffect` di luar. Ini jauh lebih ringan daripada menumpuk banyak layer efek.
3. **Kontras di Atas Wallpaper Gelap/Terang:** Karena Island berwarna Ivory terang, *drop shadow* hangat (`#8A8275`) akan membuatnya tetap menonjol elegan baik di atas jendela browser putih (Chrome/Brave Light Mode) maupun di atas aplikasi gelap (Dark Mode / VS Code).