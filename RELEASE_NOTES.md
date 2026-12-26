# LOKET 00:00 — Taman Maskot v2.0.0

Horror first-person dengan teka-teki absurd dan kejar-kejaran. Mulai dari **CERITA: TAMAN MASKOT**, map besar yang baru, atau mainkan mode 365 malam. Terminal bus yang tidak ada di peta mengunci kamu dalam 365 shift malam. Setiap 00:00, jam berdetak mundur ke -00:01, dan para maskot mulai berpatroli.

**[Tonton trailer (55 detik)](https://github.com/lolipopp-cyber/loket-00-00-taman-maskot/blob/main/docs/video/trailer.mp4)**. Peringatan: cahaya berkedip dan suara keras. Direkam di Unity Editor dari map, monster, dan HUD asli, dengan gerakan kamera yang diatur.

> Build ini lolos kompilasi, tetapi belum diuji dengan dimainkan. Laporkan bug lewat tab Issues.

## Yang baru di v2.0.0

- **Peringatan:** jumpscare dan alarm memakai cahaya berkedip dan suara keras. Kilatan jumpscare bisa dikurangi lewat **Kilat cahaya** di Pengaturan.
- **Mode CERITA dengan map besar empat zona:** aula lobi setinggi 12 meter, gudang dengan rak labirin dan ban berjalan, terowongan pipa, dan ruang kendali di atas aula.
- **Monster baru, si Penyamar.** Ia berdiri di antara patung petugas dan hanya bergerak saat kamu tidak melihatnya. Kalau terlalu dekat atau terlalu lama disenter, topengnya terbelah.
- **Misi 1:** tarik 3 tuas daya. Tarikan tuas terdengar oleh Bubu.
- **Misi 2:** alarm merah menyala dan Penyamar mengejarmu. Lompati palang, merunduk di bawah gerbang, lalu tutup pintu darurat.
- **Dua rekaman VHS dari 1998:** panduan petugas sebelum shift, dan pita rahasia untuk TV tabung di lobi.
- Pemain kini bisa **melompat**, dan jongkok benar-benar memendekkan tubuh.
- Tekstur PBR 2K dan suara dari rekaman asli: alarm, percikan listrik, langkah di besi, dan gerbang raksasa.
- Semua tombol karcis krem diganti tombol gelap transparan. Layar TERTANGKAP dan HUD lebih bersih.
- Progres CERITA tersimpan setiap kali tuas ditarik.
- Ukuran unduhan lebih besar dan grafisnya lebih berat daripada versi sebelumnya.

## Yang baru di v1.3.0

- **Malam 2: Area Wahana & Ruang Kontrol.** Pintu keluar tidak punya listrik. Cari 3 sekring di meja loket, bangku tunggu, dan ruang satpam, lalu pasang ke Panel Utama. Setiap percikan memancing Bubu datang. Di Tester Speedrun, area ini muncul pada malam kedua (malam 27).
- **Tempat sembunyi:** loker berkarat dan bilik loket tertutup. Kamu mengintip lewat celah, napas mengecil, dan jantung berdetak kencang saat Bubu lewat. Kalau ia melihatmu masuk, tempat itu tidak aman.
- **Bubu lebih peka mulai Malam 2:** ia mendatangi suara larimu, dan mengejar kalau senter menyorotnya terlalu lama.
- Penyimpanan malam kini memakai PlayerPrefs. Save dari versi lama tetap terbaca.
- Perbaikan: Bubu tidak lagi lupa bahwa ia melihatmu masuk loker, dan loker tidak lagi bisa menutup jalan.

## Yang baru di v1.2.0

- **Peringatan:** jumpscare memakai kilatan cahaya cepat dan suara keras. Kalau kamu sensitif terhadap kilatan, geser **Kilat cahaya** ke kiri di Pengaturan sebelum bermain.
- Bubu-TOA versi baru: wajah terkelupas, mulut robek, dan empat animasi (berkedut, pincang, berlari, menerjang).
- Jumpscare jarak dekat saat tertangkap, lalu layar TERTANGKAP dengan tombol ULANGI dan MENU UTAMA.
- Menu utama: Bubu berpindah tempat setiap kali lampu mati, dan kadang menyerang.
- Suara dan tiga musik latar dibuat ulang: jeritan, napas, tawa, tulang patah, bisikan, dan paduan suara sumbang.
- Kelima maskot dipahat ulang dengan detail tinggi. Rahang, siku, lutut, dan ekornya bergerak.
- Lorong baru: tembok retak, keramik kotor, loket rusak, bangku, pipa, kabel, poster sobek, dan puing.
- Cahaya baru: kabut gelap, warna dingin, dan senter yang meredup saat ada benda dekat.
- Panel Malam, Suara, dan Napas baru, tombol sentuh baru, dan layar TERTANGKAP baru.
- Ikon aplikasi baru.
- Grafisnya lebih berat daripada v1.1.1. Jika HP kamu patah-patah, laporkan lewat tab Issues.

## Perbaikan di v1.1.1

- Android: SHIFT BARU, SPEEDRUN, dan LANJUTKAN tidak memulai permainan. Unity membuang komponen yang dibutuhkan game dari APK.
- Jika terjadi error, pesannya sekarang tampil di kiri bawah layar.

## Yang baru di v1.1.0

- Perbaikan untuk sentuhan yang tidak terbaca saat bermain di Android.
- Semua layar dibuat ulang: menu 3D, tombol karcis, mesin terminal, dan HUD.
- Kontrol sentuh baru. Tombol tangan menyala saat ada benda yang bisa dipakai.
- Ikon aplikasi baru dan bentuk maskot yang lebih menyeramkan.
- Tiga musik latar: menu, lorong, dan kejaran. Volumenya bisa diatur.

## Cara memasang di Windows

1. Unduh `Loket-00-00-Taman-Maskot-Windows.zip`.
2. Ekstrak semua isinya ke satu folder.
3. Jalankan `Loket0000TamanMaskot.exe` (Windows 64-bit).

Windows SmartScreen bisa muncul karena aplikasi ini tidak ditandatangani.

## Cara memasang di Android

1. Unduh `Loket-00-00-Taman-Maskot-Android.apk` di HP.
2. Buka file itu dan izinkan pemasangan dari sumber ini jika diminta.
3. Butuh HP ARM 64-bit.

APK ini memakai tanda tangan debug, jadi Play Protect bisa memberi peringatan. Game ini tidak meminta izin internet atau pembelian.

## Cara bermain

**CERITA:** tarik 3 tuas daya di lobi dan gudang, lari ke ruang kendali, lalu nyalakan saklar utama dan keluar lewat gerbang.

**365 MALAM dan SPEEDRUN:** selesaikan semua terminal di setiap shift, lalu capai pintu keluar. Lari menaikkan kebisingan. Saat meter mencapai batas, monster mengejar.

Kontrol PC:

- **WASD + mouse**: gerak dan melihat
- **Shift**: lari (berisik)
- **Ctrl / C**: jongkok (senyap)
- **Spasi**: lompat, atau lewati video
- **E**: interaksi, tahan untuk tuas, sembunyi di loker
- **F**: senter
- **Esc**: jeda atau tutup terminal

Kontrol Android: geser sisi kiri layar untuk bergerak dan sisi kanan untuk melihat. Tombol **tangan** memakai benda (tahan untuk tuas). **LARI**, **JONGKOK**, **LOMPAT**, **SENTER**, dan jeda ada di layar.

**365 MALAM** adalah mode lengkap. **SPEEDRUN** berisi 15 malam dan melewati semua lapisan.

## Monster

- **Bubu-TOA** (Lapisan 1-2): mendengar langkah kakimu.
- **Penyamar** (CERITA): patung petugas yang bergerak saat tidak dilihat.
- **Kucing Karcis / Tiket-Nya** (Lapisan 3): menutup lorong dengan lidah kertas.
- **Ulat Bus Nomer 0** (Lapisan 4): mengejar tanpa rem di terowongan melingkar.
- **Dinosaurus Stempel** (Lapisan 5-6): menaruh jebakan tinta di lantai.
- **Raja Maskot Kosong** (Lapisan 7): memakan item dari save file jika kamu diam terlalu lama.

## True Ending

Kumpulkan 12 Cap Musim, 7 Pita Rusak, dan 1 Kode Suara. Dengarkan TOA pada malam pertama.
