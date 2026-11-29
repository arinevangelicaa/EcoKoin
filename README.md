# EcoKoin

EcoKoin adalah aplikasi desktop berbasis C# (WPF) yang dirancang untuk mendukung aksi iklim (Climate Action) melalui pemantauan dan efisiensi energi PC secara interaktif.

> *Small Steps, Big Impact*

## Unduh EcoKoin Final

> **Untuk responsi dan penggunaan sehari-hari, pilih EcoKoin Final.** [Unduh EcoKoin-Final-win-x64.zip](https://github.com/arinevangelicaa/EcoKoin/releases/download/ecokoin-final/EcoKoin-Final-win-x64.zip).

1. Unduh ZIP versi **EcoKoin Final** dan ekstrak isinya.
2. Jalankan `EcoKoin.WPF.exe`. Paket menyertakan runtime .NET.
3. Hubungkan perangkat ke internet. Pengguna baru dapat memilih **Daftar akun** pada halaman Login.

Versi final terhubung melalui HTTPS ke EcoKoin API di Railway. API menggunakan PostgreSQL remote di Supabase dan meneruskan permintaan cuaca ke OpenWeatherMap. Pengguna dapat menjalankan paket final tanpa menyiapkan server PostgreSQL lokal, connection string, atau API key cuaca.

**Versi lama (arsip).** Build sebelumnya mendokumentasikan tahap pengembangan, termasuk varian yang menggunakan penyimpanan lokal atau koneksi langsung ke PostgreSQL yang perlu dikonfigurasi. Gunakan **EcoKoin Final** untuk demo dan penilaian.

## EcoKoin Team
Ketua Kelompok: Adnan Abdul Majid - 24/544058/TK/60471
- Anggota 1: Arin Evangelica Patabang - 24/534030/TK/59182
- Anggota 2: Rida Larasati - 24/539400/TK/59821

Project Junior Project TI — Departemen Teknik Elektro dan Teknologi Informasi, Fakultas Teknik, Universitas Gadjah Mada.

## Fitur Utama

1. **Gamified Power Saver & Daily Quest** — dapatkan EcoKoin setiap menjalankan skema hemat daya atau mengaktifkan mode *sleep* saat PC ditinggal.
2. **Weather-Adaptive Recommendation** — data cuaca real-time (OpenWeatherMap) menjadi dasar rekomendasi, misalnya menurunkan kecerahan layar saat mendung.
3. **Interactive Eco-Pet Mascot** — maskot yang segar atau lemas tergantung konsistensi hemat energi.
4. **Carbon & Financial Dashboard** — watt yang dihemat dikonversi menjadi estimasi CO₂ (kg) dan penghematan biaya listrik (Rupiah) dalam grafik mingguan.

## Arsitektur

Aplikasi desktop menggunakan WPF dengan pola MVVM. Pada mode bawaan, WPF mengirim permintaan HTTPS ke `EcoKoin.Api` (ASP.NET Core di Railway). API menyimpan data akun dan aktivitas di PostgreSQL remote (Supabase) dan mengambil cuaca dari OpenWeatherMap. Pemantauan daya dan interaksi dengan perangkat Windows berjalan di aplikasi desktop.

| Komponen | Tanggung jawab |
|---|---|
| `src/EcoKoin.WPF` | Login, registrasi, pengaturan awal, Dashboard, Misi & Reward, Analisis, dan Pengaturan |
| `src/EcoKoin.Core` | Model domain, layanan daya dan cuaca, kontrak API, dan akses data |
| `src/EcoKoin.Api` | Autentikasi, data pengguna, dan layanan cuaca |
| `src/EcoKoin.WinForms.Prototype` | Prototipe awal untuk tugas PBO |
| `tests/EcoKoin.Core.Tests` | Pengujian logika domain, penyimpanan data, dan API |

Skema PostgreSQL berisi enam tabel: `USERS`, `DAILY_QUESTS`, `ECO_PETS`, `POWER_SCHEMES`, `POWER_SESSIONS`, dan `POWER_SAVER_PROGRESS`. Definisi tabel tersedia di [schema.sql](src/EcoKoin.Core/Database/schema.sql).

## Menjalankan

**Dari kode sumber** — jalankan dari root repositori di Windows dengan .NET SDK 10.

```powershell
dotnet run --project src/EcoKoin.WPF/EcoKoin.WPF.csproj
```

**Membuat EXE single-file untuk Windows x64**

```powershell
dotnet publish src/EcoKoin.WPF/EcoKoin.WPF.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o dist/EcoKoin_Final
```

**Menjalankan pengujian otomatis**

```powershell
dotnet test tests/EcoKoin.Core.Tests/EcoKoin.Core.Tests.csproj
```

Konfigurasi koneksi PostgreSQL langsung tersedia untuk pengembangan. Lihat [setup](docs/07-setup.md) dan [konfigurasi API](docs/09-api.md) untuk detail mode koneksi dan konfigurasi server.

## Dokumentasi

| Dokumen | Isi |
|---|---|
| [Ringkasan Produk](docs/01-overview.md) | Latar belakang, fitur, kompetitor |
| [Arsitektur](docs/02-architecture.md) | Struktur repo, komponen, alur data |
| [Model Domain](docs/03-domain-model.md) | Referensi class + class diagram |
| [Basis Data](docs/04-database.md) | Skema PostgreSQL, ERD, cara build ulang |
| [Aplikasi WPF](docs/05-wpf-app.md) | Layout dashboard, design token |
| [Prototipe WinForms](docs/06-winforms-prototype.md) | Konsep PBO, akses PostgreSQL |
| [Setup & Menjalankan](docs/07-setup.md) | Prasyarat, build, konfigurasi |
| [Status & Roadmap](docs/08-status-roadmap.md) | Matriks fitur, masalah, langkah berikutnya |
| [EcoKoin API](docs/09-api.md) | Backend yang di-deploy, endpoint, pengamanan, cara deploy |

Indeks lengkap: [docs/README.md](docs/README.md).

## Class Diagram
<img width="1115" height="738" alt="image" src="https://github.com/user-attachments/assets/ce5e2815-8b6a-4683-a0b4-2d74fe245b8a" />
