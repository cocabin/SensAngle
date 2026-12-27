<p align="center">
  <img src="docs/banner.svg" alt="SensAngle: measure your mouse sensor angle and apply it to Raw Accel" width="100%">
</p>

<p align="center">
  <b>English</b> · <a href="#türkçe">Türkçe</a> · <a href="#legal-notice">Legal notice / Yasal uyarı</a>
</p>

<p align="center">
  <img src="docs/screenshot.png" alt="Line test: a 5.7° slant measured over 5 swipes, a rotation of -5.7 suggested" width="720">
</p>

Most people do not hold their mouse perfectly straight. A sideways swipe of your wrist then comes out as a slanted line
on screen, and every flick drifts up or down a little. SensAngle measures that slant from your own movement and writes
the fix into [Raw Accel](https://github.com/RawAccelOfficial/rawaccel)'s **Rotation** setting, so your natural swipe
becomes level. It works with any mouse.

## ⬇️ Download

| | Platform | File | How |
|:-:|---|---|---|
| 🪟 | **Windows 10/11** | [SensAngle-1.0.0-windows.zip](https://github.com/cocabin/SensAngle/releases/latest/download/SensAngle-1.0.0-windows.zip) | Unzip to a folder you keep (for example `C:\SensAngle`), run `SensAngle.exe`. |

All versions: [Releases](https://github.com/cocabin/SensAngle/releases). Raw Accel 1.7.1 is included, so there is nothing
else to download. The exe is unsigned, so SmartScreen may show a warning. The Raw Accel driver itself is signed by Microsoft.

## ✨ Features

<table>
<tr>
<td width="50%" valign="top">

**📐 Sensor angle**
- **Line test:** swipe left and right like you aim; the median slant of 5 or more swipes gives the rotation
- **Flick test:** 20 flicks per round check that your first, unaimed movement is level
- Green when the slant is within 1°, a hotter red the further off it is
- Warns you to turn off angle snapping in your mouse software, which would fake the line
- Reads raw mouse input like games do: no Windows acceleration

**⚙️ Raw Accel**
- One click writes the rotation and applies it to the driver
- **Settings → Restore original rotation:** one click puts the rotation back to what it was before SensAngle first changed it
- **Restore all settings** or **Open Raw Accel** for the full original `settings.json` or advanced tuning
- Optional: re-apply your setting at Windows start-up, with no window
- Offers to install the driver on first run
- Backs up your original `settings.json` once

</td>
<td width="50%" valign="top">

**🖱️ Tools and interface**
- **Axis balance:** slide the same distance sideways and up; if they differ by more than 3%, corrects Raw Accel's Y/X ratio to even them out
- **Converter:** your sens in one game to cm/360 and to **CS2**, **Valorant** and **CoD**
- Full-window test area that grows with the window; menus disappear while you measure
- Keys: `Esc` stop measuring, `Enter` apply the rotation, `R` reset

**🧩 Small**
- One small exe, .NET Framework 4 (built into Windows)
- SensAngle itself needs no installer; no internet, no telemetry
- English and Turkish interface (follows Windows, switch with one button)

</td>
</tr>
</table>

## 🎯 How to use

1. Run `SensAngle.exe`. If Raw Accel is not installed it offers to install it; restart the PC afterwards.
   If you already used Raw Accel from another folder, copy that folder's `settings.json` next to the exe first.
2. **Line test:** click the window, hold the left button and swipe left and right a few times in your
   normal wrist range, then release. Don't try to draw a straight line; closing your eyes helps. After 5 swipes the result appears (`Esc` stops earlier).
3. Press **Apply**, then test again. Repeat until the result is green.
4. Turn on **Settings → Apply when Windows starts** so the setting comes back after every restart
   (Raw Accel's driver forgets its settings on reboot).

The method follows Struth Gaming's video
[This Setting Will Change Aiming Forever (Sensor Orientation)](https://www.youtube.com/watch?v=AsTcv792DBA).

**Good to know**
- The suggestion is *current rotation − measured slant*. This sign was taken from the video, not from Raw Accel's code.
  If the slant **grows** after you apply, please [open an issue](https://github.com/cocabin/SensAngle/issues).
- Your angle can shift as you get used to it. Test again after a few days, or after changing mouse, grip or desk.
- The CoD sens factor is a community value, not official. Check cm/360 in game once.
- Only the default Raw Accel profile is changed; per-device profiles are left alone.

<p align="center">
  <img src="docs/converter.png" alt="Sens converter with the settings panel open" width="720">
</p>

## 🔒 Privacy

Everything stays on your PC. The program has no network code. In its own folder it reads and writes `settings.json` (and its one-time
`.bak` copy) and runs Raw Accel's `writer.exe`; `installer.exe` and `rawaccel.exe` run only if you ask. It adds one entry, only if you turn it on, to
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. If you switch the language, the choice is kept in
`HKCU\Software\SensAngle`.

<details>
<summary><b>🛠️ Build from source</b></summary>

| File | What it is |
|---|---|
| `SensAngle.cs` | The whole program: window, tests, Raw Accel access (C# 5, WinForms) |
| `build.ps1` | Compiles with the C# compiler that ships with Windows, runs the self-test, makes `dist\SensAngle-<version>-windows.zip` |
| `vendor/RawAccel_v1.7.1/` | Raw Accel 1.7.1 release files, unmodified |

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

No SDK needed. `SensAngle.exe --selftest` checks the math and the `settings.json` edit (exit code 0 = ok).
</details>

---

<h2 id="türkçe">🇹🇷 Türkçe</h2>

Çoğu kişi fareyi tam düz tutmaz. Bileğini yana çevirdiğinde ekranda eğik bir çizgi çıkar ve her flick biraz yukarı ya da
aşağı kayar. SensAngle bu eğimi senin hareketinden ölçer ve düzeltmeyi [Raw Accel](https://github.com/RawAccelOfficial/rawaccel)'in
**Rotation** ayarına yazar; doğal hareketin ekranda düz çıkar. Her farede çalışır.

**İndir:** [SensAngle-1.0.0-windows.zip](https://github.com/cocabin/SensAngle/releases/latest/download/SensAngle-1.0.0-windows.zip),
kalıcı bir klasöre çıkar (örneğin `C:\SensAngle`), `SensAngle.exe`'yi çalıştır. Raw Accel 1.7.1 içinde gelir.

**Neler var**
- **Çizgi testi:** nişan alır gibi sola-sağa git; 5 ve üzeri turun ortanca eğimi Rotation değerini verir
- **Flick testi:** 20 flick'lik turda ilk hareketin düz olduğunu doğrula
- **Eksen dengesi:** aynı mesafeyi yatayda ve dikeyde kaydır; fark %3'ten büyükse Raw Accel'in Y/X oranını düzeltir
- **Sens çevirici:** bir oyundaki sens'ini cm/360'a ve CS2, Valorant, CoD sens'ine çevirir
- Test alanı pencereyle birlikte büyür; ölçerken menüler kaybolur
- Tuşlar: `Esc` ölçümü bırak, `Enter` Rotation'ı uygula, `R` sıfırla
- Çizgi testinde fare yazılımındaki açı düzeltmeyi (angle snapping) kapatmanı hatırlatır — açık olursa ölçümü bozar
- Tek tıkla Raw Accel'e uygular; istersen Windows açılışında pencere açmadan tekrar uygular
- **Ayarlar → Orijinal Rotation'a dön:** Rotation'ı SensAngle ilk değiştirmeden önceki haline tek tıkla döndürür
- **Tüm ayarları geri yükle / Raw Accel'i aç:** orijinal settings.json'ın tamamı ya da gelişmiş ayar için
- Türkçe ve İngilizce arayüz (Windows diline göre açılır, tek düğmeyle değişir)
- İnternet yok, veri toplama yok; her şey bilgisayarında kalır

**Kullanım**
1. `SensAngle.exe`'yi aç. Raw Accel kurulu değilse kurmayı önerir; sonra bilgisayarı yeniden başlat.
   Raw Accel'i başka bir klasörden kullandıysan önce o klasördeki `settings.json`'ı exe'nin yanına kopyala.
2. Çizgi testinde pencereye tıkla, sol tuşa basılı tutup bileğinin rahat aralığında birkaç kez sola-sağa git, bırak. 5 tur sonunda sonuç çıkar (`Esc` ile erken bırakabilirsin).
3. **Uygula**'ya bas, testi tekrarla; sonuç yeşil olana kadar devam et.
4. **Ayarlar → Açılışta otomatik uygula**'yı aç; Raw Accel sürücüsü ayarını yeniden başlatınca unutur.

Uygulayınca eğim **büyüyorsa** [issue aç](https://github.com/cocabin/SensAngle/issues): önerinin işaret yönü
videodaki yönteme göre belirlendi, Raw Accel kodundan doğrulanmadı.

---

<h2 id="legal-notice">⚖️ Legal notice / Yasal uyarı</h2>

<details open>
<summary><b>English</b></summary>

- SensAngle is an independent project. It is **not affiliated with, sponsored or endorsed by** the Raw Accel developers,
  Struth Gaming, or any game publisher. Raw Accel, Counter-Strike 2, Valorant, Call of Duty, Windows and other
  names are trademarks of their owners.
- Raw Accel is a mouse driver. It is widely used and generally considered safe with anti-cheat systems, but that is not a
  guarantee. Check the current rules of the games you play; you use it at your own risk.
- The software is provided under the [MIT License](LICENSE), **"as is", without warranty of any kind**.
- Third-party software in the release package: Raw Accel 1.7.1 (MIT, © 2020 a1xd) and Json.NET 13.0.1 (MIT,
  © 2007 James Newton-King), both unmodified. See [NOTICE](NOTICE).
</details>

<details>
<summary><b>Türkçe</b></summary>

- SensAngle bağımsız bir projedir. Raw Accel geliştiricileri, Struth Gaming ya da herhangi bir oyun yayıncısıyla
  **bağlantılı değildir, onlar tarafından desteklenmez ya da onaylanmaz.** Adı geçen markalar sahiplerinindir.
- Raw Accel bir fare sürücüsüdür. Anti-cheat sistemlerinde genel olarak güvenli kabul edilir ama bu bir garanti değildir;
  oynadığın oyunların güncel kurallarını kontrol et. Kullanım sorumluluğu sana aittir.
- Yazılım [MIT lisansıyla](LICENSE) **"olduğu gibi", hiçbir garanti verilmeden** sunulur.
- Paketteki üçüncü taraf yazılımlar (Raw Accel, Json.NET) değiştirilmeden dağıtılır; lisansları [NOTICE](NOTICE) dosyasında.
</details>

## 📄 License / Lisans

Copyright (c) 2026 SensAngle contributors. [MIT License](LICENSE).
