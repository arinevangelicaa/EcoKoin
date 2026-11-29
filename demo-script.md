# Skrip Demo EcoKoin (±8 menit)

> File ini hanya catatan demo. Belum di-commit; hapus atau pindahkan kalau tidak ingin masuk repo.

## 1. Persiapan (WAJIB, lakukan sebelum hari demo)

**Sehari sebelum**
- [ ] `git pull` di `main`, lalu `dotnet build EcoKoin.sln` sampai 0 error.
- [ ] Jalankan seluruh alur di bawah **satu kali penuh** (dry run). Beberapa bagian belum pernah dicoba di layar.
- [ ] Rekam video layar dari dry run itu sebagai cadangan kalau demo live gagal.
- [ ] Catat pengaturan sleep Windows sekarang, supaya bisa dikembalikan setelah demo:
  `powercfg /q SCHEME_CURRENT SUB_SLEEP STANDBYIDLE`

**Satu jam sebelum**
- [ ] Laptop dalam keadaan **baterai terisi**, layar internal (kecerahan lewat WMI hanya jalan di layar laptop, bukan monitor eksternal).
- [ ] Internet stabil. Cek server: buka `https://ecokoin-api-production.up.railway.app/health` → harus `{"status":"ok"}`.
- [ ] Cek cuaca lokasi demo. Tombol Terapkan kecerahan hanya muncul kalau **tutupan awan ≥ 30%**. Kalau langit cerah, ganti lokasi di Pengaturan ke kota yang sedang berawan.
- [ ] Buat **akun demo** lewat Daftar Akun (mis. `demo@gmail.com`), jangan di panggung.
- [ ] Opsional supaya onboarding tampil lagi: hapus `%LOCALAPPDATA%\EcoKoin\welcome-preferences.json`.

**15 menit sebelum (menyiapkan misi Sleep)**
- [ ] Atur Windows supaya tidur setelah 2 menit idle, login ke akun demo, lalu biarkan PC idle sampai tidur dan bangunkan.
- [ ] Buka dashboard: kartu misi Sleep harus "Selesai. Hadiah siap diklaim." (+30). Kalau tidak, jangan diandalkan di panggung.

**Catatan jujur tentang misi**
- Misi Power Saver butuh 240 menit, jadi tidak bisa live. Kalau mau ditampilkan selesai, nyalakan Energy Saver dan biarkan aplikasi terbuka ≥ 4 jam sebelumnya. Kalau tidak, tampilkan progresnya saja ("x/240 menit").
- Yang bisa live: **misi Cuaca** (Terapkan rekomendasi → klaim +15) dan klaim Sleep yang sudah disiapkan.

## 2. Alur dan skrip ucapan

