# waifu2x-GUI
![waifu2x-GUI 2.2.0 showing the Upscale tab and image queue](docs/screenshot.png)
Windows Multilingual GUI for [waifu2x-ncnn-vulkan](https://github.com/nihui/waifu2x-ncnn-vulkan), [realesrgan-ncnn-vulkan](https://github.com/xinntao/Real-ESRGAN-ncnn-vulkan), [realcugan-ncnn-vulkan](https://github.com/nihui/realcugan-ncnn-vulkan) and [realsr-ncnn-vulkan](https://github.com/nihui/realsr-ncnn-vulkan).

Waifu2x is an image scaling and noise reduction program designed primarily for anime-style art, but it can also be used for other types of photos. It was inspired by the Super-Resolution Convolutional Neural Network (SRCNN) and uses deep learning techniques to upscale images while reducing noise.

This project was forked from [waifu2x-ncnn-vulkan-GUI](https://github.com/RxinnotRstar/waifu2x-ncnn-vulkan-GUI). The original developer is [f11894](https://github.com/f11894).

## Download
Download the [Windows x64 portable build](https://github.com/flavw/waifu2x-GUI/releases/latest). Extract the ZIP and run `waifu2x.exe`. Keep the `resources` folder alongside it.

See the [changelog](CHANGELOG.md) for the changes in 2.2.0.

## Localization
In portable builds with the `resources` folder, edit or add translations in `resources/languages` next to the application.
In Preferences, **Automatic (Windows)** follows the display language. For example, Spanish from Spain uses the Spanish translation, and an unsupported language falls back to English. A manual choice is saved for future launches.

**Translation note:** The Hindi (`hi-IN`) translation in version 2.2.0 was created with AI assistance. Corrections from Hindi speakers are welcome.

## Portable engine versions
- [waifu2x-ncnn-vulkan 20250915](https://github.com/nihui/waifu2x-ncnn-vulkan/releases/tag/20250915)
- [Real-CUGAN-ncnn-vulkan 20220728](https://github.com/nihui/realcugan-ncnn-vulkan/releases/tag/20220728)
- [Real-ESRGAN-ncnn-vulkan v0.2.0](https://github.com/xinntao/Real-ESRGAN-ncnn-vulkan/releases/tag/v0.2.0)
- [RealSR-ncnn-vulkan 20220728](https://github.com/nihui/realsr-ncnn-vulkan/releases/tag/20220728)

## Adding a translation
1. Localization can be done via user-editable xaml file.
2. The localization files have the name UILang._language-code_.xaml; where _language-code_ is a 5-character identifier like en-US, zh-TW, ja-JP.
3. Make a copy of one of the bundled localization files.
4. Rename the file with your target language code replacing the original.
5. Using a text editor that support UTF-8, make the following changes:
  * ```<sys:String x:Key="ResourceDictionaryName">waifu2xui-en-US</sys:String>```
  * Replace en-US with the target language code
  * All the text enclosed by the ```<sys:String>``` tags
6. About language code:
  * Make up from _ab_-_XY_
  * ab can be found [Here](http://www.loc.gov/standards/iso639-2/php/langcodes-search.php) as Alpha-2 codes
  * XY can be found [Here](https://www.iso.org/obp/ui/#search)
  * Essentially _ab_ is the language, _XY_ is the country
  * Translators: @flavw, @laikal, @martin-varela, @MartBlur, @papjul, @xperiazu21, @yoaan, @Magneticdud.
