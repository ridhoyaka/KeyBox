# KeyBox Desktop

Aplikasi native Windows untuk menyimpan product key, serial number, API key, token, lisensi software, dan credential project secara aman menggunakan **AES-256-GCM**. Autentikasi menggunakan **USB Key + PIN lokal**.

---

## Cara Build

### Prasyarat

- **Windows 10/11 x64**
- **.NET 10 SDK** — unduh di https://dot.net

Cek instalasi:
```cmd
dotnet --version
```

### Build Debug

```cmd
cd d:\Project\KeyBox
dotnet build src\KeyBoxDesktop\KeyBoxDesktop.csproj --configuration Debug
```

Output: `src\KeyBoxDesktop\bin\Debug\net10.0-windows\win-x64\KeyBoxDesktop.dll`

### Build Release

```cmd
dotnet build src\KeyBoxDesktop\KeyBoxDesktop.csproj --configuration Release
```

---

## Cara Run

```cmd
dotnet run --project src\KeyBoxDesktop\KeyBoxDesktop.csproj
```

Atau jalankan langsung setelah build:

```cmd
src\KeyBoxDesktop\bin\Debug\net10.0-windows\win-x64\KeyBoxDesktop.exe
```

---

## Cara Publish ke .exe (Self-Contained)

Perintah ini menghasilkan satu file `.exe` yang dapat dijalankan tanpa instalasi .NET:

```cmd
dotnet publish src\KeyBoxDesktop\KeyBoxDesktop.csproj ^
  --configuration Release ^
  --runtime win-x64 ^
  --self-contained true ^
  --output publish\
```

Executable hasil publish ada di: `publish\KeyBoxDesktop.exe`

---

## Cara Menjalankan Unit Tests

```cmd
dotnet test tests\KeyBoxDesktop.Tests\KeyBoxDesktop.Tests.csproj --logger "console;verbosity=normal"
```

Hasil saat ini: **35 tests, 35 passed, 0 failed**.

---

## Struktur Project

```
KeyBoxDesktop/
├── KeyBoxDesktop.sln
├── README.md
├── src/
│   └── KeyBoxDesktop/
│       ├── App.xaml / App.xaml.cs          ← Entry point, singleton services
│       ├── MainWindow.xaml/.cs             ← Host window + navigation wiring
│       ├── GlobalUsings.cs                 ← Global using System.IO
│       ├── Models/
│       │   ├── VaultFile.cs                ← Struktur file .kbx (metadata + crypto)
│       │   ├── VaultPayload.cs             ← Payload terenkripsi (entries + settings)
│       │   ├── KeyEntry.cs                 ← Satu entry secret + kategori/tipe default
│       │   ├── UsbKeyFile.cs               ← Struktur keybox_device.key
│       │   └── AppSettings.cs              ← Pengaturan non-rahasia (last vault path)
│       ├── ViewModels/
│       │   ├── BaseViewModel.cs            ← INotifyPropertyChanged base
│       │   ├── SetupViewModel.cs           ← Setup vault baru
│       │   ├── UnlockViewModel.cs          ← Buka vault + USB detect + rate limit
│       │   ├── DashboardViewModel.cs       ← List entries + search + filter
│       │   ├── EntryDetailViewModel.cs     ← Detail entry + reveal + copy
│       │   ├── EntryEditorViewModel.cs     ← Add/edit entry
│       │   └── SettingsViewModel.cs        ← Pengaturan + ganti PIN + USB + backup
│       ├── Views/
│       │   ├── SetupView.xaml/.cs
│       │   ├── UnlockView.xaml/.cs
│       │   ├── DashboardView.xaml/.cs
│       │   ├── EntryDetailView.xaml/.cs
│       │   ├── EntryEditorView.xaml/.cs
│       │   ├── SettingsView.xaml/.cs
│       │   └── AboutView.xaml/.cs
│       ├── Services/
│       │   ├── CryptoService.cs            ← AES-GCM, PBKDF2, HKDF, DEK wrap/unwrap
│       │   ├── VaultService.cs             ← CRUD vault, unlock, lock, atomic save
│       │   ├── UsbKeyService.cs            ← Deteksi USB, baca/tulis keybox_device.key
│       │   ├── ClipboardService.cs         ← Copy + auto-clear clipboard
│       │   ├── AutoLockService.cs          ← Timer idle → auto-lock
│       │   ├── BackupService.cs            ← Buat & restore backup .kbx.bak
│       │   ├── NavigationService.cs        ← Swap view di ContentControl
│       │   └── LogService.cs               ← Log file (tanpa data sensitif)
│       ├── Commands/
│       │   └── RelayCommand.cs             ← ICommand implementation
│       ├── Converters/
│       │   └── ValueConverters.cs          ← XAML value converters
│       └── Utilities/
│           ├── Guard.cs                    ← Defensive programming helpers
│           ├── JsonHelper.cs               ← System.Text.Json wrapper
│           └── FileAtomicWriter.cs         ← Atomic file write (temp → replace)
└── tests/
    └── KeyBoxDesktop.Tests/
        ├── CryptoServiceTests.cs           ← 15 tests AES-GCM, PBKDF2, HKDF, DEK
        ├── VaultServiceTests.cs            ← 10 tests create/unlock/CRUD/tamper
        ├── UsbKeyServiceTests.cs           ← 4 tests baca/tulis/salin USB key
        └── BackupServiceTests.cs           ← 6 tests backup/validate/restore
```

