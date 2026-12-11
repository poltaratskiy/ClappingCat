# Clapping Cat for Visual Studio

[![Build](https://github.com/poltaratskiy/ClappingCat/actions/workflows/build.yml/badge.svg)](https://github.com/poltaratskiy/ClappingCat/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

A black cat claps for you every time your solution builds successfully. 🐈‍⬛👏

<p align="center"><img src="docs/demo.gif" alt="Clapping black cat over the Visual Studio dark theme" width="220"></p>

Inspired by [Cat clapping for VS Code](https://marketplace.visualstudio.com/items?itemName=nicosmartworking.cat-clapping). This is an independent implementation for **Visual Studio 2022 / 2026** (not VS Code).

## Features

- Pops up only after a **successful** build. Failed, cancelled and Clean-only runs are ignored.
- **Real transparency**: the green background is keyed out by a tiny pixel shader, so the cat floats over your code.
- **Sound** comes straight from the video, with volume control.
- **Stays out of your way**: never steals focus, clicks pass through it, closes itself when the clip ends.
- **Lightweight**: plain WPF, no embedded browser, no extra runtime.
- Configurable position, size, sound and keying in **Tools → Options → Clapping Cat**.

## Install

### From a release
1. Download `ClappingCat.vsix` from the [Releases](https://github.com/poltaratskiy/ClappingCat/releases) page (or from the latest successful [Actions](https://github.com/poltaratskiy/ClappingCat/actions) run).
2. Close Visual Studio and double-click the file.

### From source
Requirements: Visual Studio 2022 or newer with the **Visual Studio extension development** workload.

```bash
git clone https://github.com/poltaratskiy/ClappingCat.git
```

1. Open `ClappingCat.sln`.
2. Press **F5**. An experimental instance of Visual Studio starts with the extension loaded.
3. Build any project in that instance and watch the cat.

To install it for real, build in **Release** and run `ClappingCat/bin/Release/ClappingCat.vsix`.

## Options

**Tools → Options → Clapping Cat → General**

| Option | Default | Description |
|---|---|---|
| Enabled | `true` | Turn the cat on or off |
| Position | `TopCenter` | `TopCenter`, `Center` or `BottomRight` |
| Width (px) | `260` | Cat width; height follows the video |
| Play sound | `true` | Play the audio track |
| Volume (0-100) | `60` | Sound volume |
| Threshold | `0.08` | How green a pixel must be to become transparent. Lower it if a green fringe remains; raise it if holes appear in the cat |
| Softness | `0.12` | Edge smoothness |

## Use your own cat (or dog, or anything)

Replace `ClappingCat/Media/cat.mp4` with any **green-screen** MP4 and rebuild. For the cleanest result:

- use an even, bright green background with no shadows;
- avoid green in the subject itself;
- keep it short and small.

```bash
# trim to 3 seconds, scale to 300 px wide, keep audio
ffmpeg -i source.mp4 -t 3 -vf "scale=300:-2" -c:v libx264 -pix_fmt yuv420p -crf 22 -c:a aac cat.mp4
```

## How it works

| File | Role |
|---|---|
| [`ClappingCatPackage.cs`](ClappingCat/ClappingCatPackage.cs) | `AsyncPackage`, loaded in the background when a solution opens; subscribes to build events |
| [`BuildWatcher.cs`](ClappingCat/BuildWatcher.cs) | `IVsUpdateSolutionEvents2`: fires only when a build actually ran and succeeded |
| [`CatWindow.cs`](ClappingCat/CatWindow.cs) | Borderless transparent WPF window with a `MediaElement`, positioned over the VS main window, click-through |
| [`ChromaKeyEffect.cs`](ClappingCat/ChromaKeyEffect.cs) | WPF `ShaderEffect`; compiles the HLSL at runtime via `d3dcompiler_47.dll` (ships with Windows), so no Windows SDK is needed |
| [`Shaders/ChromaKey.hlsl`](ClappingCat/Shaders/ChromaKey.hlsl) | The chroma key itself (ps_2_0) with green-spill suppression |
| [`OptionsPage.cs`](ClappingCat/OptionsPage.cs) | Options page |

WPF's `MediaElement` can't play video with an alpha channel, so the video stays a plain green-screen MP4 and transparency is produced on the fly by the shader.

## Troubleshooting

- **No cat**: check that *Enabled* is on. Errors are written to the activity log: start `devenv /log`, then search `%AppData%\Microsoft\VisualStudio\<version>\ActivityLog.xml` for `ClappingCat`.
- **No video at all on Windows N/KN editions**: install the Media Feature Pack.
- **Green fringe or holes**: tune *Threshold* and *Softness* in the options.

## Contributing

Issues and pull requests are welcome. Ideas: more cats, a random cat per build, a sad cat on failed builds.

## License

The source code is released under the [MIT License](LICENSE). You can use, modify and distribute it freely, including commercially.

**Media note:** the bundled clip `ClappingCat/Media/cat.mp4` is a popular internet meme video. It is **not** covered by the MIT license, and its rights belong to their original owners. If you redistribute or publish the extension, replace it with a clip you made yourself or one you have a license for.

---

## По-русски

Расширение для Visual Studio 2022/2026: после каждой успешной сборки поверх окна появляется хлопающий чёрный кот со звуком. Зелёный фон вырезается шейдером, кот не забирает фокус и пропускает клики. Установка: скачайте `ClappingCat.vsix` из Releases или соберите из исходников (F5 запускает экспериментальный экземпляр VS). Настройки: **Tools → Options → Clapping Cat**. Код под лицензией MIT. Видео в комплекте — чужой мем, MIT на него не распространяется.
