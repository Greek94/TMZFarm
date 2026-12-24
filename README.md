# TMZ Farm

App Windows untuk menambah farm list Travian daripada halaman statistik. Ia bermula dengan pemain terkecil dan naik ke atas.

App ini hanya **menambah** sasaran ke farm list. Ia tidak menghantar raid, membina atau melatih tentera.

> **Amaran:** Travian melarang penggunaan bot. Akaun boleh digantung atau dipadam. Guna atas risiko sendiri.

## Keperluan

- Windows 10 atau 11 (64-bit)
- Google Chrome versi terkini
- Gold Club dalam akaun Travian, sebab farm list memerlukannya

## Cara guna

1. Muat turun `TMZFarm-v1.0.0-win-x64.zip` dari halaman **Releases**.
2. Extract ke folder biasa, contohnya `C:\TMZFarm`. Jangan guna `Program Files`.
3. Buka `TMZFarm.exe`. App ini tidak ditandatangani, jadi Windows SmartScreen mungkin memberi amaran.
4. Tekan **Add account**. Isi Server Url, Nickname (sama seperti nama dalam game), Username dan Password. Tekan **Add access**, kemudian **Add account** di bawah.
5. Pilih akaun itu dan tekan **Login**.
6. Di tab **Add farms**, pilih kampung, isi bilangan, dan tekan **Add farms**.

## Cara ia memilih

- Kampung yang sudah ada dalam farm list, alliance sendiri dan alliance yang namanya bermula dengan tag sendiri akan dilangkau.
- Senarai dinamakan `Statistik`, `Statistik 2` dan seterusnya. Senarai yang penuh disambung dengan senarai baharu.
- Rank terakhir disimpan, jadi app boleh menyambung kerja selepas dibuka semula.

## Data awak

Akaun, kata laluan, sesi Chrome dan log disimpan dalam folder app itu sendiri: `TMZFarm.db`, `Data` dan `logs`. Kata laluan **tidak disulitkan**. Jangan kongsi folder yang sudah digunakan; kongsi zip asal sahaja.

## Kredit

Dibina daripada [TravianBotSharp](https://github.com/vinaghost/TravianBotSharp) oleh vinaghost. Projek itu tidak menyatakan lesen, jadi hak kod asal kekal milik penulisnya.
