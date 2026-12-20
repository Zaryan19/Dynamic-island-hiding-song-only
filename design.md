# Design System: DEEP SAPPHIRE GLASS (Music Island)

Dokumen ini adalah spesifikasi desain **Deep Sapphire Glass** (*Monochrome Dark Translucent Glass*) untuk aplikasi **Windows Dynamic Island Ultra-Light** (`Themes/GlassTheme.xaml`).

---

## 1. Filosofi Visual
* **Deep Translucent Glass:** Permukaan kaca gelap tembus pandang berbasis gradasi biru safir monokrom yang harmonis—tanpa pencampuran warna yang bertabrakan.
* **Specular Glass Lighting:** Ilusi kaca lengkung diciptakan melalui kombinasi *specular rim border* `1px` dari sudut kiri-atas (biru es terang) ke kanan-bawah (redup), dipadukan dengan *inner top sheen* tipis di bagian atas panel.
* **Ultra-Minimal Idle Presence:** Saat tidak digunakan, panel otomatis menyusut menjadi **garis tipis (thin glass handle)** di tengah atas layar agar tidak mengganggu tab browser maupun judul jendela.

---

## 2. Color Palette & Design Tokens

| Nama Token | Hex (ARGB / RGB) | Peran & Penggunaan |
| :--- | :--- | :--- |
| **Midnight Navy Glass** | `#D903195B` | Bagian atas latar panel kaca (~85% opacity). |
| **Royal Cobalt Glass** | `#CC0B2CB1` | Bagian bawah latar panel kaca (~80% opacity). |
| **Vibrant Sapphire** | `#1951FC` | Stop bawah tombol utama Play/Pause, stop awal *active fill* slider, dan *blue glow*. |
| **Electric Azure** | `#3781FC` | Stop atas tombol Play/Pause, stop tengah *active fill* slider, dan warna *thin handle* saat *Playing* (`#AA3781FC`). |
| **Ice Blue** | `#CBE9FD` | Sorotan tepi kaca (*specular rim* `#99CBE9FD`), *inner top sheen* (`#28CBE9FD` → Transparent), ujung *active fill*, *slider thumb* bercahaya, dan *thin handle* saat *Paused* (`#88CBE9FD`). |
| **Pure White** | `#FFFFFF` | Teks judul lagu dan ikon kontrol utama (Prev, Play/Pause, Next). |
| **Soft Ice Text** | `#B3CBE9FD` | Badge sumber aplikasi (`BRAVE`/`SPOTIFY`), timestamp (`01:24 / 03:45`), angka volume, dan ikon speaker. |
| **Dark Track** | `#3303195B` | Trek kosong (*inactive track*) pada Progress/Seek Bar dan Volume Slider. |

---

## 3. Tipografi

* **Font Utama (Windows Native):** `Segoe UI Variable Text` / `Segoe UI Variable Display` / `Segoe UI`.

| Token | Ukuran | Weight | Warna | Penggunaan |
| :--- | :--- | :--- | :--- | :--- |
| `TextTitleStyle` | `13px` | SemiBold (`600`) | `#FFFFFF` | Judul lagu (1 baris, `TextTrimming="CharacterEllipsis"`). |
| `TextCaptionStyle` | `9.5px` | SemiBold (`600`) | `#B3CBE9FD` | Nama sumber aplikasi UPPERCASE dalam badge pill (`BRAVE`, `SPOTIFY`). |
| `TextNumericStyle` | `10.5px` | Medium (`500`) | `#B3CBE9FD` | Timestamp durasi (`mm:ss`) & persentase volume (*tabular numerals*). |

---

## 4. Elevasi, Cahaya & Bentuk (Geometry)

### A. Glass Panel (Expanded Container)
* **Fill:** Gradasi vertikal `#D903195B` → `#CC0B2CB1`.
* **Specular Rim (`1px` Border):** Gradasi diagonal (`0,0` → `1,1`) `#99CBE9FD` → `#443781FC` → `#221951FC`.
* **Inner Top Sheen:** Lapisan tipis `28px` di tepi atas dalam panel dengan gradasi vertikal `#28CBE9FD` → `#00CBE9FD` (`IsHitTestVisible="False"`).
* **Drop Shadow:** Bayangan gelap lembut (`Color: #020B2B`, `Opacity: 0.52`, `BlurRadius: 22`, `ShadowDepth: 8`).
* **Border Radius:** `CornerRadius="20"`.

