# 9. EcoKoin API (backend yang di-deploy)

Aplikasi WPF berjalan di PC pengguna, sehingga apa pun yang ada di dalamnya (termasuk password database dan API key cuaca) bisa dibaca pengguna. Karena itu data dan rahasia ada di server: **`EcoKoin.Api`** (ASP.NET Core) di-deploy ke hosting, dan aplikasi desktop hanya memanggilnya lewat HTTPS.

```
EcoKoin.WPF.exe (PC pengguna) --HTTPS--> EcoKoin.Api (hosting) --> PostgreSQL (Supabase)
                                                  \\--> OpenWeatherMap
```

Hanya API yang di-deploy. Aplikasi desktop tetap dibagikan sebagai exe/zip; alamat API bukan rahasia.

## Mode aplikasi

| Mode | Kapan | Rahasia di PC pengguna |
|---|---|---|
| **API** (bawaan: produksi/demo) | tidak ada konfigurasi apa pun: alamat API bawaan (`ApiConfig.DefaultBaseUrl`) dipakai; bisa diganti lewat `ApiBaseUrl` di `ecokoin.local.json` atau env `ECOKOIN_API_URL` | tidak ada (hanya token sesi, dienkripsi DPAPI bila "Ingat saya") |
| Langsung ke database (pengembangan) | hanya bila ada `DatabaseConnection` / `ECOKOIN_DB_CONNECTION` dan alamat API **tidak** diatur eksplisit | password database dan API key cuaca |

Urutan keputusan: alamat API eksplisit (env atau file) → bila tidak ada dan ada connection string database, mode langsung → selain itu alamat bawaan. Pengguna biasa cukup membuka aplikasi. Alamat API bukan rahasia (hanya tujuan panggilan), jadi aman dibangun ke dalam aplikasi; bila domain hosting berubah, ganti `DefaultBaseUrl` lalu build ulang, atau sementara pakai `ApiBaseUrl`.
Alamat API harus `https://` (`http://` hanya untuk `localhost`); alamat lain ditolak agar password tidak dikirim polos.

## Variabel lingkungan di server

| Variabel | Wajib | Isi |
|---|---|---|
| `ECOKOIN_DB_CONNECTION` | ya | connection string Npgsql ke PostgreSQL |
| `ECOKOIN_JWT_SECRET` | ya | string acak minimal 32 karakter untuk menandatangani token (server berhenti dengan pesan jelas bila kosong/pendek) |
| `ECOKOIN_WEATHER_API_KEY` | untuk cuaca | key OpenWeatherMap (tanpa ini `/weather` mengembalikan 503) |
| `ECOKOIN_TOKEN_DAYS` | tidak | masa berlaku token, default 7 hari (maks 30) |
| `ECOKOIN_RATE_AUTH_PER_MIN`, `ECOKOIN_RATE_API_PER_MIN` | tidak | batas permintaan per menit, default 10 (login/daftar per IP) dan 240 (per pengguna) |

Membuat secret: `openssl rand -base64 48`.

## Endpoint

Semua endpoint selain `/health` dan `/auth/*` membutuhkan header `Authorization: Bearer <token>`. **Identitas pengguna selalu diambil dari token, bukan dari isi permintaan.**

| Endpoint | Fungsi |
|---|---|
| `GET /health` | cek server hidup |
| `POST /auth/register`, `POST /auth/login` | buat akun, masuk (mengembalikan token + profil) |
| `GET /me`, `GET /schemes` | profil sendiri, daftar skema daya |
| `GET /weather?city=` | cuaca (key ada di server, cache 10 menit per kota) |
| `POST /sessions`, `GET /sessions`, `GET /sessions/weekly` | sesi daya milik sendiri |
| `GET /quests?date=` , `POST /quests/{id}/claim`, `POST /quests/progress` | quest harian |
| `POST /quests/powersaver/minute`, `/quests/powersaver/{id}/claim`, `GET /powersaver/minutes`, `/powersaver/daily` | quest Power Saver |
| `POST /quests/weather/apply`, `/quests/weather/claim` | quest cuaca |
| `GET /koin/total`, `/koin/today`, `/koin/on`, `/koin/per-day`, `GET /pet` | saldo, riwayat koin, hewan peliharaan |

