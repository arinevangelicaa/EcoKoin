# EcoKoin

EcoKoin adalah aplikasi desktop berbasis C# (WPF) yang dirancang untuk mendukung aksi iklim (Climate Action) melalui pemantauan dan efisiensi energi PC secara interaktif.

> *Small Steps, Big Impact*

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

Aplikasi WPF dengan pola MVVM. Logika domain, service, dan akses data berada di library `EcoKoin.Core`; UI di `EcoKoin.WPF`.

| Lapisan | Isi |
|---|---|
| Model | `User`, `DailyQuest` (+ `SleepQuest`, `PowerSaverQuest`, `WeatherAdaptiveQuest`), `EcoPet`, `PowerScheme`, `PowerSession`, `WeatherData`, `CarbonFinancialReport` |
| Service | `PowerMonitorService` (idle + skema daya), `WeatherService` (OpenWeatherMap), `IAppRepository` / `PostgresRepository` |
| ViewModel / View | `MainViewModel`; Dashboard, Misi & Reward, Analisis, Pengaturan |
| Data | PostgreSQL remote (tanpa database lokal), 5 tabel (`USERS`, `DAILY_QUESTS`, `ECO_PETS`, `POWER_SCHEMES`, `POWER_SESSIONS`) |

## Struktur Repositori (target)

```
EcoKoin/
├── src/
│   ├── EcoKoin.Core/                   Models, Services, ViewModels, Database/schema.sql
│   ├── EcoKoin.WPF/                    Aplikasi desktop
│   └── EcoKoin.WinForms.Prototype/     Arsip prototipe PBO
├── tests/EcoKoin.Core.Tests/
├── Database/                           arsip bukti ERD v1 (tidak dipakai aplikasi)
└── docs/                               Dokumentasi lengkap
```

## Status Saat Ini

Dokumentasi di `docs/` menjelaskan produk dalam kondisi target. Posisi repositori sekarang:

- `EcoKoin.Core` (`src/EcoKoin.Core`) sudah berisi logika domain, `IAppRepository` + `PostgresRepository` (skema v2, PostgreSQL remote; SQLite hanya di proyek tes), `PowerMonitorService`, `WeatherService`, dan `MainViewModel` (async), dengan unit test di `tests/EcoKoin.Core.Tests`. Build/test dapat dijalankan di Linux: `dotnet test EcoKoin.sln`.
- UI WPF (splash, login, registrasi, dashboard) dikerjakan tim UI; login/registrasi sudah memakai Core dan database PostgreSQL. `MainViewModel` belum terhubung ke dashboard.
- Prototipe WinForms berjalan sebagai demo PBO dengan PostgreSQL.

Perbandingan target vs saat ini dan roadmap: [docs/08-status-roadmap.md](docs/08-status-roadmap.md).

## Menjalankan

Butuh Windows, .NET SDK 10, dan **server PostgreSQL** (persyaratan tugas tidak mengizinkan database lokal).

```powershell
$env:ECOKOIN_DB_CONNECTION = "Host=<host>;Port=5432;Database=<db>;Username=<user>;Password=<password>;SSL Mode=Require"
dotnet build EcoKoin.sln
dotnet run --project src\EcoKoin.WPF
```

Connection string tidak disimpan di repo; minta ke tim lewat kanal privat. Tanpa terminal: salin `src/EcoKoin.WPF/ecokoin.local.json.example` menjadi `ecokoin.local.json` dan isi nilainya (file ini di-git-ignore). Pengguna biasa tidak perlu konfigurasi apa pun: aplikasi memakai alamat `EcoKoin.Api` bawaan, dan password database serta API key cuaca tinggal di server ([docs/09-api.md](docs/09-api.md)). File di atas hanya untuk pengembang. Set `ECOKOIN_WEATHER_API_KEY` untuk fitur cuaca. Panduan lengkap (dan cara menjalankan kondisi repo saat ini): [docs/07-setup.md](docs/07-setup.md).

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