| Menit | Layar | Yang dilakukan | Yang diucapkan |
|---|---|---|---|
| 0:00 | Slide / splash | Buka aplikasi | "PC kita sering boros daya karena kita lupa mengganti skema daya atau meninggalkan PC menyala. Alat bawaan Windows pasif: tidak ada umpan balik dan motivasi. EcoKoin mengubah hemat energi jadi kebiasaan lewat koin, misi harian, dan maskot EcoPet." |
| 0:45 | Login | Tunjukkan Daftar Akun, lalu masuk dengan akun demo, centang **Ingat saya** | "Akun disimpan di server, kata sandi tidak pernah disimpan polos. Dengan Ingat saya, sesi dipulihkan lain kali." |
| 1:15 | Pengaturan awal | Pilih Mode hemat daya, sleep 5 menit, lokasi → **Mulai menggunakan EcoKoin** | "Di awal pengguna memilih kebiasaan yang nyaman dan lokasi untuk saran cuaca. Semua bisa diubah di Pengaturan." |
| 2:00 | Dashboard | Tunjuk empat kartu atas | "Ini data nyata, bukan contoh: total koin dari database, cuaca dan kelembapan dari layanan cuaca, status daya dan persen baterai dibaca langsung dari laptop ini." |
| 2:45 | Dashboard | Tunjuk EcoPet (Lemas, Level 1, 0/500 XP) | "EcoPet lemas karena belum ada koin hari ini. Kondisinya mengikuti koin yang diklaim hari ini: ≥ 30 segar, 10–29 cukup semangat, di bawah itu lemas." |
| 3:15 | Dashboard | Klik **Terapkan** di kartu cuaca → jawab **Ya** | "Hari ini berawan, jadi disarankan menurunkan kecerahan. Aplikasi minta konfirmasi dulu, baru mengubah kecerahan layar lewat Windows. Layar berubah, dan misi cuaca selesai." |
| 3:45 | Dashboard | Klik **Klaim +15** | "Koin masuk: 15. Perhatikan EcoPet naik ke cukup semangat." |
| 4:15 | Dashboard | Klik **Klaim +30** (misi Sleep) | "Misi Sleep terpenuhi karena tadi PC benar-benar tidur saat ditinggal. Total 45 koin, EcoPet segar, XP 45/500." |
| 4:45 | Misi & Reward | Buka halaman | "Data yang sama: level, XP, dan tiga misi harian beserta statusnya." |
| 5:15 | Analisis | Ganti 7 hari / Bulan ini / Tahun ini | "Energi, CO₂, dan rupiah yang dihemat dihitung dari sesi hemat daya yang tercatat. Ini estimasi dari asumsi 65 W, bukan pengukuran listrik." |
| 6:15 | Pengaturan | Tunjuk profil, sleep idle, adaptif cuaca, lokasi | "Semua kebiasaan bisa diatur. Tombol Terapkan hanya mengubah Windows setelah pengguna menyetujui." |
| 6:45 | Logout / buka lagi (opsional) | Tutup, buka lagi | "Karena Ingat saya, langsung masuk dashboard." |
| 7:15 | Penutup | Kembali ke slide | "Arsitektur: WPF dengan MVVM, logika di EcoKoin.Core, server API di cloud dengan PostgreSQL, dan 300+ tes otomatis. Ke depan: pengukuran daya nyata dan kosmetik EcoPet." |

## 3. Kalau terjadi masalah

| Masalah | Tindakan |
|---|---|
| Login gagal / server tidak jawab | Cek `/health`. Kalau mati, putar video cadangan. Jangan debugging di depan penonton. |
| Tombol Terapkan cuaca tidak muncul | Awan < 30% atau data basi. Ganti lokasi di Pengaturan ke kota berawan, atau jelaskan lalu lanjut. |
| Kecerahan gagal | Layar eksternal / PC desktop tidak mendukung. Aplikasi menampilkan pesan jelas; katakan "di laptop berjalan" dan lanjut. |
| Klaim Sleep tidak aktif | Misi belum selesai (PC belum benar-benar tidur ≥ 1 menit). Tunjukkan status "Belum dijalankan. Biarkan PC tidur saat kamu tinggal." sebagai penjelasan. |
| Kartu cuaca "tidak tersedia" | Baca teks kecil di kartu "Rekomendasi Hemat Energi"; itu menyebut penyebabnya. Log: `%LOCALAPPDATA%\EcoKoin\weather-error.log`. |

## 4. Pertanyaan yang mungkin muncul

- **Apa fungsi koin?** Umpan balik dan motivasi: menentukan level (500 koin per level) dan kondisi EcoPet. Belum bisa ditukar; itu rencana ke depan.
- **Seberapa akurat hemat dayanya?** Estimasi dari `BaselineWatt` 65 W (Power Saver ±32,5 W, sleep ±58,5 W). Belum pengukuran listrik.
- **Apakah aman mengubah Windows?** Hanya setelah konfirmasi Ya/Tidak, dan hanya dua hal: waktu sleep dan kecerahan.
- **Bagaimana kalau offline?** Login dan data butuh server; cuaca memakai cache terakhir bila ada.
- **Kenapa ada server?** Supaya pengguna tidak perlu mengatur database atau API key; password database dan key cuaca hanya ada di server.

## 5. Setelah demo

- Kembalikan waktu sleep Windows ke nilai yang kamu catat di persiapan, misalnya:
  `powercfg /change standby-timeout-ac 30` dan `powercfg /change standby-timeout-dc 15`
- Kembalikan kecerahan layar secara manual.