Operasi repository berikut **sengaja tidak tersedia** lewat API karena memungkinkan klien menulis saldo atau status quest sendiri: `SaveUserAsync`, `UpdateUserProfileAsync`, `SaveQuestProgressAsync` (di `ApiRepository` melempar `NotSupportedException`). Koin hanya bertambah lewat klaim quest yang dihitung server.

## Pengamanan

- **Autentikasi:** JWT (HS256) dengan issuer/audience, masa berlaku, dan tanda tangan diverifikasi; token palsu, kedaluwarsa, atau diubah ditolak 401.
- **Otorisasi:** setiap query dibatasi `user_id` dari token; pengguna tidak bisa membaca atau mengubah data pengguna lain. Id sesi daya disimpan sebagai `userId.idKlien` agar sesi pengguna lain tidak bisa ditimpa (upsert di repository memakai id sesi).
- **Password:** PBKDF2 (100.000 iterasi, salt acak) di server; hash tidak pernah dikirim ke klien. Login yang gagal tidak membedakan email tidak ada vs password salah, dan waktu hashing disamakan.
- **Anti tebak password:** 5 kali salah mengunci akun 10 menit; batas permintaan per IP untuk `/auth/*`.
- **Batas permintaan:** per pengguna untuk endpoint lain; ukuran body maksimal 64 KB.
- **Validasi di server:** format email, panjang password (8–128), tanggal hanya dalam ±1 hari dari tanggal server, sampel menit Power Saver harus dekat waktu server (progres tidak bisa lebih cepat dari waktu nyata), sesi daya maksimal 24 jam dengan nilai watt wajar, nama kota dibatasi karakter.
- **Kesalahan:** respons tidak pernah memuat stack trace atau detail internal; log tidak memuat password atau token.
- **HTTPS:** disediakan hosting; klien menolak alamat `http://` non-localhost.

### Batasan yang jujur
Data sesi daya dan progres quest Sleep/Cuaca berasal dari PC pengguna, sehingga server tidak bisa membuktikan bahwa kejadiannya nyata. Pengguna yang sengaja bisa memanggil API untuk akunnya sendiri. Batas di atas (rentang tanggal, laju waktu nyata, nilai wajar, batas permintaan) membatasi dampaknya, tetapi tidak membuatnya mustahil.

## Menjalankan lokal

```bash
export ECOKOIN_DB_CONNECTION="Host=...;Port=5432;Database=...;Username=...;Password=...;SSL Mode=Require"
export ECOKOIN_JWT_SECRET="$(openssl rand -base64 48)"
export ECOKOIN_WEATHER_API_KEY="<key>"          # opsional
ASPNETCORE_URLS=http://localhost:5080 dotnet run --project src/EcoKoin.Api
```

Lalu isi `ApiBaseUrl` dengan `http://localhost:5080` di `ecokoin.local.json` (atau env `ECOKOIN_API_URL`) dan jalankan aplikasi WPF di Windows.

## Deploy (contoh Railway)

1. Buat proyek Railway dari repo GitHub ini. `Dockerfile` di root dipakai otomatis.
2. Di tab Variables isi `ECOKOIN_DB_CONNECTION`, `ECOKOIN_JWT_SECRET`, `ECOKOIN_WEATHER_API_KEY`. Jangan masukkan ke repo.
3. Generate domain publik; cek `https://<domain>/health` mengembalikan `{"status":"ok"}`.
4. Ubah `ApiConfig.DefaultBaseUrl` ke domain itu bila berbeda, build ulang, lalu bagikan aplikasi. Pengguna tidak perlu mengatur apa pun.

Hosting lain yang menjalankan Docker (Render, Fly.io, Azure App Service) bekerja dengan cara yang sama. Biaya dan batas gratis berubah-ubah; periksa halaman harga penyedia sebelum mendaftar. Hosting memberi port lewat variabel `PORT`, yang sudah ditangani `Dockerfile`.

## Tes

`tests/EcoKoin.Core.Tests/Api/` menjalankan API sungguhan di memori (SQLite sementara sebagai pengganti PostgreSQL): autentikasi, token palsu/kedaluwarsa, penguncian login, batas permintaan, isolasi antar pengguna, aturan quest, validasi sesi, proxy cuaca, dan klien (`ApiRepository`, `ApiAuthClient`, `ProxyWeatherProvider`) terhadap server itu.
