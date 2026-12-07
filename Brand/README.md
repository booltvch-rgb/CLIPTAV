# CLIPTAV — Brand assets

Original vector artwork for the CLIPTAV Windows clipboard manager. The symbol combines two copied sheets, a mint clipboard clip and a T for TAV.

- `CLIPTAV-logo.svg`: editable horizontal logo, transparent background, dark wordmark.
- `CLIPTAV-logo-white.svg`: editable horizontal logo with white wordmark for dark backgrounds.
- `CLIPTAV-symbol.svg`: square vector app symbol.
- `CLIPTAV-logo.png`: transparent horizontal logo, 820 × 360.
- `CLIPTAV-symbol.png`: transparent app symbol, 1024 × 1024.
- `CLIPTAV.ico`: Windows icon with 16, 20, 24, 32, 40, 48, 64, 128 and 256 pixel frames.
- `logo-preview.png`: white-background logo preview with optional English tagline.

Palette: violet **#5B4CF6**, mint **#35D5B0**, ink **#19223B**, lavender **#C4BFFF**, interface background **#F4F6FB**.

Wordmark: Segoe UI Bold. Font files are not bundled; editable SVG text falls back to Arial/sans-serif when necessary. Keep generous clear space around the symbol and avoid stretching it.

The artwork is defined in `Source/Brand.cs` and `Source/ExportBrand.cs`. `Source/build-assets.ps1` regenerates PNG, SVG and multi-resolution ICO files. The same geometry is used by the running app. No image-generation service or third-party logo template was used.
