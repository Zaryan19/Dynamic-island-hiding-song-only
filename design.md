# Design System: LIGHT LIQUID GLASS (Music Island)

Dokumen ini adalah spesifikasi desain **Light Liquid Glass** (*Airy Frosted Glass & Soft Periwinkle Accents*) untuk aplikasi **Windows Dynamic Island Ultra-Light** (`Themes/GlassTheme.xaml`).

---

## 1. Filosofi Visual
* **Calm, Airy Liquid Glass:** Permukaan kaca bening buram (*frosted clear glass*) yang ringan, tenang, dan tetap terbaca tajam di atas wallpaper terang maupun gelap (termasuk jendela browser putih).
* **Triple-Layer Glass Rim:** Menggunakan tiga lapis tepi kaca (outer hairline slate, inner specular white edge, dan top curved gloss highlight) dengan bayangan ambien netral—tanpa *colored glow* atau warna gelap/neon.
* **Soft Periwinkle Focal Accent:** Aksen biru periwinkle lembut (`#95B8EB` → `#739CE0`) dengan ikon gelap tajam (`#111318`) khusus untuk kontrol aktif (Play/Pause, progress/volume fill, dan status *Playing*).

---

## 2. Color Palette & Design Tokens

| Nama Token | Hex (ARGB / RGB) | Peran & Penggunaan |
| :--- | :--- | :--- |
| **Frosted Glass Fill** | `#E0FFFFFF` (`0.0`) → `#B8F4F6F9` (`0.18`) → `#A8EEF1F6` (`0.78`) → `#D4FFFFFF` (`1.0`) | Gradasi vertikal badan panel utama yang meniru kaca lengkung tebal. |
| **Outer Glass Hairline** | `#3864748B` | Border luar `1px` agar tepi kaca tetap jelas di atas latar putih/terang. |
| **Inner Specular Edge** | `#F5FFFFFF` (`0.0`) → `#40FFFFFF` (`0.5`) → `#C0FFFFFF` (`1.0`) | Border spekular dalam `1.2px`, offset `1px` di dalam hairline luar. |
| **Top Curved Gloss** | `#55FFFFFF` → `#00FFFFFF` | Lapisan kilau putih lembut di ~32% atas kapsul (`38px`). |
| **Periwinkle Glass (Primary)** | `#D895B8EB` → `#E6739CE0` (hover: `#F083AAE8` → `#F0648FD6`) | Tombol utama Play/Pause dengan inner top highlight `#CCFFFFFF` dan border luar `#404A76BA`. |
| **Milky White Glass (Secondary)** | `#CCF7F8FA` → `#B8E6EAF0` (hover: `#E8FFFFFF`) | Tombol Prev/Next dan badge sumber aplikasi, border `#E6FFFFFF` → `#3894A3B8`. |
| **Primary Ink** | `#111318` | Judul lagu dan ikon di dalam tombol Play/Pause. |
| **Secondary Ink** | `#1A1D24` / `#1E293B` | Ikon tombol Prev/Next (`#1A1D24`) dan teks Source Badge (`#1E293B`). |
| **Muted Ink** | `#4B5563` | Timestamp (`01:24 / 03:45`), angka volume, dan ikon speaker. |
| **Slider Track** | `#2864748B` + bottom rim `#80FFFFFF` | Trek cekung bening pada Progress/Seek Bar & Volume Slider. |
| **Slider Active Fill** | `#739CE0` → `#95B8EB` | Isi aktif periwinkle lembut. |
| **Slider Thumb** | `#FFFFFF` + border `#3064748B` | Kenop bulat putih susu (`12px × 12px`) dengan bayangan netral lembut. |

---

## 3. Tipografi

* **Font Utama (Windows Native):** `Segoe UI Variable Text` / `Segoe UI Variable Display` / `Segoe UI`.

| Token | Ukuran | Weight | Warna | Penggunaan |
| :--- | :--- | :--- | :--- | :--- |
| `TextTitleStyle` | `13px` | SemiBold (`600`) | `#111318` | Judul lagu (1 baris, `TextTrimming="CharacterEllipsis"`). |
| `TextCaptionStyle` | `9.5px` | Medium (`500`) | `#1E293B` | Badge sumber aplikasi UPPERCASE (`BRAVE`, `SPOTIFY`). |
| `TextNumericStyle` | `10.5px` | Medium (`500`) | `#4B5563` | Timestamp (`mm:ss`) & persentase volume (*tabular numerals*). |

---

## 4. Elevasi, Cahaya & Geometri

* **Expanded Panel:** `360px × 118px`, `CornerRadius="22"` (border dalam `CornerRadius="21"`).
* **Bottom Ambient Shadow:** `Color="#182030"`, `Opacity="0.14"`, `BlurRadius="22"`, `ShadowDepth="6"`, `Direction="270"` (bayangan netral, tanpa *blue glow*).
* **Full Pill Geometry:** Semua tombol & badge memakai `CornerRadius` = setengah tinggi (`34px` → `17`, `28px` → `14`, `20px` → `10`, `12px` → `6`, `4px` → `2`).
* **Crisp DPI Rendering:** `UseLayoutRounding="True"` dan `SnapsToDevicePixels="True"` pada kontainer akar agar tepi kaca `1px` tetap tajam di semua skala DPI Windows.

---

## 5. Blueprint Komponen

### State 1: Collapsed Thin Glass Handle (`72px × 4px`)
* Dibungkus *invisible hit target* `88px × 14px` (`#01000000`) agar mudah diklik tanpa menghalangi tab browser.
* **Paused / Idle:** `#B8FFFFFF` dengan border `1px` `#40475569`.
* **Playing:** Periwinkle lembut `#CC739CE0` dengan border `1px` `#404A76BA`.
* **Hover:** Mencerah lembut ke `#F2FFFFFF` (*Paused*) atau `#EE8DB1E5` (*Playing*), **tidak** membuka panel.
* **Click:** Membuka panel penuh (`220ms`, `CubicEase`).

### State 2: Expanded Light Liquid Glass Island (`360px × 118px`)
Padding dalam `16px 12px`, tersusun dalam **3 baris ringkas**:
1. **Baris 1:** Judul lagu 1 baris (`#111318`) di kiri + badge kapsul putih susu (`BRAVE` / `SPOTIFY`, klik untuk berpindah sesi) di kanan.
2. **Baris 2:** Interactive Progress / Seek Bar (`mm:ss` kiri, slider periwinkle dengan kenop putih tengah, total `mm:ss` kanan).
3. **Baris 3:** Transport controls (**Prev** `28×28`, **Play/Pause** `34×34` periwinkle glass dengan ikon `#111318`, **Next** `28×28`) di kiri + per-app **Volume Slider** (*mute* + *mouse wheel*) di kanan.

---

## 6. Animasi & Efisiensi
* **Expand / Collapse:** `220ms` / `190ms` (`CubicEase`, `EaseOut`). Otomatis menyusut setelah 5 detik tanpa interaksi, klik di luar panel, atau menekan `Esc`.
* **Button Press:** Skala turun ke `0.93` selama `80ms`.
* **Idle CPU ~0%:** Semua *global hook* dan `DispatcherTimer` (`500ms` progres & `5s` *auto-hide*) langsung dihentikan saat menyusut ke garis tipis.
