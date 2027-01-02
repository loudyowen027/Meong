# Meong - kucing asisten buat CLI AI

[English](README.md)

[![Download buat Windows](https://img.shields.io/badge/%E2%AC%87_Download_buat_Windows-2ea44f?style=for-the-badge)](https://github.com/loudyowen027/Meong/releases/latest/download/Meong-Setup.exe)

<img src="images/desktop-id.png" width="800" alt="Kucing Meong di desktop dengan chat yang kebuka">

## Pasang

1. Download **[Meong-Setup.exe](https://github.com/loudyowen027/Meong/releases/latest/download/Meong-Setup.exe)**, terus buka.
2. Klik **Install**. Kucingnya langsung muncul di desktop.

Kalau muncul "Windows protected your PC": klik **More info**, lalu **Run anyway**. Itu karena aplikasinya belum ditandatangani digital. Antivirus juga bisa nanya atau nge-scan dulu.

Butuh Windows 10/11 64-bit dan akun di salah satu AI: Claude (paket berbayar atau akun API), ChatGPT (Codex), atau penyedia yang didukung opencode. Pas pertama dibuka, Meong nanya mau pakai yang mana, ngejalanin pemasang resminya kalau belum ada di PC, terus buka halaman login-nya.

- Update: Pengaturan > Aplikasi Meong > **Cek update**. Meong download versi baru dari GitHub, terus restart sendiri. Setelan, obrolan, dan ingatan kucing tetap ada. Masih di 1.4.0 atau lebih lama: tutup Meong, jalanin installer yang baru. Meong cuma ngehubungin GitHub pas lo klik cek update.
- Copot: Settings Windows > Apps. Data tetap ada kecuali lo centang buat dihapus.
- Tanpa pasang: download [Meong.exe](https://github.com/loudyowen027/Meong/releases/latest/download/Meong.exe), taruh di folder mana aja, buka.

## Tampilannya

### Ngobrol sama kucing

Klik kucingnya, terus ketik. Pesan lo ada di kotak berwarna. Yang dikerjain AI dilipat jadi satu baris di atas jawabannya; klik baris itu buat lihat semua langkahnya, kayak di gambar ini.

<img src="images/steps-id.png" width="480" alt="Chat dengan langkah AI yang lagi dibuka">

### Lo yang nentuin izinnya

Sebelum AI ngubah file atau jalanin command, kucingnya nanya dulu. Kelihatan persis apa yang mau dia lakuin, terus pilih Izinkan atau Tolak.

<img src="images/ask-id.png" width="480" alt="Oren minta izin jalanin npm install">

### Satu layar penuh, semua kucing di samping

Deretan di kiri nunjukin siapa yang lagi kerja, nganggur, atau tidur. Klik kucing lain buat pindah ke chat dia.

<img src="images/full-id.png" width="800" alt="Chat satu layar penuh dengan tiga kucing di sisi kiri">

### Rawat kucing dan atur tampilan

Kiri: kartu kucing, tempat ngasih makan dan ngajak main. Kanan: transparansi, warna, dan gambar background chat.

<img src="images/card-id.png" width="400" alt="Kartu kucing: kenyang, senang, sayang">
<img src="images/look-id.png" width="400" alt="Pengaturan tampilan chat">

### Mereka punya kesibukan sendiri

Kucingnya jilat-jilatan, ngejar bulu kucing, dan tidur bareng.

<img src="images/play.png" width="800" alt="Kucing jilat-jilatan, main bulu kucing, dan tidur bareng">

## Pemakaian

Versi terpasang kelihatan di Pengaturan, di baris Aplikasi Meong. Nomornya diatur di `src\Version.cs`.

Build sendiri (hasilnya di `app`): `powershell -ExecutionPolicy Bypass -File build.ps1` (pakai compiler bawaan Windows).

- Klik kucing: buka/tutup chat. Klik di luar atau Esc: tutup (kerjaan tetap lanjut).
- Pin chat: tombol ⋯ di atas chat > Pin, `/pin`, atau klik kanan kucing. Chat tetap kelihatan walau lo buka app lain atau fullscreen, dan bisa digeser dari bagian atasnya. Klik pin lagi: lepas.
- Ukuran chat: tarik pinggir atau pojoknya (minimal 400x300). Tiap kucing punya ukuran sendiri dan keinget. Balik ke bawaan: tombol ⋯ di atas chat atau `/ukuran`.
- Chat satu layar penuh: tombol kotak di atas chat, F11, atau dobel klik bagian atasnya. Semua kucing loncat ke sisi kiri, lengkap sama statusnya (lagi kerja, nunggu izin, nganggur, tidur). Klik kucing lain di situ: pindah ke chat dia. Tombol kotak lagi atau F11: jadi window biasa. Minimize: masuk taskbar. Balik ke kucing jalan-jalan: tombol telapak kaki atau Esc. Buka app lain di layar yang sama: Meong ke belakang app itu dan tetap satu layar penuh, panggil lagi lewat tombolnya di taskbar. Kodenya: `src\Side.cs`.
- Mode windowed: pas lagi satu layar, tarik bagian atas chat kayak app biasa, deretan kucingnya ikut. Lepas di pinggir kiri/kanan layar: setengah layar. Di pojok: seperempat. Di atas: satu layar lagi. Pinggirnya bisa ditarik buat ngatur ukuran. Garis antara kucing dan chat juga bisa ditarik buat ngatur lebar sidebar (di satu layar penuh juga), dobel klik: balik ke lebar bawaan. Buka app lain: Meong ke belakang app itu (kalau di-pin: tetap di atas), panggil lagi lewat tombolnya di taskbar. F11 atau dobel klik: satu layar penuh. Esc: balik ke chat kecil.
- Limit selalu kelihatan: di chat besar (windowed atau satu layar penuh) ada sisa limit Claude 5 jam dan mingguan, kapan reset, dan kira-kira habis jam berapa kalau pemakaian lo segini terus (dihitung dari rata-rata sejak reset terakhir). Klik buat lihat detailnya.
- Kursor jadi tangan kebuka kalau udah nyentuh kucing, dan mengepal pas ditahan atau ditarik.
- Tarik: pindahin, lepas di atas window atau taskbar. Klik kanan: menu singkat (chat, rawat kucing, pengaturan).
- Rawat kucing (klik kanan atau `/`): `/makan`, `/bola`, `/bulu`, `/bareng`, `/diam`, `/kartu` (lapar, senang, sayang, kenangan; kebuka di dalam chat), `/ingat`, `/lupa`, `/nama`. Gosok pakai mouse: ngelus. Tiap kucing punya ingatan sendiri di `%LOCALAPPDATA%\Meong\kucing`; yang diingat ikut dikasih tahu ke AI-nya. Kucing yang dihapus bisa dipanggil balik.
- Main bareng: kucing yang selevel (lantai atau atas window yang sama) suka nyamperin satu sama lain buat sapaan, jilat-jilatan, berantem main-main, kejar-kejaran, atau tidur bareng. Bisa disuruh juga: klik kanan > "Main", atau `/bareng`.
- Mainan (klik kanan > "Main"): bola dan bulu kucing. Semua kucing di monitor yang sama ikut main, kecuali yang lagi kerja. Bulu kucing: ambil pakai mouse terus seret, kucingnya ngejar dan loncat; kalau didiemin 5 detik mereka bosen, dan 3 menit nggak dipegang mainannya kesimpen sendiri. Kodenya: `src\Wand.cs`.
- Diam di tempat: klik kanan > "Diam di tempat", per kucing. Dia nggak jalan sendiri, tapi masih bisa disamperin, dan masih ngejar bola yang lo lempar khusus buat dia.
- Kucingnya maksimal 5 dan itu-itu aja, termasuk yang lagi pergi. "Tambah kucing" manggil balik yang udah dikenal; kucing baru cuma ada kalau belum genap 5, dan langsung ditanya namanya. Ganti nama: klik kanan > "Ganti nama".
- Isi chat: pesan lo ada di kotak berwarna, jawaban AI polos. Command dan file yang dipakai AI dilipat jadi satu baris, misalnya "► Jalanin 3 command, lihat file 2x". Klik barisnya buat lihat isinya, klik lagi buat nutup.
- Copas pakai mouse: klik kanan di kolom ketik (potong, salin, tempel, urungkan, pilih semua) atau di isi obrolan (salin yang diblok, salin pesan ini tanpa perlu ngeblok, salin semua obrolan).
- Kirim gambar ke AI: Ctrl+V (screenshot atau gambar yang disalin), tarik file ke kucing atau ke chat, atau `/gambar`. Maksimal 6 tiap pesan, gambar kecilnya muncul di atas kolom ketik dan bisa dibuang lewat tanda silang. Gambar dikecilin ke 2000 piksel dan data tersembunyi di foto nggak ikut. Bisa di Claude (juga mode "Chat aja"), Codex, dan opencode (kalau modelnya bisa lihat gambar); CLI tambahan cuma teks. File selain gambar: alamatnya ditulis di pesan. Riwayat cuma nyimpen nama gambarnya. Kodenya: `src\Pics.cs`.
- Tombol di atas chat: tambah kucing, hapus kucing ini, riwayat obrolan, obrolan baru, pengaturan.
- Obrolan kesimpen otomatis (200 terakhir) di `%LOCALAPPDATA%\Meong\chats`. Buka lagi: tombol riwayat atau `/history`.
- Pengaturan kebuka di dalam chat, bukan jendela sendiri: tombol ⋯ di atas chat, klik kanan kucing > "Pengaturan…", atau `/pengaturan`. Kebagi jadi AI & izin, Kucing (nama, warna, slider ukuran 1x sampai 12x, tiap geseran 0,1), Kartu kucing, Tampilan chat, Aplikasi Meong, dan Lanjutan (setelan Claude Code). Restart Meong (semua kucing) ada di Aplikasi Meong. Esc: balik satu langkah.
- Status kayak di CLI: `/status` (akun, model, server MCP), `/token` (sisa limit, isi konteks, total token obrolan). Ngeceknya nggak makan kuota. Token dan limit cuma kebaca buat Claude.
- Model Auto (cuma Claude): `/model` lalu pilih Auto. Mulai dari Sonnet medium, naik sendiri ke Sonnet high atau Opus medium kalau AI-nya bilang tugasnya terlalu berat atau 5 langkah berturut-turut gagal. Opus high selalu nanya dulu di chat. Balik ke Sonnet medium kalau yang berat udah beres, di obrolan baru, atau setelah sejam nggak dipakai
- Hemat token (cuma Claude, bawaan nyala): `/hemat` atau tombol di `/token`. Modelnya tetap sama. Yang dikurangi: deskripsi skill panjang, dua tool yang nggak kepakai di Meong, baca file yang nggak perlu, dan obrolan diringkas sebelum lewat 200 ribu token. Kedalaman mikir "Otomatis" jadi sedang; pilihan lo sendiri tetap menang. Berlaku mulai obrolan baru, dan obrolan yang udah jalan nggak berubah. Kodenya: `Saver` di `src\Session.cs`.
- Sinkron ke app Claude (cuma Claude, bawaan mati): `/sync` atau Pengaturan > Lanjutan. Obrolannya juga muncul di claude.ai/code dan tab Code di app Claude, bukan di daftar chat biasa. Bisa dibalas dari sana selama PC dan Meong nyala. Perlu login langganan Claude. Selama nyala, satu proses Claude per obrolan aktif tetap jalan di belakang.
- Doodle di belakang chat: nggak punya gambar? Pilih pola di Pengaturan > Tampilan chat > Gambar atau doodle: kucing, jejak kaki, ikan, luar angkasa, kebun, atau jajanan. Warnanya nyesuaiin warna background.
- Tampilan chat: `/tampilan` atau Pengaturan > Tampilan chat. Bisa atur ukuran font (8 sampai 24; juga lewat Ctrl + dan Ctrl -, Ctrl + scroll, `/font`, atau tombol ⋯), transparansi, warna background (ada pilihan bikin warna sendiri), atau pakai gambar (kejelasan dan blur-nya bisa diatur, plus alas di belakang teks biar tetap kebaca di gambar yang gelap-terang); contohnya langsung kelihatan. Berlaku buat semua kucing; gambarnya disalin ke `%LOCALAPPDATA%\Meong`.
- Gelembung: titik = kerja, `!` = minta izin, centang = selesai, silang = gagal.
- Jalanin Meong.exe lagi atau dobel klik ikon tray: panggil semua kucing ke layar kursor.

## Bahasa
Meong default-nya bahasa Inggris. Ganti ke Indonesia: Settings > Meong app > "Language / Bahasa", atau `/language id`. Langsung berubah tanpa restart. Perintah `/` jalan dalam dua bahasa: `/feed` = `/makan`, `/ball` = `/bola`, `/feather` = `/bulu`, `/together` = `/bareng`, `/stay` = `/diam`, `/card` = `/kartu`, `/remember` = `/ingat`, `/forget` = `/lupa`, `/name` = `/nama`, `/saver` = `/hemat`, `/image` = `/gambar`, `/size` = `/ukuran`, `/look` = `/tampilan`, `/cats` = `/kucing`, `/remove` = `/hapus`, `/quit` = `/keluar`. Bahasa jawaban AI diatur sendiri di AI & permissions > Answer language. Di kode, tiap teks ditulis `L.T("English", "Indonesia")`.

## Tes
`bash tests/jalan.sh` build semua tes jadi satu exe di `uji`, lalu jalanin satu per satu. Jangan jalanin barengan, dan pastiin folder `uji` ada di exception Avast: scan exe baru pernah bikin PC freeze.

## Izin
| | Claude | ChatGPT (Codex) | opencode |
|---|---|---|---|
| Chat aja | tanpa tool | - | tanpa file/command |
| Tanya dulu / Baca aja | nanya sebelum ubah file/command | sandbox read-only | cuma baca |
| Auto edit | edit di folder kerja otomatis, command nanya | sandbox workspace-write, tanpa nanya | nggak ada |
| Izinkan semua | nggak nanya sama sekali, cuma buat obrolan itu | nggak ada | nggak ada |

"Izinkan semua" nggak pernah disimpan: obrolan baru atau Meong dibuka ulang = nanya lagi. Matiin: `/permissions`.

Aturan "allow" yang udah lo simpan di setelan Claude Code tetap berlaku.

## Tambah CLI lain
Tutup Meong, lalu isi `customCli` di `%LOCALAPPDATA%\Meong\config.json`. Prompt dikirim lewat stdin, tiap pesan berdiri sendiri, dan Meong tidak bisa membatasi izinnya:

    "customCli":[{"name":"Gemini","exe":"gemini","args":[]}]
