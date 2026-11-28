# Changelog

## 2.2.0

- Redesigned the Windows interface with a resizable window, image and folder queue, thumbnails, per-image status, batch progress, and an output-folder shortcut.
- Added Anime, Photo, and Digital Art presets. Organized the UI into Upscale, Advanced, and Preferences, with explanations for GPU, tiling, parallel jobs, and TTA.
- The GPU selector shows Vulkan devices by name and identifies integrated GPUs when the driver reports their type.
- Added light and dark themes. Light is the default. Moved language selection and the About section to Preferences, where the app version and repository link are now shown.
- Added Hindi and expanded localization across 11 languages. Automatic language selection follows the Windows display language.
- Moved output format and quality to Upscale. Choose 100, 80, 75, or 50, or enter a custom value. PNG uses a fixed value of 100.
- Updated waifu2x-ncnn-vulkan to 20250915. Real-CUGAN and RealSR remain at 20220728, and Real-ESRGAN remains at v0.2.0.
- Simplified the portable package. Run `waifu2x.exe` with the `resources` folder beside it.

**Translation note:** The Hindi (`hi-IN`) translation in this release was created with AI assistance. Corrections from Hindi speakers are welcome.