### B. Tombol & Slider
* **Play/Pause (Primary Glass Pill — `34px × 34px`):** Gradasi `#3781FC` → `#1951FC`, border atas `#80CBE9FD` → `#221951FC`, dan *blue glow* (`#1951FC`, `BlurRadius: 14`, `Opacity: 0.55`).
* **Prev / Next (Secondary Translucent — `28px × 28px`):** Latar `#1F3781FC` dengan rim `#38CBE9FD`, menjadi `#403781FC` saat *hover*.
* **Progress / Seek Bar & Volume Slider:** Trek tinggi `4px` warna `#3303195B` (`CornerRadius="2"`), *active fill* gradasi horizontal `#1951FC` → `#3781FC` → `#CBE9FD`, dan *thumb* lingkaran `11px × 11px` warna `#CBE9FD` dengan *glow* lembut.

---

## 5. Blueprint Komponen Dynamic Island

### State 1: Collapsed Thin Glass Handle (Mode Diam)
* **Visual Bar:** `72px × 4px`, `CornerRadius="2"`, semi-transparan `#88CBE9FD` (*Paused*) atau `#AA3781FC` (*Playing*) dengan *glow* halus.
* **Invisible Hit Target:** Area klik `88px × 14px` (`Background="#01000000"`) mengelilingi garis tipis agar mudah diklik tanpa menghalangi tab browser di kiri/kanannya. Area di luar `88px × 14px` 100% *click-through*.
* **Interaksi:**
  * *Hover:* Hanya menerangkan garis tipis secara lembut (`#DDCBE9FD`), **tidak** membuka island.
  * *Click:* Memicu animasi *expand* ke panel kaca penuh.

### State 2: Expanded Glass Island (`360px × 114px`)
Padding dalam `16px 11px`, terbagi dalam **3 baris ringkas**:
1. **Baris 1 (Judul + Badge Sumber):**
   * **Kiri:** Judul lagu 1 baris (`#FFFFFF`, `CharacterEllipsis`).
   * **Kanan:** Badge pill sumber aplikasi (`BRAVE` / `SPOTIFY`) dengan indikator titik status — klik untuk berpindah sesi jika ada >1 media aktif.
2. **Baris 2 (Interactive Progress / Seek Bar):**
   * **Kiri:** Waktu berjalan (`mm:ss`, tabular `#B3CBE9FD`).
   * **Tengah:** Slider progres interaktif (klik langsung atau *drag* untuk *scrubbing*).
   * **Kanan:** Durasi total (`mm:ss`, tabular `#B3CBE9FD`).
3. **Baris 3 (Kontrol Transport + Per-App Volume):**
   * **Kiri:** Grup tombol **Prev** (`28×28`), **Play/Pause** (`34×34` Sapphire Glow), **Next** (`28×28`).
   * **Kanan:** Ikon speaker (*Mute/Unmute*), slider volume per-aplikasi ringkas, dan angka persentase (`#B3CBE9FD`), mendukung *mouse wheel scroll*.

---

## 6. Animasi & Motion
* **Expand:** `220ms` (`CubicEase`, `EaseOut`) dari `72×4` → `360×114` disertai *fade-in* konten.
* **Collapse (Auto-Hide / Outside Click / `Esc`):** `190ms` (`CubicEase`, `EaseOut`) kembali menyusut menjadi garis tipis `72×4` setelah 5 detik tanpa interaksi, klik di luar panel, atau menekan `Esc`.
* **Button Press:** Skala turun halus ke `0.93` selama `80ms`.

---

## 7. Catatan Implementasi WPF (.NET 8)
* **Window Margin `24px`:** `Window` berukuran tetap `408px × 162px` (`360+48` × `114+48`) dengan `AllowsTransparency="True"` dan `Background="Transparent"` agar *drop shadow* tidak terpotong dan area kosong di sekitar panel tetap *click-through*.
* **Zero Focus Stealing:** Kombinasi `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`, dan `WM_MOUSEACTIVATE` → `MA_NOACTIVATE`.
* **Expanded-Only Timers:** `DispatcherTimer` (500ms untuk progres & 5 detik untuk *auto-hide*) langsung dihentikan saat *collapse* ke garis tipis agar penggunaan CPU *idle* tetap mendekati 0%.