---

## Arsitektur Keamanan

### Alur Kunci

```
USB Secret (32 byte, disimpan di USB)
        +
PIN → PBKDF2-SHA256 (200.000 iter) → PIN Key (32 byte)
        +
Vault Salt (32 byte, disimpan di .kbx)
        ↓
HKDF-SHA256 (info = "KeyBox-KEK-v1")
        ↓
KEK (Key Encryption Key, 32 byte)
        ↓
AES-256-GCM → Encrypt DEK → Wrapped DEK (disimpan di .kbx)

DEK (Data Encryption Key, 32 byte, hanya di memory saat unlocked)
        ↓
AES-256-GCM (nonce random 12 byte per save)
        ↓
Vault Ciphertext + Auth Tag (disimpan di .kbx)
```

### Prinsip Keamanan yang Diterapkan

| Prinsip | Implementasi |
|---|---|
| No plaintext secret | Semua data entry hanya ada di `vaultCiphertextB64` (AES-256-GCM) |
| No plaintext PIN | PIN tidak disimpan; hanya salt + iterasi yang tersimpan |
| No plaintext DEK | DEK di-wrap dengan KEK menggunakan AES-256-GCM |
| Unique nonce | `RandomNumberGenerator.GetBytes(12)` per operasi encrypt |
| Integrity check | AES-GCM authentication tag diverifikasi setiap decrypt |
| Tamper detection | Modifikasi file → tag tidak valid → error, tidak ada plaintext yang bocor |
| Memory safety | `CryptographicOperations.ZeroMemory()` untuk DEK, KEK, PIN key setelah pakai |
| Rate limiting | 5 percobaan gagal → lockout 30 detik |
| Secure random | Semua random bytes dari `RandomNumberGenerator.GetBytes()` |
| Atomic save | Tulis ke temp file → flush → validasi → replace, file lama aman jika gagal |
| Log safety | Log tidak boleh berisi secret, PIN, DEK, KEK |

---

## Cara Kerja Enkripsi/Dekripsi

### Setup (Pertama Kali)

1. Generate `DEK` (32 byte random) — kunci data utama
2. Generate `USB Secret` (32 byte random) — disimpan ke USB
3. Generate `pinSalt` (32 byte) dan `vaultSalt` (32 byte)
4. `pinKey = PBKDF2-SHA256(PIN, pinSalt, 200000)`
5. `KEK = HKDF-SHA256(USB_Secret + pinKey, vaultSalt, info="KeyBox-KEK-v1")`
6. `(wrappedDek, dekTag, dekNonce) = AES-GCM-Encrypt(KEK, DEK)`
7. `(ciphertext, vaultTag, vaultNonce) = AES-GCM-Encrypt(DEK, emptyPayloadJSON)`
8. Simpan semua ke file `.kbx` (plaintext metadata + base64 ciphertext)
9. Simpan `USB Secret` ke `keybox_device.key` di USB

### Unlock

