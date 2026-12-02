# TextSnip

[![CI](https://github.com/npm-cut/TextSnip/actions/workflows/ci.yml/badge.svg)](https://github.com/npm-cut/TextSnip/actions/workflows/ci.yml)

A small Windows tray app that copies text from anywhere on your screen. Press a hotkey, drag a rectangle over the text you want (a video, an image, a PDF that cannot be selected, a dialog box) and it lands on your clipboard.

It can also **translate** what you select, showing the translation in a small window right next to it, and it fixes the typical OCR mistakes (missing accents, letters such as `l`, `I` and `1` mixed up, misplaced spaces around punctuation) before copying.

Recognition runs entirely on your PC with the OCR engine built into Windows, and plain copying never uploads anything. Only translation goes online (see [Translation](#translation)). No account or API key is needed.

> Windows PowerToys includes a similar *Text Extractor*. TextSnip is a learning project that is meant to grow into a screen-text toolkit (see the [roadmap](#roadmap)).

## Usage

1. Start `TextSnip`; it sits in the system tray.
2. Press **Ctrl+Alt+T** (or click the tray icon). The screen freezes and dims. Both hotkeys can be changed in the tray menu (**Change hotkeys...**).
3. Drag over the text. Press **Esc** or right-click to cancel.
4. The text is copied and a notification shows a preview.

To translate instead, press **Ctrl+Alt+Y** (or use *Translate text from screen* in the tray menu) and drag over the text. The translation opens in a small window under the selection and is also copied. Drag the window by its top bar to move it and pull any edge to resize it; it stays open until you close it with **Esc** or the ✕, so you can keep several. It has buttons to copy the translation or the original.

TextSnip keeps the structure of the text: titles, paragraphs and list items stay separate, both when copying and when translating. It works this out from where each line is on the screen (gaps, text size, short lines, bullets), so unusual layouts such as several columns or tables may come out flattened.

Tray menu options:

- **Start with Windows**: runs TextSnip when you sign in, silently and without admin rights. It is stored in your own user profile and you can turn it off here at any time. It is only available when you run `TextSnip.exe` (not through `dotnet run`), and if you move the `.exe` afterwards, switch the option off and on again.
- **Fix spelling and punctuation** (on by default): before copying or translating, fixes the spacing around punctuation (`hola , amigo` → `hola, amigo`), restores missing accents (`cancion` → `canción`) and fixes letters the OCR confuses (`vvindow` → `window`, `c0mputer` → `computer`). It uses the spell checker built into Windows, offline, with the dictionaries of the languages installed in Windows. It only changes a word when the fix is clearly the same word, so names and technical terms are left alone; it cannot fix grammar (for example *llego* vs *llegó*, which are both real words).
- **Join lines into paragraphs**: merges the lines that are only wrapped (same sentence) and rejoins words split with a hyphen at the end of a line, while titles, paragraphs and list items stay separate. Off by default, which keeps every line break. Translation always joins them, because a sentence cut in two translates badly.
- **Recognition language**: pick one of the OCR languages installed in Windows, or leave it on automatic to use your Windows languages.
- **Translate to**: the language translations are written in. The original language is detected automatically.
- **Change hotkeys...**: click a box and press the combination you want for copying and for translating. It needs Ctrl, Alt or Win. If another program already uses it, TextSnip says so and keeps the previous one.

Settings are stored in `%APPDATA%\TextSnip\settings.json`.

## Translation

Translation uses Google Translate through the free endpoint its web widgets use. It is free and needs no key, but:

- The recognized text is **sent to Google** over the internet. TextSnip asks for your permission once, before the first translation. To revoke it, set `TranslationAllowed` to `false` in the settings file.
- It is not an official Google API, so Google may limit it (if you translate a lot in a short time) or change it. The code that talks to Google is isolated in `TranslationService.cs`, so it can be swapped for another service.
- Recognition still uses the *recognition language*: to translate from Japanese, for example, the Japanese OCR language has to be installed and selected.

## Requirements

- Windows 10 (version 2004, build 19041) or Windows 11.
- A language with OCR support for the text you want to read. Windows only offers OCR for the languages in your language list, so if you need Spanish, add it first: **Settings > Time & language > Language > Add a language**, choose the language, and untick *Set as my Windows display language* if you want Windows to stay as it is. Then pick it in the tray menu under **Recognition language**. Reading Spanish with the English engine drops the accents.
- To build from source: the .NET SDK 10.

## Build and run

Run it from source:

```powershell
git clone https://github.com/npm-cut/TextSnip.git
cd TextSnip
dotnet run --project src\TextSnip
```

Or build a normal Windows app, a single `TextSnip.exe` that you can double-click and that does not need .NET installed:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
```

The file is created in `publish\TextSnip.exe`. Copy it anywhere you like (for example `C:\Users\<you>\AppData\Local\TextSnip`) and run it; it has no window, only the tray icon. Windows may show a SmartScreen warning the first time, because the file is not code-signed.

Run the tests with `dotnet test`.

## How it works

- `src/TextSnip` is the Windows app (WinForms): the tray icon and menu, the global hotkey (`RegisterHotKey`), the full-screen selection overlay, the OCR call (`Windows.Media.Ocr`), the Windows spell checker (`ISpellChecker`), and the translation call and its window.
- `src/TextSnip.Core` holds the logic that does not depend on Windows: rebuilding the structure of the recognized text from the position of each line (`TextLayout`), the cautious spelling and punctuation fixes (`TextFixer`), the hotkeys (`Hotkey`), the selection geometry (`PixelRect`) and reading Google Translate's answer (`GoogleTranslateResponse`). It is covered by unit tests in `tests/`.
- The capture is a screenshot of all monitors taken before the overlay appears, so what you select is exactly what you saw, and the overlay never ends up in the recognized image. Small selections are enlarged before recognition, which improves accuracy on small text.

## Limitations

- Accuracy depends on the Windows OCR engine: small, low-contrast or stylized text may be misread, and handwriting is not supported.
- Some protected content (for example certain video players) is captured as a black image by Windows, so there is nothing to read.
- Setups with monitors at different scaling levels are handled, but have had little testing. So far it has been tried on Windows 10 21H2 only.

## Roadmap

- [x] Translate the selected text to a language you choose.
- [x] Fix spelling, accents and punctuation before copying.
- [x] Configurable hotkey.

## License

[MIT](LICENSE)
