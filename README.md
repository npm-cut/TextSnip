# TextSnip

[![CI](https://github.com/npm-cut/TextSnip/actions/workflows/ci.yml/badge.svg)](https://github.com/npm-cut/TextSnip/actions/workflows/ci.yml)

A small Windows tray app that copies text from anywhere on your screen. Press a hotkey, drag a rectangle over the text you want (a video, an image, a PDF that cannot be selected, a dialog box) and it lands on your clipboard.

Recognition runs entirely on your PC with the OCR engine built into Windows. Nothing is uploaded and no account or API key is needed.

> Windows PowerToys includes a similar *Text Extractor*. TextSnip is a learning project that is meant to grow into a screen-text toolkit (see the [roadmap](#roadmap)).

## Usage

1. Start `TextSnip`; it sits in the system tray.
2. Press **Ctrl+Alt+T** (or click the tray icon). The screen freezes and dims.
3. Drag over the text. Press **Esc** or right-click to cancel.
4. The text is copied and a notification shows a preview.

Tray menu options:

- **Start with Windows**: runs TextSnip when you sign in, silently and without admin rights. It is stored in your own user profile and you can turn it off here at any time. It is only available when you run `TextSnip.exe` (not through `dotnet run`), and if you move the `.exe` afterwards, switch the option off and on again.
- **Join lines into paragraphs**: merges the lines of a paragraph and rejoins words split with a hyphen at the end of a line. Off by default, which keeps the original line breaks.
- **Recognition language**: pick one of the OCR languages installed in Windows, or leave it on automatic to use your Windows languages.

Settings are stored in `%APPDATA%\TextSnip\settings.json`.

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

- `src/TextSnip` is the Windows app (WinForms): the tray icon and menu, the global hotkey (`RegisterHotKey`), the full-screen selection overlay and the OCR call (`Windows.Media.Ocr`).
- `src/TextSnip.Core` holds the logic that does not depend on Windows: cleaning the recognized text (`TextCleaner`) and the selection geometry (`PixelRect`). It is covered by unit tests in `tests/`.
- The capture is a screenshot of all monitors taken before the overlay appears, so what you select is exactly what you saw, and the overlay never ends up in the recognized image. Small selections are enlarged before recognition, which improves accuracy on small text.

## Limitations

- Accuracy depends on the Windows OCR engine: small, low-contrast or stylized text may be misread, and handwriting is not supported.
- Some protected content (for example certain video players) is captured as a black image by Windows, so there is nothing to read.
- Setups with monitors at different scaling levels are handled, but have had little testing. So far it has been tried on Windows 10 21H2 only.

## Roadmap

- [ ] Translate the copied text to a language you choose.
- [ ] Fix spelling, accents and punctuation before copying.
- [ ] Translate text directly on the screen with an overlay.
- [ ] Configurable hotkey.

## License

[MIT](LICENSE)