1. Baca `USB Secret` dari USB
2. Hitung `pinKey` dan `KEK` ulang dari PIN yang dimasukkan
3. `DEK = AES-GCM-Decrypt(KEK, wrappedDek)` — gagal jika PIN/USB salah
4. `payloadJSON = AES-GCM-Decrypt(DEK, ciphertext)` — gagal jika vault rusak
5. Parse JSON → simpan di memory (`VaultPayload`)

### Save

1. Serialize `VaultPayload` → JSON bytes
2. Generate nonce baru (12 byte random)
3. `(newCiphertext, newTag, newNonce) = AES-GCM-Encrypt(DEK, jsonBytes)`
4. Update field di `VaultFile` → tulis ke temp file → atomic replace

---

## Fitur yang Sudah Selesai (MVP)

- ✅ Setup vault baru (lokasi vault + USB drive + PIN)
- ✅ Registrasi USB key (`keybox_device.key`)
- ✅ Unlock vault (USB key + PIN + rate limiting)
- ✅ CRUD entry (Tambah, Lihat, Edit, Hapus dengan konfirmasi)
- ✅ Secret masked secara default + tombol reveal/hide
- ✅ Copy secret ke clipboard + auto-clear countdown
- ✅ Search berdasarkan title, kategori, tag, notes
- ✅ Filter berdasarkan kategori
- ✅ Auto-lock setelah idle
- ✅ Lock manual
- ✅ Backup vault terenkripsi (`.kbx.bak`)
- ✅ Restore vault dari backup
- ✅ Ganti PIN (dengan re-wrap DEK)
- ✅ Salin USB key ke drive lain
- ✅ Atomic save (temp file → replace)
- ✅ Pengaturan (auto-lock, clipboard clear, mask default)
- ✅ About screen
- ✅ Log file (tanpa data sensitif)
- ✅ Error handling komprehensif
- ✅ 35 unit tests (100% pass)

---

## Fitur yang Belum Ada (Post-MVP)

- Export laporan non-rahasia (title/kategori/tanggal)
- USB removal detection saat runtime (deteksi otomatis USB dicabut)
- Custom kategori per vault
- Windows Hello / TPM / FIDO2
- Multi-vault
- Dark mode
- Installer `.msix`/`.msi`

---

## Batasan Keamanan

1. USB key berbasis file — bukan hardware security module. Keamanan bergantung pada `deviceSecretB64`, bukan nama drive.
2. Jika penyerang memiliki file `.kbx` + salinan USB key + PIN → vault dapat dibuka.
3. Tidak ada recovery jika PIN dan USB key keduanya hilang.
4. Proteksi dari malware/keylogger di OS yang sudah dikompromikan bukan dalam scope.

---

## Saran Pengembangan Berikutnya

1. Integrasi Windows Hello (biometrik)
2. Integrasi TPM via DPAPI sebagai faktor ketiga
3. Deteksi USB dicabut secara runtime (WMI `Win32_VolumeChangeEvent`)
4. Export laporan non-rahasia (title/kategori/tanggal saja)
5. Custom kategori
6. Password strength meter
7. Audit log lebih lengkap (tanpa secret)
8. Dark mode
9. Installer `.msix`
10. Integrasi FIDO2/YubiKey

---

## Informasi Teknis

| Komponen | Detail |
|---|---|
| Bahasa | C# 13 |
| Framework | .NET 10 |
| UI | WPF (Windows Presentation Foundation) |
| Arsitektur UI | MVVM |
| Target OS | Windows 10/11 x64 |
| Enkripsi | AES-256-GCM (`System.Security.Cryptography.AesGcm`) |
| KDF | PBKDF2-SHA256 (`Rfc2898DeriveBytes.Pbkdf2`, 200.000 iterasi) |
| KEK Derivation | HKDF-SHA256 (`System.Security.Cryptography.HKDF`) |
| Random | `RandomNumberGenerator.GetBytes()` |
| Serialisasi | `System.Text.Json` |
| Unit Tests | xUnit 2.6 |
| Format vault | `.kbx` (JSON terenkripsi) |
| Format backup | `.kbx.bak` (identik dengan vault) |
| Format USB key | `KeyBox/keybox_device.key` (JSON, root USB drive) |
